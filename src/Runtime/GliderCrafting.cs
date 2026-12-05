using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Alta;
using Alta.Chunks;
using Alta.Crafting;
using Alta.Networking;
using Alta.Pages;
using HarmonyLib;
using MelonLoader;
using SyncLib.Crafting;
using UnityEngine;

namespace HangGlider
{
    internal static class GliderCrafting
    {
        internal const string PageName="ATT_HangGliderRecipe";
        internal static RegisteredWorkbenchRecipe Recipe;
        static readonly FieldInfo projectField=GliderNative.Field(typeof(GenericCraftingStation),"currentProject");
        static readonly FieldInfo definitionField=GliderNative.Field(typeof(GenericCraftingPiece),"definition");
        static readonly MethodInfo nativeSpawn=typeof(SpawnHelper).GetMethod("Spawn",new[]{typeof(uint),typeof(SpawnData),typeof(Chunk),typeof(Vector3),typeof(Quaternion),typeof(SpawnHelper.SpawningCallback)});
        sealed class CraftContext
        {
            internal CraftContext Previous;
            internal uint Result;
            internal uint[] Palette;
            internal bool Wrapped;
        }
        [ThreadStatic]static CraftContext context;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if(nativeSpawn==null)throw new InvalidOperationException("Native workbench result spawn signature changed");
            harmony.Patch(AccessTools.Method(typeof(GenericCraftingStation),"GrabResult"),prefix:new HarmonyMethod(typeof(GliderCrafting),"ValidateResult"));
            // Keep the native station and other recipe mods' spawn wrappers intact.
            // A bounded synchronous scope supplies only this recipe's callback.
            harmony.Patch(AccessTools.Method(typeof(GenericCraftingStation),"SpawnResult"),prefix:new HarmonyMethod(typeof(GliderCrafting),"BeginResult"),finalizer:new HarmonyMethod(typeof(GliderCrafting),"EndResult"));
            harmony.Patch(nativeSpawn,prefix:new HarmonyMethod(typeof(GliderCrafting),"PrepareSpawn"));
        }
        internal static void Register(MelonMod owner, WorkbenchStage[] stages, NetworkPrefab result, bool headless)
        {
            Recipe=WorkbenchRecipeRegistry.Register(owner,new WorkbenchRecipeDefinition{
                Key="HangGlider/Workbench/v1",PagePrefabName=PageName,Result=result,ResultGlyph=Glyph(headless),Stages=stages,
                SpawnOffset=new SerializedTransform{position=new Vector3(0,.42f,0),rotation=Quaternion.identity,scale=Vector3.one}});
            if(NetworkSceneManager.IsServer)
            {
                string directory=Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"HangGlider");Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory,"crafting-prefabs.txt"),"HangGlider #"+result.Hash+Environment.NewLine+PageName+" #"+Recipe.Page.Hash+Environment.NewLine+
                    "Recipe #"+Recipe.RecipeHash+Environment.NewLine+"4 x Stick #61674 (frame), 4 x Thin Cloth Medium Square #34570 (sail), 2 x Rope Clump #43836 (rigging)."+Environment.NewLine+
                    "Any native material variant is accepted. Each frame section, cloth panel and rigging assembly preserves its own ingredient's material."+Environment.NewLine);
            }
        }
        internal static WorkbenchStage[] BuildStages(GameObject model)
        {
            var result=new WorkbenchStage[GliderMaterialState.Count];
            var art=model.transform.Find("Sail and frame");if(art==null)throw new InvalidOperationException("Hang glider assembly hierarchy missing");
            var bench=Matrix4x4.TRS(new Vector3(0,.055f,0),Quaternion.identity,Vector3.one*.105f);
            for(int i=0;i<result.Length;i++)
            {
                var part=art.Find("Piece"+i.ToString("D2"));if(part==null)throw new InvalidOperationException("Hang glider component "+i+" missing");
                var filters=part.GetComponentsInChildren<MeshFilter>(true);
                if(filters.Length==0||filters.Any(f=>f.sharedMesh==null||!f.sharedMesh.isReadable))throw new InvalidOperationException("Unreadable hang glider assembly geometry");
                var mesh=new Mesh{name="Hang glider assembly "+i,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                mesh.CombineMeshes(filters.Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=bench*model.transform.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray(),true,true);
                mesh.RecalculateBounds();
                result[i] = CreateStage(i, mesh, Box(mesh.bounds));
            }
            return result;
        }
        internal static WorkbenchStage CreateStage(int index, Mesh mesh, Mesh collisionMesh)
        {
            return new WorkbenchStage
            {
                IngredientPrefabHash = index < 4 ? 61674u : index < 8 ? 34570u : 43836u,
                Level = index < 4 ? 0 : index < 8 ? 1 : 2,
                Mesh = mesh,
                CollisionMesh = collisionMesh,
                ResultPartHash = index + 1,
                FailureHealth = 5
            };
        }
        static Mesh Box(Bounds bounds)
        {
            var size=bounds.size;size.x=Mathf.Max(size.x,.018f);size.y=Mathf.Max(size.y,.018f);size.z=Mathf.Max(size.z,.018f);bounds.size=size;
            var a=bounds.min;var b=bounds.max;
            var m=new Mesh{name="Hang glider assembly acceptance"};
            m.vertices=new[]{new Vector3(a.x,a.y,a.z),new Vector3(b.x,a.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(a.x,b.y,a.z),
                new Vector3(a.x,a.y,b.z),new Vector3(b.x,a.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(a.x,b.y,b.z)};
            m.triangles=new[]{0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,0,4,7,0,7,3,1,2,6,1,6,5};m.RecalculateNormals();m.RecalculateBounds();return m;
        }
        static uint[] Capture(GenericCraftingStation station,uint hash)
        {
            var project=projectField.GetValue(station) as IProject;
            if(Recipe==null||project==null||!ReferenceEquals(project.Recipe,Recipe.Recipe))return null;
            if(hash!=Recipe.Result.Hash||!project.IsComplete||project.Recipe.Pieces.Length!=GliderMaterialState.Count||project.MappedPieces.Count!=GliderMaterialState.Count)
                throw new InvalidOperationException("Incomplete or mismatched hang glider result");
            var palette=new uint[GliderMaterialState.Count];
            for(int i=0;i<palette.Length;i++)
            {
                var definition=project.Recipe.Pieces[i];GenericCraftingPiece piece;
                if(!project.MappedPieces.TryGetValue(definition.hash,out piece)||piece==null||!piece.IsFilled||!ReferenceEquals(definitionField.GetValue(piece),definition)||piece.Material==null)
                    throw new InvalidOperationException("Missing hang glider ingredient material for section "+i);
                palette[i]=piece.Material.Hash;
            }
            GliderMaterialState.Validate(palette);return palette;
        }
        static bool ValidateResult(GenericCraftingStation __instance)
        {
            if(!NetworkSceneManager.IsServer)return true;
            var project=projectField.GetValue(__instance) as IProject;
            if(Recipe==null||project==null||!project.IsComplete||!ReferenceEquals(project.Recipe,Recipe.Recipe))return true;
            try{Capture(__instance,project.Recipe.ResultHash);return true;}
            catch(Exception e){MelonLogger.Error("HANG_GLIDER_CRAFT_REJECTED "+e.GetBaseException().Message);return false;}
        }
        static void BeginResult(GenericCraftingStation __instance,out CraftContext __state)
        {
            var project=projectField.GetValue(__instance) as IProject;
            uint result=project==null?0:project.Recipe.ResultHash;
            var palette=Capture(__instance,result);
            __state=new CraftContext{Previous=context,Result=result,Palette=palette};context=__state;
        }
        static Exception EndResult(Exception __exception,CraftContext __state)
        {
            if(__state!=null&&ReferenceEquals(context,__state))context=__state.Previous;
            return __exception;
        }
        static void PrepareSpawn(uint __0,ref SpawnHelper.SpawningCallback __5)
        {
            var current=context;
            if(current==null||current.Palette==null||current.Result!=__0||current.Wrapped)return;
            current.Wrapped=true;
            var palette=current.Palette;uint hash=__0;var original=__5;
            __5=entity=>{
                try
                {
                    original?.Invoke(entity);
                    if(entity==null||entity.Prefab==null||entity.Prefab.Hash!=hash)throw new InvalidOperationException("Crafted hang glider result mismatch");
                    var state=entity.GetComponent<GliderMaterialState>();if(state==null)throw new InvalidOperationException("Crafted hang glider material state missing");
                    state.ApplyCrafted(palette);
                }
                catch{if(entity!=null&&!entity.IsBeingDestroyed)entity.SceneDestroy();throw;}
            };
        }
        static Glyph Glyph(bool headless)
        {
            const uint hash=49373;
            if(HashedGeneralValue<Glyph>.All.Any(g=>g.Hash==hash))throw new InvalidOperationException("Hang glider glyph hash collision");
            var glyph=ScriptableObject.CreateInstance<Glyph>();glyph.name="Hang glider";GliderNative.Set(glyph,"hash",(int)hash);
            if (!headless)
            {
                const int size=128;var pixels=new Color32[size*size];
                Action<Vector2,Vector2,float> line=(a,b,r)=>{
                    var delta=b-a;float length=delta.sqrMagnitude;
                    for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                    {var p=new Vector2(x+.5f,y+.5f);float t=length==0?0:Mathf.Clamp01(Vector2.Dot(p-a,delta)/length);float alpha=Mathf.Clamp01(r+.6f-Vector2.Distance(p,a+delta*t));int index=y*size+x;byte value=(byte)Mathf.RoundToInt(alpha*255);if(value>pixels[index].a)pixels[index]=new Color32(40,28,17,value);}
                };
                var nose=new Vector2(64,111);var left=new Vector2(7,57);var right=new Vector2(121,57);var keel=new Vector2(64,59);
                line(nose,left,2);line(nose,right,2);line(left,right,2);line(nose,keel,1.5f);
                line(nose,new Vector2(36,57),1);line(nose,new Vector2(92,57),1);
                line(new Vector2(64,61),new Vector2(42,18),2);line(new Vector2(64,61),new Vector2(86,18),2);line(new Vector2(42,18),new Vector2(86,18),2);
                line(left,new Vector2(42,18),.7f);line(right,new Vector2(86,18),.7f);
                var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Hang glider recipe ink"};texture.SetPixels32(pixels);texture.Apply(false,true);
                GliderNative.Set(glyph,"sprite",Sprite.Create(texture,new Rect(0,0,size,size),Vector2.one*.5f,100));
            }
            ((Dictionary<uint,Glyph>)GliderNative.Field(typeof(HashedGeneralValue<Glyph>),"items").GetValue(null)).Add(hash,glyph);
            GliderNative.Field(typeof(HashedGeneralValue<Glyph>),"itemsByName").SetValue(null,null);return glyph;
        }
    }
}
