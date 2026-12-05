using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Chunks;
using Alta.Networking;
using Alta.Networking.Scripts.Player;
using Alta.Saving;
using HarmonyLib;
using Stream=Alta.Serialization.Stream;

namespace HangGlider
{
    [SavingInfo("HangGlider.SectionMaterials")]
    public sealed class GliderMaterialState:NetworkEntityBehaviour,ISavable<GliderMaterialSaveData>
    {
        internal const int Count=10;
        uint[] palette=new uint[Count];
        bool crafted;
        bool changed=true;
        float retryAt;
        MethodSync sync;
        static bool installed;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if(installed)return;RegisterSave();
            harmony.Patch(AccessTools.Method(typeof(SavingSystem),"Reinitialize"),postfix:new HarmonyMethod(typeof(GliderMaterialState),"RegisterSave"));installed=true;
        }
        internal static void RegisterSave()
        {
            var byType=(Dictionary<Type,SavingSystem.SavingSetup>)GliderNative.Field(typeof(SavingSystem),"savingSetups").GetValue(null);
            var byHash=(Dictionary<uint,SavingSystem.SavingSetup>)GliderNative.Field(typeof(SavingSystem),"savingTypes").GetValue(null);
            var type=typeof(GliderMaterialState);uint hash=SavingInfoAttribute.GetHash(type);SavingSystem.SavingSetup setup;
            uint version;
            bool hasVersion=SavingSystem.LatestChunkVersioning.HashVersions.TryGetValue(hash,out version);
            if(hasVersion&&version!=1)throw new InvalidOperationException("Unsupported hang glider save version");
            if(byType.TryGetValue(type,out setup))
            {
                if(setup==null||setup.Hash!=hash||setup.LatestVersion!=1||setup.LatestSetup==null||setup.LatestSetup.Type!=typeof(GliderMaterialSaveData)||!byHash.ContainsKey(hash)||!ReferenceEquals(byHash[hash],setup))
                    throw new InvalidOperationException("Hang glider save registration is inconsistent");
            }
            else
            {
                if(byHash.ContainsKey(hash))throw new InvalidOperationException("Hang glider save topic hash collision");
                setup=new SavingSystem.SavingSetup(type);setup.Add(1,typeof(GliderMaterialSaveData));setup.FinishInitialization(byType);
                if(setup.Save==null)throw new InvalidOperationException("Hang glider native save delegate unavailable");
                byType.Add(type,setup);byHash.Add(hash,setup);
            }
            if(!hasVersion)SavingSystem.LatestChunkVersioning.Add(hash,1);
        }
        public override void Initialize()
        {base.Initialize();sync=new MethodSync(Entity,EntityMessageType.SyncMaterial,Sync);}
        public override void OnConnected(Player player)
        {base.OnConnected(player);if(NetworkSceneManager.IsServer&&sync!=null)sync.SendToPlayer(player);}
        internal void ApplyCrafted(uint[] materials)
        {
            if(!NetworkSceneManager.IsServer)throw new InvalidOperationException("Only the server can assign crafted materials");
            Validate(materials);palette=(uint[])materials.Clone();crafted=true;changed=true;
            if(sync!=null&&Entity!=null&&Entity.Chunk!=null)sync.SendToChunks();
        }
        internal static void Validate(uint[] materials)
        {
            if(materials==null||materials.Length!=Count||materials.Any(hash=>hash==0))throw new ArgumentException("Hang glider requires ten valid section materials");
        }
        void Sync(IPlayer player,Stream stream)
        {
            // Untrusted clients never modify the authoritative item profile.
            if(stream.IsReading&&NetworkSceneManager.IsServer)return;
            uint schema=1;bool flag=crafted;var values=(uint[])palette.Clone();
            stream.SerializeUnsignedInt(ref schema);stream.SerializeBool(ref flag);
            for(int i=0;i<Count;i++)stream.SerializeUnsignedInt(ref values[i]);
            if(stream.IsReading)
            {
                if(schema!=1||flag&&values.Any(hash=>hash==0))throw new InvalidOperationException("Invalid hang glider material payload");
                crafted=flag;palette=values;changed=true;
            }
        }
        void LateUpdate()
        {
            if(NetworkSceneManager.IsServer||ApplicationManager.IsHeadless||!changed||!crafted||UnityEngine.Time.unscaledTime<retryAt)return;
            retryAt=UnityEngine.Time.unscaledTime+1;
            if(GliderMaterialAppearance.Apply(gameObject,palette))changed=false;
        }
        void ISavable<GliderMaterialSaveData>.Load(GliderMaterialSaveData data,ISerializeChildren children)
        {
            if(data==null||data.schema!=1)throw new InvalidOperationException("Unsupported hang glider material save");
            var values=data.Read();if(data.crafted)Validate(values);
            crafted=data.crafted;palette=values;changed=true;
        }
        GliderMaterialSaveData ISavableSave<GliderMaterialSaveData>.Save(ISerializeChildren children)
        {var data=new GliderMaterialSaveData{schema=1,crafted=crafted};data.Write(palette);return data;}
    }
    [SaveStructure(typeof(GliderMaterialState),1u)]
    public sealed class GliderMaterialSaveData:NewSaveData<GliderMaterialState,GliderMaterialSaveData>
    {
        public uint schema=1;
        public bool crafted;
        public uint m0,m1,m2,m3,m4,m5,m6,m7,m8,m9;
        internal uint[] Read(){return new[]{m0,m1,m2,m3,m4,m5,m6,m7,m8,m9};}
        internal void Write(uint[] p){m0=p[0];m1=p[1];m2=p[2];m3=p[3];m4=p[4];m5=p[5];m6=p[6];m7=p[7];m8=p[8];m9=p[9];}
    }
}
