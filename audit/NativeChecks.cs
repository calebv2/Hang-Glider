using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Alta.Networking;
using Alta.Saving;
using Alta.Serialization;
using HangGlider;
using HarmonyLib;
using Mono.Cecil;

public static class NativeChecks
{
    const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static int checks;
    static void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
    static object Call(Type type,string method,object instance,params object[] args){return type.GetMethod(method,Flags).Invoke(instance,args);}
    static GliderMaterialState State()
    {var s=(GliderMaterialState)FormatterServices.GetUninitializedObject(typeof(GliderMaterialState));typeof(GliderMaterialState).GetField("palette",Flags).SetValue(s,new uint[10]);return s;}
    static uint[] Hashes(GliderMaterialState s){return (uint[])typeof(GliderMaterialState).GetField("palette",Flags).GetValue(s);}
    static void SaveAndNetwork()
    {
        Call(typeof(GliderMaterialState),"RegisterSave",null);
        var data=new GliderMaterialSaveData{crafted=true,m0=1,m1=2,m2=3,m3=4,m4=5,m5=6,m6=7,m7=8,m8=65001,m9=65002};
        var state=State();((ISavable<GliderMaterialSaveData>)state).Load(data,null);var expected=Hashes(state).ToArray();
        var setup=SavingSystem.GetSetupOfData(data);Check(setup.Topic==typeof(GliderMaterialState)&&setup.LatestVersion==1,"Native topic registration");
        var saved=(GliderMaterialSaveData)setup.Save(state,null);Check(saved.m8==65001&&saved.m9==65002,"Native save delegate lost custom material IDs");
        using(var writer=new StreamWriter(new uint[256]))
        {
            SavingSystem.Serialize(SavingSystem.LatestChunkVersioning,writer,(ISavableSaveBase)state);uint length=writer.AlignAndFlush();Check(length<=80,"Unexpected native save size");
            using(var reader=new StreamReader((uint[])writer.Data.Clone(),(int)length))
            {var copy=State();SavingSystem.Serialize(SavingSystem.LatestChunkVersioning,reader,(ISavableSaveBase)copy);Check(Hashes(copy).SequenceEqual(expected),"Native framed saving/load lost section order");}
        }
        var fields=typeof(GliderMaterialSaveData).GetFields(Flags).Where(f=>!f.IsStatic).ToArray();Check(fields.All(f=>!f.FieldType.IsArray),"Unbounded native save array");
        NetworkSceneManager.IsServer=true;
        using(var writer=new StreamWriter(new uint[128]))
        {
            Call(typeof(GliderMaterialState),"Sync",state,null,writer);uint length=writer.AlignAndFlush();Check(length<=48,"Network profile too large");
            NetworkSceneManager.IsServer=false;
            using(var reader=new StreamReader((uint[])writer.Data.Clone(),(int)length))
            {var client=State();Call(typeof(GliderMaterialState),"Sync",client,null,reader);Check(Hashes(client).SequenceEqual(expected),"Late observer network material palette");}
            NetworkSceneManager.IsServer=true;
            using(var reader=new StreamReader((uint[])writer.Data.Clone(),(int)length))
            {var server=State();Call(typeof(GliderMaterialState),"Sync",server,null,reader);Check(reader.BitIndex==0&&Hashes(server).All(h=>h==0),"Untrusted client changed material palette");}
        }
        NetworkSceneManager.IsServer=false;
        var old=State();((ISavable<GliderMaterialSaveData>)old).Load(new GliderMaterialSaveData(),null);Check(Hashes(old).All(h=>h==0),"Default spawned glider palette");
        foreach(var bad in new[]{new GliderMaterialSaveData{schema=2},new GliderMaterialSaveData{crafted=true}})
        {bool rejected=false;try{((ISavable<GliderMaterialSaveData>)State()).Load(bad,null);}catch{rejected=true;}Check(rejected,"Malformed save accepted");}
        SavingSystem.Reinitialize();Call(typeof(GliderMaterialState),"RegisterSave",null);Check(SavingSystem.GetSetupOfData(data).Hash==setup.Hash,"Native save reinitialization changed identity");
    }
    static void CraftScope()
    {
        var crafting=typeof(Core).Assembly.GetType("HangGlider.GliderCrafting",true);
        var context=crafting.GetField("context",Flags);var frameType=crafting.GetNestedType("CraftContext",Flags);
        var frame=Activator.CreateInstance(frameType,true);frameType.GetField("Result",Flags).SetValue(frame,777u);frameType.GetField("Palette",Flags).SetValue(frame,Enumerable.Range(1,10).Select(i=>(uint)i).ToArray());
        int originalCalls=0;SpawnHelper.SpawningCallback original=e=>{originalCalls++;};
        object[] args={777u,original};Call(crafting,"PrepareSpawn",null,args);Check(ReferenceEquals(args[1],original),"Unrelated spawns changed without crafting scope");
        context.SetValue(null,frame);args=new object[]{778u,original};Call(crafting,"PrepareSpawn",null,args);Check(ReferenceEquals(args[1],original),"Other prefab spawn callback changed");
        args=new object[]{777u,original};Call(crafting,"PrepareSpawn",null,args);Check(!ReferenceEquals(args[1],original),"Matching glider callback not wrapped");
        var wrapped=(SpawnHelper.SpawningCallback)args[1];bool rejected=false;
        try{wrapped(null);}catch(InvalidOperationException){rejected=true;}Check(rejected&&originalCalls==1,"Original callback did not run before scoped material validation");
        args=new object[]{777u,original};Call(crafting,"PrepareSpawn",null,args);Check(ReferenceEquals(args[1],original),"Duplicate result spawn wrapped in one scope");
        var previous=Activator.CreateInstance(frameType,true);frameType.GetField("Previous",Flags).SetValue(frame,previous);
        var sentinel=new Exception("original failure");Check(ReferenceEquals(Call(crafting,"EndResult",null,sentinel,frame),sentinel)&&ReferenceEquals(context.GetValue(null),previous),"Finalizer changed exception or failed to restore previous scope");
        context.SetValue(null,frame);var station=(Alta.Crafting.GenericCraftingStation)FormatterServices.GetUninitializedObject(typeof(Alta.Crafting.GenericCraftingStation));
        args=new object[]{station,null};Call(crafting,"BeginResult",null,args);var nested=args[1];Check(frameType.GetField("Palette",Flags).GetValue(nested)==null,"Nested unrelated project inherited glider materials");
        Call(crafting,"EndResult",null,null,nested);Check(ReferenceEquals(context.GetValue(null),frame),"Nested crafting scope not restored");
        var harmony=new HarmonyLib.Harmony("HangGlider.NativeChecks");
        try
        {
            Call(crafting,"Install",null,harmony);
            var spawn=typeof(Alta.Crafting.GenericCraftingStation).GetMethod("SpawnResult",Flags);
            var info=HarmonyLib.Harmony.GetPatchInfo(spawn);Check(info.Prefixes.Any(p=>p.owner==harmony.Id)&&info.Finalizers.Any(p=>p.owner==harmony.Id)&&!info.Transpilers.Any(p=>p.owner==harmony.Id),"Station hook replaces another mod's native call");
            try{spawn.Invoke(station,new object[0]);}catch(TargetInvocationException){}
            Check(ReferenceEquals(context.GetValue(null),frame),"Installed finalizer leaked context when actual native station threw");
        }
        finally{harmony.UnpatchSelf();context.SetValue(null,null);}
    }
    static bool Calls(Mono.Cecil.Cil.Instruction i,string name){var m=i.Operand as MethodReference;return m!=null&&m.Name==name;}
    static void StorageHooks()
    {
        var storage = typeof(Core).Assembly.GetType("HangGlider.GliderStorage", true);
        var harmony = new HarmonyLib.Harmony("HangGlider.StorageChecks");
        try
        {
            Call(storage, "Install", null, harmony);
            foreach (var target in new[]{
                typeof(Alta.Inventory.PickupDocker).GetMethod("DockInto", Flags),
                typeof(Pickup).GetMethod("NetworkStopInteraction", Flags),
                typeof(NetworkRigidbody).GetMethod("ApplySerializedValues", Flags),
                typeof(NetworkRigidbody).GetMethod("ClientUpdate", Flags)})
                Check(HarmonyLib.Harmony.GetPatchInfo(target).Prefixes.Count(p => p.owner == harmony.Id) == 1,
                    "Missing storage hook on " + target.Name);
        }
        finally { harmony.UnpatchSelf(); }
    }
    static void StreamingHook()
    {
        var policy = typeof(Core).Assembly.GetType("HangGlider.GliderVisibility", true);
        var harmony = new HarmonyLib.Harmony("HangGlider.StreamingChecks");
        var map = typeof(Chunker).GetInterfaceMap(typeof(IChunker));
        var target = map.TargetMethods[Array.FindIndex(map.InterfaceMethods, m => m.Name == "StartDespawn")];
        try
        {
            Call(policy, "Install", null, harmony, 60u, null);
            Call(policy, "Install", null, harmony, 60u, null);
            Check(HarmonyLib.Harmony.GetPatchInfo(target).Prefixes.Count(p => p.owner == harmony.Id) == 1, "Missing or duplicate native streaming hook");
            NetworkSceneManager.IsServer = true;
            IChunker chunker = new Chunker(null);
            Check(!chunker.StartDespawn(null, false, false), "Explicit despawn of an unseen entity should return native false");
        }
        finally
        {
            NetworkSceneManager.IsServer = false;
            harmony.UnpatchSelf();
        }
    }
    static void Contracts(string game,string binary)
    {
        using(var assembly=AssemblyDefinition.ReadAssembly(binary))
        {
            var glider=assembly.MainModule.GetType("HangGlider.Glider");var core=assembly.MainModule.GetType("HangGlider.Core");
            var gate=glider.Methods.Single(m=>m.Name=="get_CanFly").Body.Instructions;
            foreach(var name in new[]{"get_IsDocked","get_LeftHand","get_RightHand","get_IsLocal","get_InteractingWith","get_PlayerController","get_IsAlive","get_IsDowned","get_IsEnabled"})Check(gate.Any(i=>Calls(i,name)),"Flight gate omits "+name);
            Check(glider.Methods.Single(m=>m.Name=="Docked").Body.Instructions.Any(i=>Calls(i,"ResetFlight")),"Dock event leaves flight active");
            Check(core.Methods.Single(m=>m.Name=="ApplyGlide").Body.Instructions.Any(i=>Calls(i,"get_CanFly")),"Movement does not revalidate stored/two hand gate");
            var reset=glider.Methods.Single(m=>m.Name=="ResetFlight").Body.Instructions;
            foreach(var name in new[]{"_isGliding","glideVelocity","rotationPrimed","activeGlider"})Check(reset.Any(i=>(i.Operand as FieldReference)?.Name==name),"Flight reset omits "+name);
            var all=assembly.MainModule.Types.Concat(assembly.MainModule.Types.SelectMany(t=>t.NestedTypes)).SelectMany(t=>t.Methods).Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions).ToArray();
            foreach(string forbidden in new[]{"SetStereoViewMatrix","ResetStereoViewMatrices","set_ChunkingParent"})Check(!all.Any(i=>Calls(i,forbidden)),"Unexpected global view/hierarchy override");
            Check(!all.Any(i=>(i.Operand as FieldReference)?.Name=="gravityMultiplier"),"Glider mutates shared gravity settings");
            var info=assembly.CustomAttributes.Single(a=>a.AttributeType.Name=="MelonInfoAttribute");Check((string)info.ConstructorArguments[1].Value=="Hang Glider"&&(string)info.ConstructorArguments[3].Value=="MrDuckTheFifth","Saved SyncLib mod owner identity changed");
        }
        using(var native=AssemblyDefinition.ReadAssembly(System.IO.Path.Combine(game,"A Township Tale_Data","Managed","Root.Township.dll")))
        {
            var spawn=native.MainModule.GetType("SpawnHelper").Methods.Single(m=>m.Name=="Spawn"&&m.Parameters.Count==6&&m.Parameters[0].ParameterType.FullName=="System.UInt32"&&m.Parameters[2].ParameterType.FullName=="Alta.Chunks.Chunk").Body.Instructions;
            int init=spawn.ToList().FindIndex(i=>Calls(i,"InitializeWithChildrenAsServer"));int callback=spawn.ToList().FindIndex(i=>(i.Operand as MethodReference)?.DeclaringType.FullName=="SpawnHelper/SpawningCallback"&&Calls(i,"Invoke"));int publish=spawn.ToList().FindIndex(i=>Calls(i,"set_Chunk"));
            Check(init>=0&&callback>init&&publish>callback,"Native pre-publication material callback order");
        }
    }
    public static int Main(string[] args)
    {
        try{SaveAndNetwork();CraftScope();StreamingHook();StorageHooks();Contracts(args[0],args[1]);Console.WriteLine("HANG_GLIDER_NATIVE_PASS "+checks+" checks covering ATT saving, material sync, crafting, grip gates, registration identity and the installed streaming and storage hooks.");return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

