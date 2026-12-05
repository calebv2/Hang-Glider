using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class QuestGliderExport
{
    private const string Prefab = "Assets/HangGlider/HangGlider.prefab";
    private static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Quest/Builds"));

    [MenuItem("Hang Glider/Export Quest bundle")]
    public static void Run()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            throw new InvalidOperationException("Install Android Build Support for this Unity editor.");
        Directory.CreateDirectory(Output);
        var defaultApis = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
        var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        var vr = PlayerSettings.GetVirtualRealitySupported(BuildTargetGroup.Android);
        var stereo = PlayerSettings.stereoRenderingPath;
        try
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });
            PlayerSettings.SetVirtualRealitySupported(BuildTargetGroup.Android, true);
            PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;
            var bundle = new AssetBundleBuild { assetBundleName = "hang-glider", assetNames = new[] { Prefab } };
            var manifest = BuildPipeline.BuildAssetBundles(Output, new[] { bundle },
                BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
                BuildTarget.Android);
            if (manifest == null || !File.Exists(Path.Combine(Output, bundle.assetBundleName)))
                throw new InvalidOperationException("Hang Glider Android asset export failed.");
        }
        finally
        {
            PlayerSettings.stereoRenderingPath = stereo;
            PlayerSettings.SetVirtualRealitySupported(BuildTargetGroup.Android, vr);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, apis);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, defaultApis);
        }
    }

    public static void Verify()
    {
        var bundle = AssetBundle.LoadFromFile(Path.Combine(Output, "hang-glider"));
        if (bundle == null) throw new InvalidDataException("Cannot open the Android asset bundle.");
        GameObject model = null;
        try
        {
            var prefab = bundle.LoadAsset<GameObject>(Prefab);
            if (prefab == null) throw new InvalidDataException("Missing hang glider prefab.");
            model = UnityEngine.Object.Instantiate(prefab);
            model.SetActive(false);
            var frame = model.transform.Find("Airframe collision");
            var grip = model.transform.Find("Control bar grip");
            if (frame == null || frame.localScale != Vector3.one * HangGlider.GliderAirframe.FinishedScale ||
                grip == null || Mathf.Abs(grip.localPosition.x - .4875f) > .001f)
                throw new InvalidDataException("Unexpected Android frame or grip dimensions.");
            var layer = LayerMask.NameToLayer("NotInteractingWithPlayerBody");
            if (layer >= 0)
                foreach (var shape in frame.GetComponentsInChildren<Collider>(true)) shape.gameObject.layer = layer;
            var vertices = model.GetComponentsInChildren<MeshFilter>(true)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => model.transform.InverseTransformPoint(f.transform.TransformPoint(v))))
                .Distinct().ToArray();
            GliderLandingChecks.DropTests(model, vertices, "android-bundle");
            Debug.Log("HANG_GLIDER_ANDROID_LANDING_PASS");
        }
        finally
        {
            if (model != null) UnityEngine.Object.DestroyImmediate(model);
            bundle.Unload(true);
        }
    }
}
