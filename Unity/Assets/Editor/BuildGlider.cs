using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using HangGlider;

public static class BuildGlider
{
    const string Folder="Assets/HangGlider";
    static Material wood,canvas,rope,edge,iron,stitchedEdge;
    static int meshId;
    static GameObject Group(Transform parent,string name){var g=new GameObject(name);g.transform.SetParent(parent,false);return g;}
    static T Save<T>(T asset,string name) where T:UnityEngine.Object
    {
        var path=Folder+"/"+name;
        var existing=AssetDatabase.LoadAssetAtPath<T>(path);
        if(existing==null){AssetDatabase.CreateAsset(asset,path);return asset;}
        asset.name=existing.name;
        EditorUtility.CopySerialized(asset,existing);
        EditorUtility.SetDirty(existing);
        UnityEngine.Object.DestroyImmediate(asset);
        return existing;
    }

    [MenuItem("Hang Glider/Rebuild model and preview")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);meshId=0;
        wood=Surface("Oiled timber",new Color(.39f,.23f,.105f),0);
        canvas=Surface("Woven sailcloth",new Color(.78f,.68f,.46f),1);
        rope=Surface("Hemp lashing",new Color(.42f,.31f,.16f),2);
        edge=Surface("Dark sail binding",new Color(.40f,.235f,.135f),4);
        stitchedEdge=Surface("Saddle stitched binding",new Color(.40f,.235f,.135f),5);
        iron=Surface("Forged fittings",new Color(.20f,.23f,.24f),3);
        var root=new GameObject("Glider");root.SetActive(false);
        var body=root.AddComponent<Rigidbody>();body.mass=8;body.interpolation=RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
        var grip=Group(root.transform,"Control bar grip");grip.transform.localPosition=new Vector3(.65f,0,0);
        var c=Group(root.transform,"Control bar collision").AddComponent<CapsuleCollider>();c.direction=0;c.radius=.047f;c.height=GliderAirframe.BarColliderLength;
        var wing=GliderAirframe.AddCollision(root.transform);
        wing.sharedMesh=Save(wing.sharedMesh,"Wing ground collision.asset");
        var art=Group(root.transform,"Sail and frame").transform;
        var parts=new Transform[10];for(int i=0;i<parts.Length;i++)parts[i]=Group(art,"Piece"+i.ToString("D2")).transform;
        // Four structural assemblies: each is an actual construction component.
        var nose=GliderAirframe.Nose;var tail=GliderAirframe.Tail;
        for(int side=0;side<2;side++)
        {
            int sign=side==0?-1:1;var p=parts[side];
            Tube(p,"Tapered leading spar",nose,GliderAirframe.Rail(sign,.973f),.047f,.025f,wood,12);
            var rib=new List<Vector3>();
            for(int station=0;station<=12;station++)rib.Add(GliderSail.RibPoint(sign,.5f,station));
            Sweep(p,"Bent sail batten",rib,.012f,wood,8);
        }
        Tube(parts[2],"Central keel",nose,tail,.052f,.041f,wood,10);
        var cross=GliderAirframe.CrossSpar;
        Tube(parts[2],"Cross spar",new Vector3(-cross.x,cross.y,cross.z),cross,.033f,.033f,wood,10);
        var apex=GliderAirframe.Apex;
        Tube(parts[3],"Left control upright",new Vector3(-.69f,0,0),apex,.034f,.034f,wood,10);
        Tube(parts[3],"Right control upright",new Vector3(.69f,0,0),apex,.034f,.034f,wood,10);
        Tube(parts[3],"Control bar",new Vector3(-.73f,0,0),new Vector3(.73f,0,0),.033f,.033f,wood,10);
        for(int s=-1;s<=1;s+=2)
        {
            Tube(parts[3],"Control bar leather grip",new Vector3(s*.18f,0,0),new Vector3(s*.61f,0,0),.039f,.039f,edge,10);
            for(int n=0;n<8;n++)Tube(parts[3],"Grip stitching",new Vector3(s*(.20f+n*.052f),-.012f,-.035f),new Vector3(s*(.217f+n*.052f),.016f,-.034f),.0026f,.0026f,rope,5);
        }
        // The hem, spar sleeve and tip pocket are cut into the sail surface.
        for(int i=0;i<4;i++)
        {
            int sign=i<2?-1:1;float lo=(i%2)*.5f,hi=lo+.5f;
            GliderSail.Build(sign,lo,hi,out var panel,out var binding,out var seam);
            MeshObject(parts[4+i],"Cambered canvas panel",panel,canvas);
            MeshObject(parts[4+i],"Folded perimeter and panel binding",binding,edge);
            if(seam!=null)MeshObject(parts[4+i],"Saddle stitch",seam,stitchedEdge);
        }
        for(int side=0;side<2;side++)
        {
            int sign=side==0?-1:1;var p=parts[8+side];
            var anchor=Vector3.Lerp(new Vector3(sign*.69f,0,0),apex,.055f);
            Tube(p,"Wing bracing rope",anchor,new Vector3(sign*cross.x,cross.y,cross.z),.008f,.008f,rope,8);
            Tube(p,"Forward rigging",anchor,Vector3.Lerp(nose,tail,.035f),.008f,.008f,rope,8);
            Tube(p,"Rear rigging",anchor,Vector3.Lerp(tail,nose,.025f),.008f,.008f,rope,8);
            var upright=(apex-new Vector3(sign*.69f,0,0)).normalized;
            var radial=Vector3.Cross(upright,Vector3.forward).normalized;
            var turns=new List<Vector3>();
            for(int n=0;n<=48;n++)
            {
                float t=n/48f, angle=t*Mathf.PI*8;
                var normal=radial*Mathf.Cos(angle)+Vector3.Cross(upright,radial)*Mathf.Sin(angle);
                turns.Add(anchor+upright*((t-.5f)*.049f)+normal*.035f);
            }
            Sweep(p,"Control joint lashing",turns,.006f,rope,8);
            Tube(p,"Control frame collar",new Vector3(sign*.65f,0,0),new Vector3(sign*.71f,0,0),.045f,.045f,iron,10);
        }
        CombineParts(parts);SaveMeshes(root);
        GliderAirframe.ResizeFinishedBody(root.transform);
        var path=Folder+"/HangGlider.prefab";PrefabUtility.SaveAsPrefabAsset(root,path);UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        ExportEditedPrefab();
        Preview();Debug.Log("GLIDER_BUILD_COMPLETE");
    }

    [MenuItem("Hang Glider/Export edited prefab")]
    public static void ExportEditedPrefab()
    {
        AssetDatabase.SaveAssets();Directory.CreateDirectory("../src/Builds");
        var manifest=BuildPipeline.BuildAssetBundles(Path.GetFullPath("../src/Builds"),new[]{new AssetBundleBuild{assetBundleName="hang-glider",assetNames=new[]{Folder+"/HangGlider.prefab"}}},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.ForceRebuildAssetBundle,BuildTarget.StandaloneWindows64);
        if(manifest==null)throw new InvalidOperationException("Hang glider bundle export failed");
    }

    static void Tube(Transform parent,string name,Vector3 a,Vector3 b,float startRadius,float endRadius,Material material,int sides)
    {
        Sweep(parent,name,new[] { a,b },startRadius,material,sides,endRadius);
    }

    static void Sweep(Transform parent,string name,IList<Vector3> path,float radius,Material material,int sides,float? endRadius=null)
    {
        var vertices=new List<Vector3>();var normals=new List<Vector3>();
        var uvs=new List<Vector2>();var indices=new List<int>();
        Vector3 first=(path[1]-path[0]).normalized;
        Vector3 radial=Vector3.Cross(first,Mathf.Abs(first.y)>.9f?Vector3.forward:Vector3.up).normalized;
        Vector3 prior=first;float distance=0;
        for(int row=0;row<path.Count;row++)
        {
            Vector3 tangent=(path[Mathf.Min(row+1,path.Count-1)]-path[Mathf.Max(0,row-1)]).normalized;
            radial=Quaternion.FromToRotation(prior,tangent)*radial;
            Vector3 up=Vector3.Cross(tangent,radial).normalized;
            prior=tangent;
            if(row>0)distance+=Vector3.Distance(path[row-1],path[row]);
            float size=Mathf.Lerp(radius,endRadius??radius,row/(float)(path.Count-1));
            for(int k=0;k<=sides;k++)
            {
                float turn=k/(float)sides;float angle=turn*Mathf.PI*2;
                var normal=radial*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                vertices.Add(path[row]+normal*size);normals.Add(normal);uvs.Add(new Vector2(turn,distance*3));
                if(row==0||k==sides)continue;
                int i=row*(sides+1)+k,j=i-sides-1;
                indices.AddRange(new[]{j,j+1,i,j+1,i+1,i});
            }
        }
        for(int end=0;end<2;end++)
        {
            int row=end==0?0:path.Count-1, ring=row*(sides+1), center=vertices.Count;
            Vector3 normal=end==0?-first:prior;
            vertices.Add(path[row]);normals.Add(normal);uvs.Add(Vector2.one*.5f);
            for(int k=0;k<sides;k++)
            {
                float angle=k*Mathf.PI*2/sides;
                vertices.Add(vertices[ring+k]);normals.Add(normal);
                uvs.Add(new Vector2(.5f+.5f*Mathf.Cos(angle),.5f+.5f*Mathf.Sin(angle)));
                int a=center+1+k,b=center+1+(k+1)%sides;
                indices.AddRange(end==0?new[]{center,b,a}:new[]{center,a,b});
            }
        }
        var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);
        mesh.SetTriangles(indices,0);mesh.RecalculateBounds();MeshObject(parent,name,mesh,material);
    }
    static void MeshObject(Transform p,string name,Mesh m,Material mat)
    {var obj=Group(p,name);obj.AddComponent<MeshFilter>().sharedMesh=m;obj.AddComponent<MeshRenderer>().sharedMaterial=mat;}
    static Material Surface(string name,Color color,int style)
    {
        const int size=128;var tex=new Texture2D(size,size,TextureFormat.RGB24,true);tex.name=name+" texture";
        var pixels=new Color[size*size];var random=new System.Random(style+71);
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float v=.96f+(float)random.NextDouble()*.065f;
            if(style==0)v+=Mathf.Sin(x*.37f+Mathf.Sin(y*.07f)*2)*.075f;
            if(style==1)v*=1+.028f*Mathf.Cos(x*Mathf.PI*.5f)+.023f*Mathf.Cos(y*Mathf.PI*.5f)+.018f*Mathf.Cos((x+y)*Mathf.PI*.25f);
            if(style==2)v*=Mathf.Sin((x+y)*.36f)*.10f+1;
            if(style==4)v*=1+.03f*Mathf.Sin(y*.39f+2*Mathf.Sin(x*.098f));
            Color dye=color*v;
            if(style==5)
            {
                float u=(x+.5f)/size-.5f, h=(y+.5f)/size-.5f-u*.18f;
                float stitch=new Vector2(Mathf.Max(0,Mathf.Abs(u)-.155f)*1.55f,h).magnitude;
                float thread=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.057f,.086f,stitch));
                float groove=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.15f,stitch));
                dye=Color.Lerp(dye*(1-.32f*groove),new Color(.76f,.60f,.40f)*v,thread);
            }
            pixels[y*size+x]=dye;
        }
        tex.SetPixels(pixels);tex.Apply();tex=Save(tex,name+".asset");
        var material=new Material(Shader.Find("ATTHangGlider/Lit")){name=name,mainTexture=tex};material.SetFloat("_UseAtlas",0);material.enableInstancing=true;return Save(material,name+".mat");
    }
    static void SaveMeshes(GameObject root)
    {foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))f.sharedMesh=Save(f.sharedMesh,"Mesh"+(meshId++).ToString("D3")+".asset");}
    static void CombineParts(Transform[] parts)
    {
        foreach(var part in parts)
        {
            var filters=part.GetComponentsInChildren<MeshFilter>();
            foreach(var group in filters.GroupBy(f=>f.GetComponent<Renderer>().sharedMaterial))
            {
                var combines=group.Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=part.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray();
                var mesh=new Mesh{name=part.name+" "+group.Key.name};mesh.indexFormat=IndexFormat.UInt32;mesh.CombineMeshes(combines,true,true);mesh.RecalculateBounds();MeshObject(part,group.Key.name,mesh,group.Key);
            }
            foreach(var f in filters){UnityEngine.Object.DestroyImmediate(f.sharedMesh);UnityEngine.Object.DestroyImmediate(f.gameObject);}
        }
    }

    [MenuItem("Hang Glider/Open preview")]
    public static void Preview()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/HangGlider.prefab");
        var glider=(GameObject)PrefabUtility.InstantiatePrefab(prefab);glider.SetActive(true);glider.GetComponent<Rigidbody>().isKinematic=true;
        var camera=new GameObject("Preview camera").AddComponent<Camera>();camera.fieldOfView=40;camera.aspect=1.4f;
        var renderers=glider.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
        var direction=new Vector3(2.3f,1.9f,-5.8f).normalized;camera.transform.rotation=Quaternion.LookRotation(-direction);
        float tangent=Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f),distance=0;
        foreach(var filter in glider.GetComponentsInChildren<MeshFilter>())
        foreach(var vertex in filter.sharedMesh.vertices)
        {
            var corner=filter.transform.TransformPoint(vertex)-bounds.center;float depth=Vector3.Dot(corner,camera.transform.forward);
            distance=Mathf.Max(distance,Mathf.Abs(Vector3.Dot(corner,camera.transform.right))*1.12f/(tangent*camera.aspect)-depth,Mathf.Abs(Vector3.Dot(corner,camera.transform.up))*1.12f/tangent-depth);
        }
        camera.transform.position=bounds.center+direction*distance;
        camera.backgroundColor=new Color(.12f,.16f,.18f);camera.clearFlags=CameraClearFlags.SolidColor;
        var light=new GameObject("Sun").AddComponent<Light>();light.type=LightType.Directional;light.transform.eulerAngles=new Vector3(46,-34,0);light.intensity=1.25f;
        var fill=new GameObject("Preview fill").AddComponent<Light>();fill.type=LightType.Directional;fill.transform.rotation=Quaternion.LookRotation(new Vector3(-.45f,.85f,.25f));fill.intensity=.72f;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.39f,.41f);
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),Folder+"/HangGlider_Preview.unity");
        SaveView(camera,"HangGlider-preview",1400,1000);
        var tip=GliderAirframe.Rail(1,.941f)+new Vector3(0,0,-.084f);
        camera.transform.position=tip+new Vector3(.41f,-.22f,-.48f);
        camera.transform.LookAt(tip);
        camera.nearClipPlane=.015f;
        SaveView(camera,"HangGlider-wingtip",1000,680);
        camera.transform.position=bounds.center+direction*distance;
        camera.transform.rotation=Quaternion.LookRotation(-direction);
        camera.nearClipPlane=.3f;
        camera.aspect=1.4f;
    }
    static void SaveView(Camera camera,string name,int width,int height)
    {
        var render=new RenderTexture(width,height,24){antiAliasing=4};camera.aspect=width/(float)height;camera.targetTexture=render;camera.Render();RenderTexture.active=render;
        var image=new Texture2D(render.width,render.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,render.width,render.height),0,0);image.Apply();
        Directory.CreateDirectory("../outputs");File.WriteAllBytes("../outputs/"+name+".png",image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=null;render.Release();UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(render);
    }
}
