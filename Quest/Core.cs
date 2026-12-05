using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Il2CppAlta.Networking;
using Il2CppInterop.Runtime.Injection;
using MelonLoader;
using SyncLib.Items;
using UnityEngine;

namespace HangGlider;

public sealed class Core : MelonMod
{
    internal static SmoothLocomotion localSmoothLocomotion;
    internal static bool IsFalling => localSmoothLocomotion != null && localSmoothLocomotion.timeFalling >= 0.4f;

    private Il2CppAlta.Character.PlayerControllerHandler playerSet;
    private AssetBundle bundle;
    private string bundlePath;
    private GameObject staging;

    public override void OnInitializeMelon()
    {
        ClassInjector.RegisterTypeInIl2Cpp<Glider>();
        ClassInjector.RegisterTypeInIl2Cpp<GliderMaterialState>();
        GliderStorage.Install(HarmonyInstance);
        GliderStorage.Report = message => LoggerInstance.Msg(message);
        var movement = AccessTools.Method(typeof(SmoothLocomotion), "ApplyGravityAndMovement", new[] { typeof(Vector3) });
        HarmonyInstance.Patch(movement ?? throw new MissingMethodException(nameof(SmoothLocomotion), "ApplyGravityAndMovement"),
            prefix: new HarmonyMethod(typeof(Core), nameof(ApplyGlide)));

        playerSet = (Action<PlayerController>)LocalPlayerSet;
        PlayerController.add_LocalPlayerSet(playerSet);
        LocalPlayerSet(PlayerController.Current);
        NetworkPrefabRegistry.RegisterPrefabs += RegisterGlider;
        LoggerInstance.Msg("Hang Glider 1.1.8 Quest client ready for prefab registration.");
    }

    private static void LocalPlayerSet(PlayerController player)
    {
        localSmoothLocomotion = player?.TryCast<SmoothLocomotionPlayerController>()?.SmoothLocomotion;
    }

    private static void ApplyGlide(SmoothLocomotion __instance)
    {
        if (NetworkSceneManager.IsServer || __instance != localSmoothLocomotion)
            return;
        var glider = Glider.activeGlider;
        if (glider != null && glider.CanFly && glider.isGliding)
            __instance.velocity = glider.glideVelocity;
    }

    private void RegisterGlider()
    {
        bundle ??= LoadVisualBundle();
        var visual = bundle.LoadAsset("assets/hangglider/hangglider.prefab", Il2CppType.Of<GameObject>())?.TryCast<GameObject>();
        if (visual == null)
            throw new InvalidDataException("The Android hang glider prefab is missing.");

        staging = new GameObject("Hang Glider templates");
        staging.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(staging);
        var root = UnityEngine.Object.Instantiate(visual, staging.transform, false);
        root.name = "Glider";
        var stages = GliderWorkbenchGeometry.LoadStages();

        PrepareWorkshop(root);
        var prefab = this.RegisterCustomPrefab(root, "HangGlider", typeof(Glider), typeof(GliderMaterialState));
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

        var item = prefab.RegisterCustomItem() ?? throw new InvalidOperationException("Hang glider item registration failed.");
        for (int i = item.Tags.Count - 1; i >= 0; i--)
        {
            var tag = item.Tags[i];
            if (tag != null && tag.name == "Bag")
                item.Tags.RemoveAt(i);
        }

        bool foundAllTag = false;
        foreach (var tag in CommonPrefabs.PouchDockSettings.IncludedTags)
        {
            if (tag == null || tag.name != "All")
                continue;
            if (!item.Tags.Contains(tag))
                item.Tags.Add(tag);
            foundAllTag = true;
            break;
        }
        if (!foundAllTag)
            throw new InvalidOperationException("The native pouch dock has no All tag.");

        prefab.SaveMode = Il2CppATT.Saving.SaveMode.Base;
        GliderNative.Set(prefab, "canBeSpawnedThroughCommand", true);
        GliderNative.Bind(root);
        GliderStereo.Configure(root);
        GliderCrafting.Register(this, stages, prefab);
        root.SetActive(true);
        LoggerInstance.Msg("HANG_GLIDER_READY prefab=HangGlider #" + prefab.Hash + "; recipe=" + GliderCrafting.PageName);
    }

    private AssetBundle LoadVisualBundle()
    {
        bundlePath = Path.Combine(Application.temporaryCachePath, $"hang-glider-{Guid.NewGuid():N}.bundle");
        try
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("HangGlider.Resources.glider") ??
                throw new InvalidDataException("The embedded Android hang glider bundle is missing."))
            using (var file = File.Create(bundlePath))
                resource.CopyTo(file);
            return AssetBundle.LoadFromFile(bundlePath) ?? throw new InvalidDataException("The Android hang glider bundle could not be loaded.");
        }
        catch
        {
            File.Delete(bundlePath);
            bundlePath = null;
            throw;
        }
    }

    private static void PrepareWorkshop(GameObject root)
    {
        var frame = root.transform.Find("Airframe collision");
        if (frame == null)
            throw new InvalidDataException("The Android glider has no airframe collision group.");

        int frameLayer = LayerMask.NameToLayer("NotInteractingWithPlayerBody");
        if (frameLayer >= 0)
        {
            foreach (var collider in frame.GetComponentsInChildren<Collider>(true))
                collider.gameObject.layer = frameLayer;
        }

        var workshop = root.AddComponent<ATT_Workshop_Utilities.Item>();
        workshop.PickupTags = new[] { Enums.PickupTag.All };
        workshop.PhysicalMaterial = Enums.PhysicalMaterial.NoneOrCustom;
        workshop.StoreScale = Vector3.one * 0.035f;
        workshop.scaledPositioning = new ATT_Workshop_Utilities.DockPositioning
        {
            storePosition = new Vector3(0, -0.025f, 0),
            storeEuler = Vector3.zero
        };
        workshop.weight = 8;
        workshop.size = 0;
        workshop.dockedStackSize = 1;
        workshop.isSnappingToHand = true;

        var pickup = root.AddComponent<ATT_Workshop_Utilities.Pickup>();
        pickup.isTightGrab = true;
        pickup.isCumbersome = true;
        pickup.interactionAllowance = (ATT_Workshop_Utilities.MultipleInteractionAllowance)1;
        pickup.jointType = (ATT_Workshop_Utilities.PickUpJointType)2;

        var grip = root.transform.Find("Control bar grip").gameObject.AddComponent<ATT_Workshop_Utilities.GrabPoint>();
        grip.rotationMode = (ATT_Workshop_Utilities.RotationMode)2;
        grip.Linear = new Vector3(-2 * grip.transform.localPosition.x, 0, 0);
        grip.PoleForward = Vector3.left;
    }

    public override void OnDeinitializeMelon()
    {
        GliderStorage.Report = null;
        NetworkPrefabRegistry.RegisterPrefabs -= RegisterGlider;
        if (playerSet != null)
            PlayerController.remove_LocalPlayerSet(playerSet);
        localSmoothLocomotion = null;
        GliderStereo.Dispose();
        GliderMaterialAppearance.Dispose();
        if (bundle != null)
            bundle.Unload(false);
        if (bundlePath != null)
            File.Delete(bundlePath);
    }
}
