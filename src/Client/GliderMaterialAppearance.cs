using System.Collections.Generic;
using Alta;
using UnityEngine;

namespace HangGlider
{
    internal static class GliderMaterialAppearance
    {
        static readonly Dictionary<uint,Material> cache=new Dictionary<uint,Material>();
        internal static bool Apply(GameObject root,uint[] palette)
        {
            var art=root.transform.Find("Sail and frame");if(art==null)return false;
            var resolved=new Material[palette.Length];
            for(int i=0;i<palette.Length;i++)
            {
                resolved[i]=Resolve(palette[i]);if(resolved[i]==null)return false;
            }
            for(int i=0;i<palette.Length;i++)
            {
                var part=art.Find("Piece"+i.ToString("D2"));if(part==null)return false;
                // Preserve sewn seams, bindings and metal collars. Each crafted
                // input colors its own timber, canvas or rope assembly.
                string surface=i<4?"Oiled timber":i<8?"Woven sailcloth":"Hemp lashing";
                var renderer=part.Find(surface)?.GetComponent<Renderer>();if(renderer==null)return false;
                renderer.sharedMaterial=resolved[i];
            }
            return true;
        }
        static Material Resolve(uint hash)
        {
            Material material;if(cache.TryGetValue(hash,out material)&&material!=null)return material;
            var physical=HashedGeneralValue<PhysicalMaterial>.Get(hash);if(physical==null)return null;
            var source=physical.GetNonAtlasedNonDeformingMaterial(PhysicalMaterialChannel.A);
            if(source==null)source=physical.GetMaterial(PhysicalMaterialChannel.A);
            var shader=Shader.Find("ATTHangGlider/Lit");if(source==null||shader==null)return null;
            material=new Material(shader){name="Hang glider - "+physical.name,enableInstancing=true};
            material.mainTexture=source.mainTexture;
            material.mainTextureScale=source.mainTextureScale;material.mainTextureOffset=source.mainTextureOffset;
            material.color=source.HasProperty("_Color")?source.GetColor("_Color"):Color.white;
            material.SetFloat("_UseAtlas",0);material.SetFloat("_Glow",0);
            GliderStereo.Register(material);cache[hash]=material;return material;
        }
        internal static void Dispose(){foreach(var m in cache.Values)if(m!=null)Object.Destroy(m);cache.Clear();}
    }
}
