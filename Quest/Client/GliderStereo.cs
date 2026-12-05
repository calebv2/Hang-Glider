using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace HangGlider;

internal static class GliderStereo
{
    private const string Instanced = "HANG_GLIDER_STEREO";
    private const string Multiview = "HANG_GLIDER_MULTIVIEW";
    private static readonly HashSet<Material> Materials = new();
    private static readonly Stack<XRSettings.StereoRenderingMode> Cameras = new();
    private static Camera.CameraCallback before;
    private static Camera.CameraCallback after;
    private static XRSettings.StereoRenderingMode currentMode;

    internal static void Configure(GameObject template)
    {
        foreach (var renderer in template.GetComponentsInChildren<Renderer>(true))
        foreach (var material in renderer.sharedMaterials)
        {
            if (material != null && material.shader != null && material.shader.name == "ATTHangGlider/Lit")
                Register(material);
        }

        if (before != null)
            return;
        before = (Action<Camera>)BeforeCamera;
        after = (Action<Camera>)AfterCamera;
        Camera.onPreCull = Il2CppSystem.Delegate.Combine(Camera.onPreCull, before).Cast<Camera.CameraCallback>();
        Camera.onPostRender = Il2CppSystem.Delegate.Combine(Camera.onPostRender, after).Cast<Camera.CameraCallback>();
    }

    internal static void Register(Material material)
    {
        material.enableInstancing = true;
        Apply(material, currentMode);
        Materials.Add(material);
    }

    private static void BeforeCamera(Camera camera)
    {
        Cameras.Push(currentMode);
        SetMode(camera != null && camera.stereoEnabled ? XRSettings.stereoRenderingMode : XRSettings.StereoRenderingMode.MultiPass);
    }

    private static void AfterCamera(Camera camera)
    {
        SetMode(Cameras.Count == 0 ? XRSettings.StereoRenderingMode.MultiPass : Cameras.Pop());
    }

    private static void SetMode(XRSettings.StereoRenderingMode mode)
    {
        if (mode == currentMode)
            return;
        currentMode = mode;
        foreach (var material in Materials)
        {
            if (material != null)
                Apply(material, mode);
        }
    }

    private static void Apply(Material material, XRSettings.StereoRenderingMode mode)
    {
        if (mode == XRSettings.StereoRenderingMode.SinglePassInstanced)
            material.EnableKeyword(Instanced);
        else
            material.DisableKeyword(Instanced);

        if (mode == XRSettings.StereoRenderingMode.SinglePassMultiview)
            material.EnableKeyword(Multiview);
        else
            material.DisableKeyword(Multiview);
    }

    internal static void Dispose()
    {
        if (before != null)
        {
            Camera.onPreCull = Il2CppSystem.Delegate.Remove(Camera.onPreCull, before)?.Cast<Camera.CameraCallback>();
            Camera.onPostRender = Il2CppSystem.Delegate.Remove(Camera.onPostRender, after)?.Cast<Camera.CameraCallback>();
            before = null;
            after = null;
        }
        SetMode(XRSettings.StereoRenderingMode.MultiPass);
        Cameras.Clear();
        Materials.Clear();
    }
}
