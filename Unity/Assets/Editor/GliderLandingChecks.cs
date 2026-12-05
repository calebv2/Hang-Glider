using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

internal static class GliderLandingChecks
{
    const BindingFlags Methods = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    internal static void Run(Assembly mod, GameObject client, GameObject server)
    {
        var shapes = client.GetComponentsInChildren<Collider>(true);
        var peerShapes = server.GetComponentsInChildren<Collider>(true).ToDictionary(c => c.name);
        Require(shapes.Length == 6 && peerShapes.Count == 6, "Compound collider count");
        int frameLayer = LayerMask.NameToLayer("NotInteractingWithPlayerBody");
        foreach (var shape in shapes)
        {
            var peer = peerShapes[shape.name];
            Require(!shape.isTrigger && !peer.isTrigger && shape.enabled && peer.enabled
                && shape.GetType() == peer.GetType() && shape.gameObject.layer == peer.gameObject.layer
                && shape.transform.localToWorldMatrix == peer.transform.localToWorldMatrix, "Collider mismatch: " + shape.name);
            Require(shape.gameObject.layer == (shape.name == "Control bar collision" ? 0 : frameLayer), "Collider layer: " + shape.name);
            if (shape is CapsuleCollider cap)
            {
                var other = (CapsuleCollider)peer;
                Require(cap.direction == other.direction && cap.radius == other.radius && cap.height == other.height
                    && cap.center == other.center, "Capsule dimensions: " + cap.name);
            }
            else
            {
                var wing = (MeshCollider)shape;
                var other = (MeshCollider)peer;
                Require(wing.convex && other.convex && wing.sharedMesh.vertexCount <= 128
                    && wing.sharedMesh.vertices.SequenceEqual(other.sharedMesh.vertices)
                    && wing.sharedMesh.triangles.SequenceEqual(other.sharedMesh.triangles), "Wing envelopes differ");
            }
        }
        var art = client.GetComponentsInChildren<MeshFilter>(true)
            .SelectMany(f => f.sharedMesh.vertices.Select(v => client.transform.InverseTransformPoint(f.transform.TransformPoint(v))))
            .Distinct().ToArray();
        foreach (var template in new[] { client, server })
        {
            DropTests(template, art, template == client ? "client" : "server");
            VerifyDock(mod, template);
        }
    }

    internal static void DropTests(GameObject template, Vector3[] art, string role)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var origin = new Vector3(128, 0, 0);
        bool wasAutomatic = Physics.autoSimulation;
        var ground = new Mesh { vertices = new[] {new Vector3(-80,0,-80), new Vector3(-80,0,80), new Vector3(80,0,80), new Vector3(80,0,-80)},
            triangles = new[] {0,1,2,0,2,3} };
        try
        {
            var world = scene.GetPhysicsScene();
            Require(world != Physics.defaultPhysicsScene || Application.isBatchMode,"Run the landing checks in Unity batch mode");
            Physics.autoSimulation = false;
            var floor = new GameObject("Ground");
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = origin;
            floor.AddComponent<MeshCollider>().sharedMesh = ground;
            var poses = new[] {Vector3.zero, new Vector3(0,0,180), new Vector3(0,0,89), new Vector3(0,0,-89),
                new Vector3(90,0,0), new Vector3(-90,0,0), new Vector3(33,24,-22)};
            for (int i = 0; i < poses.Length; i++)
            {
                floor.transform.rotation = Quaternion.Euler(0, 0, i == 6 ? 12 : 0);
                var instance = Object.Instantiate(template);
                try
                {
                    SceneManager.MoveGameObjectToScene(instance, scene);
                    instance.transform.position = origin + Vector3.up * 5;
                    instance.SetActive(true);
                    Physics.SyncTransforms();
                    if (i == 0)
                    {
                        Require(instance.GetComponentsInChildren<Collider>().All(c=>c.attachedRigidbody==instance.GetComponent<Rigidbody>()),
                            "Airframe collider has a separate body");
                        var wing = instance.GetComponentInChildren<MeshCollider>();
                        float scale = HangGlider.GliderAirframe.FinishedScale;
                        foreach (var xz in new[]{new Vector2(0,1.58f), new Vector2(0,-1.29f), new Vector2(-2.78f,-1.19f),
                            new Vector2(2.78f,-1.19f), new Vector2(-1,0), new Vector2(1,0)})
                            Require(wing.Raycast(new Ray(origin + Vector3.up * 8 + new Vector3(xz.x,0,xz.y) * scale, Vector3.down), out _, 3), "Missing wing contact at " + xz);
                        Require(!world.Raycast(origin + Vector3.up * 5 + new Vector3(0,.5f,-1.2f) * scale,Vector3.forward,2.3f * scale), "Pilot space is obstructed");
                    }
                    var rb = instance.GetComponent<Rigidbody>();
                    Require(rb.collisionDetectionMode==CollisionDetectionMode.ContinuousSpeculative,"Missing predictive wing contacts");
                    rb.rotation = Quaternion.Euler(poses[i]);
                    rb.velocity = new Vector3(i == 6 ? 2 : 0, -7, 0);
                    Vector3 normal = floor.transform.up;
                    float lowest = float.MaxValue, settled = 0;
                    for (int step = 0; step < 400; step++)
                    {
                        world.Simulate(.02f);
                        if (step > 75 && step % 4 != 0 && step < 390) continue;
                        var localNormal = Quaternion.Inverse(rb.rotation) * normal;
                        float min = float.MaxValue;
                        foreach (var v in art) min = Mathf.Min(min, Vector3.Dot(localNormal, v));
                        settled = min + Vector3.Dot(rb.position - origin, normal);
                        lowest = Mathf.Min(lowest, settled);
                        if (step >= 390)
                            if (settled < -.005f || settled > .035f)
                                throw new InvalidOperationException(role+" pose "+poses[i]+" settled gap (m): "+settled+
                                    " nearest vertex "+art.OrderBy(v=>Vector3.Dot(localNormal,v)).First());
                    }
                    Require(lowest > -.035f && (rb.IsSleeping() || rb.velocity.magnitude < .10f && rb.angularVelocity.magnitude < .15f),
                        role+" failed to land: "+poses[i]+" lowest="+lowest+" velocity="+rb.velocity);
                    Debug.LogFormat("GLIDER_LANDING {0} {1} slope={2} rest={3:F4}m impactMin={4:F4}m",role,poses[i],floor.transform.eulerAngles.z,settled,lowest);
                }
                finally { Object.DestroyImmediate(instance); }
            }
        }
        finally
        {
            Physics.autoSimulation = wasAutomatic;
            EditorSceneManager.ClosePreviewScene(scene);
            Object.DestroyImmediate(ground);
        }
    }

    static void VerifyDock(Assembly mod, GameObject template)
    {
        var clone = Object.Instantiate(template);
        try
        {
            var native = AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("Pickup", false)!=null && a.GetType("Alta.Inventory.PickupDocker", false)!=null);
            clone.AddComponent(native.GetType("Alta.Networking.NetworkEntity", true));
            var pickup = clone.AddComponent(native.GetType("Pickup", true));
            var networkBody = clone.AddComponent(native.GetType("Alta.Networking.NetworkRigidbody", true));
            mod.GetType("HangGlider.GliderNative", true).GetMethod("Bind", Methods).Invoke(null, new object[]{clone});
            var colliders = clone.GetComponentsInChildren<Collider>(true);
            var cached = (HashSet<Collider>)pickup.GetType().GetProperty("Colliders").GetValue(pickup,null);
            Require(cached.SetEquals(colliders), "Native pickup cache omitted a ground collider");
            var dockerType = native.GetType("Alta.Inventory.PickupDocker",true);
            var docker = Activator.CreateInstance(dockerType, new object[]{pickup});
            dockerType.GetMethod("DisableColliders",Methods).Invoke(docker,new object[]{false,false,(LayerMask)0});
            Require(colliders.All(c=>!c.enabled), "Stored glider kept a solid collider");
            dockerType.GetMethod("EnablePhysicalColliders",Methods).Invoke(docker,null);
            Require(colliders.All(c=>c.enabled), "Undocking lost ground collision");
            // Keep native networking inactive while exercising the post-dock
            // physics tick against an awake body in the editor's physics scene.
            pickup.GetType().GetField("docker",Methods).SetValue(pickup,docker);
            var behaviour=clone.AddComponent(mod.GetType("HangGlider.Glider",true));
            behaviour.GetType().GetField("pickup").SetValue(behaviour,pickup);
            var tick=behaviour.GetType().GetMethod("FixedUpdate",Methods);
            var backpack = new GameObject("Moving backpack check");
            backpack.SetActive(false);
            var item = ScriptableObject.CreateInstance(native.GetType("Alta.Inventory.Item", true));
            var settings = ScriptableObject.CreateInstance(native.GetType("Alta.Inventory.PickupDockSettings", true));
            var tag = ScriptableObject.CreateInstance(native.GetType("Alta.Inventory.PickupTag", true));
            try
            {
                var dock = backpack.AddComponent(native.GetType("Alta.Inventory.PickupDock", true));
                var snapPoint = new GameObject("Native snap point").transform;
                snapPoint.SetParent(backpack.transform, false);
                dock.GetType().GetField("snapPoint", Methods).SetValue(dock, snapPoint);
                dock.GetType().GetField("settings", Methods).SetValue(dock, settings);
                dock.GetType().GetProperty("DockedPickup", Methods).SetValue(dock, pickup, null);
                pickup.GetType().GetProperty("Item").SetValue(pickup, item, null);
                ((System.Collections.IList)item.GetType().GetProperty("Tags").GetValue(item, null)).Add(tag);
                ((System.Collections.IList)settings.GetType().GetProperty("ScalingTags").GetValue(settings, null)).Add(tag);
                var offset = new Vector3(0, -.025f, 0);
                var positioning = Activator.CreateInstance(item.GetType().GetNestedType("DockPositioning"), offset, Vector3.zero);
                item.GetType().GetField("scaledPositioning", Methods).SetValue(item, positioning);
                var overrides = item.GetType().GetField("customPositions", Methods);
                overrides.SetValue(item, Array.CreateInstance(overrides.FieldType.GetElementType(), 0));
                item.GetType().GetField("storeScale", Methods).SetValue(item, Vector3.one * .035f);
                var currentDock = dockerType.GetField("<CurrentDock>k__BackingField", Methods);
                currentDock.SetValue(docker, dock);
                clone.transform.SetParent(snapPoint, false);
                dock.GetType().GetMethod("MoveToDockInstant", Methods).Invoke(dock, new object[]{pickup, true});
                Vector3 storedPosition = clone.transform.localPosition;
                Quaternion storedRotation = clone.transform.localRotation;
                Require(storedPosition == offset && clone.transform.localScale == Vector3.one * .035f, "Invalid native bubble position");
                var enforcePose = behaviour.GetType().GetMethod("LateUpdate", Methods);
                enforcePose.Invoke(behaviour, null);
                var body = clone.GetComponent<Rigidbody>();
                body.velocity = new Vector3(3, 5, 7);
                body.angularVelocity = Vector3.up;
                behaviour.GetType().GetMethod("Docked", Methods).Invoke(behaviour, new object[]{null, pickup, dock});
                Require(body.isKinematic && !body.detectCollisions && body.interpolation == RigidbodyInterpolation.None &&
                    body.collisionDetectionMode == CollisionDetectionMode.Discrete, "Stored glider can simulate free body physics");

                var storage = mod.GetType("HangGlider.GliderStorage", true);
                var release = storage.GetMethod("KeepDockedRelease", Methods);
                var allowSync = storage.GetMethod("AllowFreeBodySync", Methods);
                int callbacks = 0;
                Action<MonoBehaviour> releaseHand = released => { Require(released == pickup, "Wrong pickup released"); callbacks++; };
                Require(!(bool)release.Invoke(null, new object[]{pickup, releaseHand}) && callbacks == 1,
                    "A late release moved the stored glider or left the hand gripping");
                Require(!(bool)allowSync.Invoke(null, new object[]{networkBody}), "Free position sync can move a docked glider");
                backpack.transform.SetPositionAndRotation(new Vector3(8, 2, -4), Quaternion.Euler(12, 40, 5));
                // A kinematic item can still have a stray pose or a detached parent.
                clone.transform.SetParent(null, false);
                clone.transform.SetPositionAndRotation(Vector3.right * 12, Quaternion.Euler(45, 30, 0));
                clone.transform.localScale = Vector3.one;
                tick.Invoke(behaviour, null);
                enforcePose.Invoke(behaviour, null);
                Require(clone.transform.parent == snapPoint && clone.transform.localPosition == storedPosition &&
                    clone.transform.localRotation == storedRotation && clone.transform.localScale == Vector3.one * .035f,
                    "Detached glider did not recover its native bubble pose");
                clone.transform.localPosition += Vector3.up;
                enforcePose.Invoke(behaviour, null);
                Require(clone.transform.localPosition == offset, "Failed to repair drift inside bubble hierarchy");

                currentDock.SetValue(docker, null);
                clone.transform.SetParent(null);
                body.isKinematic = false;
                behaviour.GetType().GetMethod("Undocked", Methods).Invoke(behaviour, new object[]{null, pickup, dock});
                enforcePose.Invoke(behaviour, null);
                Require(clone.transform.parent == null && body.detectCollisions && body.interpolation == RigidbodyInterpolation.Interpolate,
                    "Undocking failed to release stored pose or restore contacts");
                Require((bool)allowSync.Invoke(null, new object[]{networkBody}) &&
                    (bool)release.Invoke(null, new object[]{pickup, releaseHand}) && callbacks == 1, "Loose glider lost native handling");
                // The native template remains inactive so it never initializes networking.
                var probe = new GameObject("Awake free body");
                try
                {
                    var freeBody = probe.AddComponent<Rigidbody>();
                    pickup.GetType().GetField("rigidbody", Methods).SetValue(pickup, freeBody);
                    freeBody.WakeUp();
                    tick.Invoke(behaviour, null);
                    Require(freeBody.collisionDetectionMode == CollisionDetectionMode.ContinuousSpeculative,
                        "Undocking failed to restore predictive ground collision");
                }
                finally { Object.DestroyImmediate(probe); }
            }
            finally
            {
                clone.transform.SetParent(null);
                Object.DestroyImmediate(backpack);
                Object.DestroyImmediate(settings);
                Object.DestroyImmediate(tag);
                Object.DestroyImmediate(item);
            }
        }
        finally { Object.DestroyImmediate(clone); }
    }
}
