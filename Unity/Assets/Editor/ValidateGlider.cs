using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class ValidateGlider
{
    static int checks;
    const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
    static FieldInfo Field(Type type,string name)
    {for(var t=type;t!=null;t=t.BaseType){var f=t.GetField(name,Flags|BindingFlags.DeclaredOnly);if(f!=null)return f;}throw new MissingFieldException(type.FullName,name);}
    [MenuItem("Hang Glider/Export proposed workbench geometry")]
    public static void ExportServerWorkbench() => Run(true);

    public static void Run() => Run(false);

    static void Run(bool exportServerWorkbench)
    {
        checks=0;
        Directory.CreateDirectory("../outputs");
        string game=Environment.GetEnvironmentVariable("HANG_GLIDER_GAME");
        AppDomain.CurrentDomain.AssemblyResolve+=(sender,args)=>{
            string name=new AssemblyName(args.Name).Name+".dll";
            foreach(string directory in new[]{game+"/A Township Tale_Data/Managed",game+"/MelonLoader/net35",game+"/Mods",Path.GetFullPath("../src/Dependencies"),Path.GetFullPath("Assets/Plugins")})
            {var path=Path.Combine(directory,name);if(File.Exists(path))return Assembly.LoadFrom(path);}return null;
        };
        var assembly=Assembly.LoadFrom(Path.GetFullPath("../src/bin/HangGlider.dll"));
        Assembly.LoadFrom(Path.GetFullPath("../src/Dependencies/ATT-Workshop-Utilities.dll"));
        var bundle=(AssetBundle)assembly.GetType("HangGlider.Core",true).GetMethod("LoadVisualBundle",Flags).Invoke(null,null);
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        Check(bundle!=null,"Bundle load");var prefab=bundle.LoadAsset<GameObject>("Assets/HangGlider/HangGlider.prefab");Check(prefab!=null,"Prefab load");
        var model=Object.Instantiate(prefab);model.SetActive(false);
        Check(model.GetComponentsInChildren<Rigidbody>(true).Length==1,"Glider must have exactly one body, including in storage");
        Check(model.GetComponentsInChildren<Collider>(true).Length==6,"Expected wing, four frame supports and control bar");
        Check(model.GetComponentsInChildren<MonoBehaviour>(true).Length==0,"Bundle must be independent of game and authoring scripts");
        var grip = model.transform.Find("Control bar grip");
        Check(grip != null && Mathf.Abs(grip.localPosition.x - .4875f) < .001f, "Compact control bar grip position");
        Check(model.transform.localScale == Vector3.one &&
            model.transform.Find("Sail and frame").localScale == Vector3.one * .75f &&
            model.transform.Find("Airframe collision").localScale == Vector3.one * .75f &&
            model.transform.Find("Control bar collision").localScale == Vector3.one * .75f, "Finished glider scale");
        var renderers=model.GetComponentsInChildren<Renderer>(true);Check(renderers.Length<=32,"Excessive draw calls");
        foreach(var renderer in renderers)foreach(var material in renderer.sharedMaterials)
        {Check(material.shader.name=="ATTHangGlider/Lit"&&material.GetFloat("_Glow")==0&&material.enableInstancing,"Lit stereo material configuration");Check(!UnityEditor.ShaderUtil.ShaderHasError(material.shader),"Shader compilation error");}
        foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            var m=filter.sharedMesh;Check(m.isReadable&&m.vertexCount>0&&m.normals.Length==m.vertexCount,"Invalid authoring mesh");
            foreach(var p in m.vertices)Check(!float.IsNaN(p.x)&&!float.IsInfinity(p.x)&&Mathf.Abs(p.x)<3&&p.y>-.1f&&p.y<1.6f&&Mathf.Abs(p.z)<1.8f,"Invalid glider vertex bounds");
        }
        assembly.GetType("HangGlider.Core",true).GetMethod("PrepareWorkshop",Flags).Invoke(null,new object[]{model});
        var workshop=model.GetComponents<MonoBehaviour>().Single(c=>c.GetType().FullName=="ATT_Workshop_Utilities.Item");
        var tags=(Array)workshop.GetType().GetField("PickupTags").GetValue(workshop);
        Check(tags.Cast<object>().Select(v=>v.ToString()).SequenceEqual(new[]{"All"}),"Actual runtime item factory reintroduces Bag tag or loses All storage tag");
        var pickup=model.GetComponents<MonoBehaviour>().Single(c=>c.GetType().FullName=="ATT_Workshop_Utilities.Pickup");
        Check(Convert.ToInt32(pickup.GetType().GetField("interactionAllowance").GetValue(pickup))==1,"Actual factory blocks two local hands");
        var point=model.transform.Find("Control bar grip").GetComponents<MonoBehaviour>().Single(c=>c.GetType().Name=="GrabPoint");
        var gripTravel = (Vector3)point.GetType().GetField("Linear").GetValue(point);
        Check(Mathf.Abs(gripTravel.x + .975f) < .001f &&
            gripTravel.y == 0 && gripTravel.z == 0, "Two-hand grip travel must follow the resized control bar");
        var crafting=assembly.GetType("HangGlider.GliderCrafting",true);
        VerifyClosedSail(model);
        if (exportServerWorkbench)
        {
            var proposed=(Array)crafting.GetMethod("BuildStages",Flags).Invoke(null,new object[]{model});
            using (var writer = new BinaryWriter(File.Create("../outputs/proposed-workbench.bin")))
            {
                writer.Write(1);
                writer.Write(proposed.Length);
                foreach (var stage in proposed)
                {
                    WriteMesh(writer, StageMesh(stage, "Mesh"));
                    WriteMesh(writer, StageMesh(stage, "CollisionMesh"));
                }
            }
            Debug.Log("HANG_GLIDER_SERVER_GEOMETRY_EXPORTED");
            return;
        }
        using(var stream=assembly.GetManifestResourceStream("HangGlider.Resources.workbench"))
        using(var sha=SHA256.Create())
            Check(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")=="44E05B797D466FA9D50DD8355A293FE971972DBA804683B586F8E3B6531C6C11","Released Workbench/v1 data changed");
        var stages=(Array)assembly.GetType("HangGlider.GliderServerGeometry",true).GetMethod("LoadStages",Flags).Invoke(null,null);
        Check(stages.Length==10,"Ten construction parts");
        VerifyServerGeometry(assembly, model, stages);
        GliderStreamingChecks.Run(assembly);
        var totals=new Dictionary<uint,int>();Bounds bounds=new Bounds();bool first=true;
        foreach(var stage in stages)
        {
            var type=stage.GetType();uint source=(uint)type.GetField("IngredientPrefabHash").GetValue(stage);int level=(int)type.GetField("Level").GetValue(stage);
            totals[source]=totals.ContainsKey(source)?totals[source]+1:1;Check(level==(source==61674?0:source==34570?1:2),"Native assembly order");
            var mesh=(Mesh)type.GetField("Mesh").GetValue(stage);var collision=(Mesh)type.GetField("CollisionMesh").GetValue(stage);
            Check(mesh.isReadable&&collision.isReadable&&collision.triangles.Length==36,"Simple closed acceptance mesh");
            if(first){bounds=mesh.bounds;first=false;}else bounds.Encapsulate(mesh.bounds);
        }
        Check(totals[61674]==4&&totals[34570]==4&&totals[43836]==2,"Recipe counts");
        Check(bounds.size.x<.65f&&bounds.size.z<.4f&&bounds.min.y>=.045f,"Assembly must fit above native bench");
        MaterialPalette(assembly,model);
        File.WriteAllText("../outputs/Unity-verification.txt","PASS. After forced displacement and detachment, both glider templates recovered the native slot's position, rotation and bubble scale on a moving backpack fixture. Stored contacts were disabled and restored on undock. Ground collision, area streaming, grip recovery, material colors and published recipe geometry also passed.\n");
        Debug.Log("HANG_GLIDER_UNITY_PASS "+checks);
    }
    static Mesh StageMesh(object stage, string name) => (Mesh)stage.GetType().GetField(name).GetValue(stage);

    static void VerifyClosedSail(GameObject model)
    {
        var ids=new Dictionary<Vector3Int,int>();
        var edges=new Dictionary<Vector2Int,Vector2Int>();
        for(int i=4;i<=7;i++)
        {
            var panel=model.transform.Find("Sail and frame/Piece"+i.ToString("D2"));
            foreach(var filter in panel.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;
                var points=mesh.vertices;var normals=mesh.normals;var triangles=mesh.triangles;
                var vertices=new int[points.Length];
                for(int v=0;v<points.Length;v++)
                {
                    var position=Vector3Int.RoundToInt(points[v]*1000000);
                    if(!ids.TryGetValue(position,out vertices[v])){vertices[v]=ids.Count;ids.Add(position,vertices[v]);}
                }
                for(int t=0;t<triangles.Length;t+=3)
                {
                    int a=triangles[t],b=triangles[t+1],c=triangles[t+2];
                    var face=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
                    Check(Vector3.Dot(face,normals[a]+normals[b]+normals[c])>0,"Sail has a collapsed or reversed face on "+filter.name);
                    for(int j=0;j<3;j++)
                    {
                        int from=vertices[triangles[t+j]],to=vertices[triangles[t+(j+1)%3]];
                        var key=new Vector2Int(Mathf.Min(from,to),Mathf.Max(from,to));
                        edges.TryGetValue(key,out var state);
                        edges[key]=state+new Vector2Int(1,from<to?1:-1);
                    }
                }
            }
        }
        Check(edges.Values.All(v=>v==new Vector2Int(2,0)),"Sail has a hole, overlapping strip or open tip");
    }

    static void WriteMesh(BinaryWriter writer, Mesh mesh)
    {
        if (mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles)
            throw new InvalidOperationException("Hang glider workbench meshes must have a single triangle submesh");
        WriteVectors(writer, mesh.vertices);
        WriteVectors(writer, mesh.normals);
        var uv = mesh.uv;
        writer.Write(uv.Length);
        foreach (var point in uv) { writer.Write(point.x); writer.Write(point.y); }
        var colors = mesh.colors32;
        writer.Write(colors.Length);
        foreach (var color in colors)
        {
            writer.Write(color.r); writer.Write(color.g); writer.Write(color.b); writer.Write(color.a);
        }
        var triangles = mesh.GetIndices(0);
        writer.Write(triangles.Length);
        foreach (var index in triangles) writer.Write(index);
    }

    static void WriteVectors(BinaryWriter writer, Vector3[] vectors)
    {
        writer.Write(vectors.Length);
        foreach (var point in vectors) { writer.Write(point.x); writer.Write(point.y); writer.Write(point.z); }
    }

    static void VerifyServerGeometry(Assembly assembly, GameObject visual, Array stages)
    {
        var server = assembly.GetType("HangGlider.GliderServerGeometry", true);
        var body = (GameObject)server.GetMethod("CreateBody", Flags).Invoke(null, new object[] { null });
        Check(body.GetComponentsInChildren<Renderer>(true).Length == 0, "Server has visual renderers");
        var bodyPhysics = body.GetComponentsInChildren<Rigidbody>(true).Single();
        var visualPhysics = visual.GetComponentsInChildren<Rigidbody>(true).Single();
        Check(bodyPhysics.mass == visualPhysics.mass && bodyPhysics.interpolation == visualPhysics.interpolation
            && bodyPhysics.drag == visualPhysics.drag && bodyPhysics.angularDrag == visualPhysics.angularDrag
            && bodyPhysics.useGravity == visualPhysics.useGravity && bodyPhysics.constraints == visualPhysics.constraints,
            "Headless rigidbody differs from the client");
        Check(body.transform.Find("Control bar grip").localPosition == visual.transform.Find("Control bar grip").localPosition,
            "Headless grip differs from the client");
        assembly.GetType("HangGlider.Core", true).GetMethod("PrepareWorkshop", Flags).Invoke(null, new object[] { body });
        GliderLandingChecks.Run(assembly, visual, body);

        var serverStages = (Array)server.GetMethod("LoadStages", Flags).Invoke(null, null);
        Check(stages.Length == serverStages.Length, "Server and client stage counts differ");
        var syncLib = stages.GetValue(0).GetType().Assembly;
        var fingerprint = syncLib.GetType("SyncLib.Crafting.WorkbenchRecipeFingerprint", true).GetMethod("Mesh", Flags);
        for (int index = 0; index < stages.Length; index++)
        {
            var clientStage = stages.GetValue(index);
            var serverStage = serverStages.GetValue(index);
            foreach (var field in new[] { "IngredientPrefabHash", "Level", "ResultPartHash", "FailureHealth" })
            {
                var info = clientStage.GetType().GetField(field);
                Check(Equals(info.GetValue(clientStage), info.GetValue(serverStage)), "Stage mismatch: " + field);
            }
            foreach (var field in new[] { "Mesh", "CollisionMesh" })
            {
                using (var clientData = new MemoryStream())
                using (var serverData = new MemoryStream())
                using (var clientWriter = new BinaryWriter(clientData))
                using (var serverWriter = new BinaryWriter(serverData))
                {
                    fingerprint.Invoke(null, new object[] { clientWriter, StageMesh(clientStage, field) });
                    fingerprint.Invoke(null, new object[] { serverWriter, StageMesh(serverStage, field) });
                    Check(clientData.ToArray().SequenceEqual(serverData.ToArray()), "SyncLib geometry mismatch: " + field + " " + index);
                }
            }
        }
        Object.DestroyImmediate(body);
    }
    static void MaterialPalette(Assembly assembly,GameObject model)
    {
        var native=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("PhysicalMaterial",false)).First(t=>t!=null);
        var hashed=native.BaseType;var items=Field(hashed,"items");var original=items.GetValue(null);
        var map=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(uint),native));
        var channels=Field(native,"materialChannels");var channelType=channels.FieldType.GetElementType();
        var colors=new Color[10];var expectedTextures=new Texture2D[10];var hashes=new uint[10];
        for(int i=0;i<10;i++)
        {
            hashes[i]=(uint)(61000+i);colors[i]=Color.HSVToRGB(i/10f,.75f,.85f);
            var mat=new Material(Shader.Find("Standard")){color=colors[i]};var texture=new Texture2D(2,2);texture.SetPixels(Enumerable.Repeat(Color.white,4).ToArray());texture.Apply();expectedTextures[i]=texture;
            mat.mainTexture=texture;mat.mainTextureScale=new Vector2(1+i*.1f,1);
            var material=ScriptableObject.CreateInstance(native);material.name="Test native material "+i;Field(native,"hash").SetValue(material,(int)hashes[i]);
            var channel=Activator.CreateInstance(channelType,true);Field(channelType,"nonDeformingMaterial").SetValue(channel,mat);Field(channelType,"material").SetValue(channel,mat);
            var array=Array.CreateInstance(channelType,1);array.SetValue(channel,0);channels.SetValue(material,array);map.Add(hashes[i],material);
        }
        items.SetValue(null,map);
        try
        {
            var appearance=assembly.GetType("HangGlider.GliderMaterialAppearance",true);
            Check((bool)appearance.GetMethod("Apply",Flags).Invoke(null,new object[]{model,hashes}),"Apply all ten actual native material choices");
            for(int i=0;i<10;i++)
            {
                string name=i<4?"Oiled timber":i<8?"Woven sailcloth":"Hemp lashing";
                var material=model.transform.Find("Sail and frame/Piece"+i.ToString("D2")+"/"+name).GetComponent<Renderer>().sharedMaterial;
                Check(Vector4.Distance(material.color,colors[i])<.0001f,"Lost section tint "+i);
                Check(material.mainTexture==expectedTextures[i]&&Mathf.Abs(material.mainTextureScale.x-(1+i*.1f))<.0001f,"Lost section texture/UV transform "+i);
            }
        }
        finally{items.SetValue(null,original);}
    }
}
