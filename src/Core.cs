using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Alta.Networking;
using HarmonyLib;
using MelonLoader;
using SyncLib.Items;
using UnityEngine;

namespace HangGlider
{
    public sealed class Core:MelonMod
    {
        internal static SmoothLocomotion localSmoothLocomotion;
        internal static int localPlayerId;
        static FieldInfo falling;
        AssetBundle bundle;
        GameObject staging;
        public override void OnInitializeMelon()
        {
            if(Type.GetType("SyncLib.Crafting.WorkbenchRecipeRegistry, SyncLib",false)==null)
            {LoggerInstance.Error("Hang Glider requires SyncLib with workbench crafting support on client and server.");return;}
            falling=GliderNative.Field(typeof(SmoothLocomotion),"timeFalling");
            GliderMaterialState.Install(HarmonyInstance);
            GliderCrafting.Install(HarmonyInstance);
            GliderStorage.Install(HarmonyInstance);
            GliderStorage.Report = message => LoggerInstance.Msg(message);
            HarmonyInstance.Patch(AccessTools.Method(typeof(SmoothLocomotion),"ApplyGravityAndMovement",new[]{typeof(Vector3)}),
                prefix:new HarmonyMethod(typeof(Core),"ApplyGlide"));
            PlayerController.LocalPlayerSet+=LocalPlayerSet;
            NetworkPrefabRegistry.RegisterPrefabs+=RegisterGlider;
            LoggerInstance.Msg("Hang Glider 1.1.8: backpack bubble positioning.");
        }
        internal static bool IsFalling{get{return localSmoothLocomotion!=null&&(float)falling.GetValue(localSmoothLocomotion)>=.4f;}}
        static void LocalPlayerSet(PlayerController player)
        {
            localSmoothLocomotion=(player as SmoothLocomotionPlayerController)?.SmoothLocomotion;
            localPlayerId=player?.NetworkPlayer?.UserInfo?.Identifier??0;
        }
        static void ApplyGlide(SmoothLocomotion __instance)
        {
            if(NetworkSceneManager.IsServer||__instance!=localSmoothLocomotion)return;
            var glider=Glider.activeGlider;
            if(glider!=null&&glider.CanFly&&glider.isGliding)__instance.velocity=glider.glideVelocity;
        }
        void RegisterGlider()
        {
            bool headless = ApplicationManager.IsHeadless || NetworkSceneManager.IsServer;
            LoggerInstance.Msg("HANG_GLIDER_REGISTRATION_BEGIN model=" + (headless ? "headless" : "client"));
            staging=new GameObject("Hang Glider templates");staging.SetActive(false);UnityEngine.Object.DontDestroyOnLoad(staging);
            var root = headless ? GliderServerGeometry.CreateBody(staging.transform) : CreateVisualBody();
            root.name = "Glider";
            // Workbench/v1 fingerprints include every mesh. Both peers use the
            // released pattern while the finished item's artwork evolves.
            var stages = GliderServerGeometry.LoadStages();
            // This is a carried tool. Bag tags are reserved for actual backpacks
            // and cause backpack extensions to attach lock components.
            PrepareWorkshop(root);
            var prefab=this.RegisterCustomPrefab(root,"HangGlider",typeof(Glider),typeof(GliderMaterialState));
            if (prefab == null)
            {
                UnityEngine.Object.Destroy(staging);
                staging = null;
                foreach (var stage in stages)
                {
                    UnityEngine.Object.Destroy(stage.Mesh);
                    UnityEngine.Object.Destroy(stage.CollisionMesh);
                }
                return;
            }
            var item=prefab.RegisterCustomItem();if(item==null)throw new InvalidOperationException("Hang glider item registration failed");
            item.Tags.RemoveAll(tag=>tag!=null&&tag.name=="Bag");
            var all=CommonPrefabs.PouchDockSettings.IncludedTags.Single(tag=>tag!=null&&tag.name=="All");
            if(!item.Tags.Contains(all))item.Tags.Add(all);
            GliderNative.Set(item,"storeScale",Vector3.one*.035f);
            GliderNative.Set(item,"scaledPositioning",new Alta.Inventory.Item.DockPositioning(new Vector3(0,-.025f,0),Vector3.zero));
            prefab.SaveMode=ATT.Saving.SaveMode.Base;GliderNative.Set(prefab,"canBeSpawnedThroughCommand",true);
            GliderNative.Bind(root);
            if (!headless) GliderStereo.Configure(root);
            GliderCrafting.Register(this, stages, prefab, headless);
            if (headless) GliderVisibility.Install(HarmonyInstance, prefab.Hash, message => LoggerInstance.Msg(message));
            root.SetActive(true);
            LoggerInstance.Msg("HANG_GLIDER_READY prefab=HangGlider #"+prefab.Hash+"; no Bag tag; one rigidbody; recipe="+GliderCrafting.PageName);
        }
        GameObject CreateVisualBody()
        {
            if (bundle == null)
            {
                bundle = LoadVisualBundle();
            }
            var visual = bundle == null ? null : bundle.LoadAsset<GameObject>("Assets/HangGlider/HangGlider.prefab");
            if (visual == null) throw new InvalidOperationException("Hang glider visual prefab missing");
            return UnityEngine.Object.Instantiate(visual, staging.transform, false);
        }
        internal static AssetBundle LoadVisualBundle()
        {
            byte[] bytes;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HangGlider.Resources.glider"))
            using (var buffer = new MemoryStream())
            {
                if (stream == null) throw new InvalidOperationException("Hang glider model resource missing");
                stream.CopyTo(buffer);
                bytes = buffer.ToArray();
            }
            // Unity can read bundle assets after LoadFromStream returns. Load
            // from owned bytes so later reads never depend on a disposed stream.
            var result = AssetBundle.LoadFromMemory(bytes);
            if (result == null) throw new InvalidOperationException("Hang glider model bundle could not be loaded");
            return result;
        }
        internal static void PrepareWorkshop(GameObject root)
        {
            // The airframe can meet terrain and props without pushing the pilot.
            // Native pickup and docking still own the entire compound collider.
            int frameLayer = LayerMask.NameToLayer("NotInteractingWithPlayerBody");
            var frame = root.transform.Find(GliderAirframe.CollisionGroup);
            if (frame == null) throw new InvalidOperationException("Hang glider airframe collision missing");
            if (frameLayer >= 0)
                foreach (var collider in frame.GetComponentsInChildren<Collider>(true))
                    collider.gameObject.layer = frameLayer;
            var workshop=root.AddComponent<ATT_Workshop_Utilities.Item>();
            workshop.PickupTags=new[]{Enums.PickupTag.All};workshop.PhysicalMaterial=Enums.PhysicalMaterial.NoneOrCustom;
            workshop.StoreScale=Vector3.one*.035f;workshop.weight=8;workshop.size=0;workshop.dockedStackSize=1;workshop.isSnappingToHand=true;
            var pickup=root.AddComponent<ATT_Workshop_Utilities.Pickup>();pickup.isTightGrab=true;pickup.isCumbersome=true;
            pickup.interactionAllowance=(ATT_Workshop_Utilities.MultipleInteractionAllowance)1;pickup.jointType=(ATT_Workshop_Utilities.PickUpJointType)2;
            var point=root.transform.Find("Control bar grip").gameObject.AddComponent<ATT_Workshop_Utilities.GrabPoint>();
            point.rotationMode=(ATT_Workshop_Utilities.RotationMode)2;point.Linear=new Vector3(-1.3f * GliderAirframe.FinishedScale,0,0);point.PoleForward=Vector3.left;
        }
        public override void OnDeinitializeMelon()
        {
            GliderStorage.Report = null;
            NetworkPrefabRegistry.RegisterPrefabs-=RegisterGlider;PlayerController.LocalPlayerSet-=LocalPlayerSet;
            GliderStereo.Dispose();GliderMaterialAppearance.Dispose();GliderServerGeometry.ReleaseWingMesh();localSmoothLocomotion=null;
        }
    }
}


