using System;
using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class GliderStreamingChecks
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static FieldInfo Field(Type type, string name)
    {
        for (; type != null; type = type.BaseType)
        {
            var field = type.GetField(name, Flags | BindingFlags.DeclaredOnly);
            if (field != null) return field;
        }
        throw new MissingFieldException(name);
    }

    static void Set(object obj, string field, object value) => Field(obj.GetType(), field).SetValue(obj, value);
    static object Get(object obj, string field) => Field(obj.GetType(), field).GetValue(obj);
    static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

    public static void Run(Assembly mod)
    {
        var behaviour = mod.GetType("HangGlider.Glider", true);
        var native = behaviour.GetField("pickup").FieldType.Assembly;
        var policy = mod.GetType("HangGlider.GliderVisibility", true);
        var server = native.GetType("NetworkSceneManager", true).GetProperty("IsServer");
        var core = mod.GetType("HangGlider.Core", true);
        var root = new GameObject("Glider streaming regression");
        root.SetActive(false);
        bool previousServer = (bool)server.GetValue(null, null);
        var current = Field(native.GetType("PlayerController", true), "current");
        var oldOwner = current.GetValue(null);
        var active = Field(behaviour, "activeGlider");
        var oldActive = active.GetValue(null);
        var local = Field(core, "localSmoothLocomotion");
        var oldLoco = local.GetValue(null);
        var fall = Field(core, "falling");
        var oldFall = fall.GetValue(null);
        var hash = Field(policy, "prefabHash");
        var oldHash = hash.GetValue(null);
        GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.SetActive(false);
            child.transform.SetParent(root.transform);
            return child;
        }
        Component Add(GameObject obj, string type) => obj.AddComponent(native.GetType(type, true));
        try
        {
            server.SetValue(null, true, null);
            var obj = Child("Glider");
            var pickup = Add(obj, "Pickup");
            var entity = obj.GetComponent(native.GetType("Alta.Networking.NetworkEntity", true));
            var prefab = Add(obj, "Alta.Networking.NetworkPrefab");
            var glider = obj.AddComponent(behaviour);
            Set(glider, "pickup", pickup);
            Set(pickup, "entity", entity);
            Set(entity, "prefab", prefab);
            Set(entity, "networkEntityBehaviours", new MonoBehaviour[0]);
            Set(prefab, "hash", 60);
            hash.SetValue(null, 60u);
            var docker = Activator.CreateInstance(native.GetType("Alta.Inventory.PickupDocker", true), new object[]{pickup});
            Set(pickup, "docker", docker);
            Set(pickup, "<IsInteractedWith>k__BackingField", true);
            var hands = (IList)pickup.GetType().GetProperty("Interactors").GetValue(pickup, null);
            var chunk = Add(Child("Area"), "Alta.Chunks.Chunk");
            var chunker = Get(entity, "chunker");
            Set(chunker, "<Chunk>k__BackingField", chunk);
            var player = Add(Child("Pilot"), "Player");
            var observer = Add(Child("Observer"), "Player");
            var connection = FormatterServices.GetUninitializedObject(native.GetType("Alta.Networking.Connection", true));
            Set(player, "<ConnectionToRemotePlayer>k__BackingField", connection);
            var owner = Add(Child("Avatar"), "Alta.Character.PlayerCharacter");
            Set(player, "playerController", owner);
            Set(owner, "<IsAlive>k__BackingField", true);
            var loco = Add(Child("Movement"), "SmoothLocomotion");
            Set(loco, "isEnabled", true);
            Set(owner, "smoothLocomotion", loco);
            object Hand(string side)
            {
                var hand = Child(side);
                var controller = Add(hand, "Controller");
                var interactor = Add(hand, "Interactor");
                Set(interactor, "controller", controller);
                Set(interactor, "interactingWith", pickup);
                Set(interactor, "<IsLocal>k__BackingField", true);
                Set(controller, "<PlayerController>k__BackingField", owner);
                Set(owner, side.ToLowerInvariant() + "Controller", controller);
                var handler = FormatterServices.GetUninitializedObject(native.GetType("HandHandler", true));
                Set(handler, "<Controller>k__BackingField", controller);
                Set(loco, "<" + side + "Hand>k__BackingField", handler);
                hands.Add(interactor);
                return interactor;
            }
            Hand("Left");
            var right = Hand("Right");
            var spawned = Get(chunker, "<SpawnedForPlayers>k__BackingField");
            var loaded = Get(player, "<LoadedChunks>k__BackingField");
            spawned.GetType().GetMethod("Add").Invoke(spawned, new object[]{player});
            spawned.GetType().GetMethod("Add").Invoke(spawned, new object[]{observer});
            bool Allowed(object receiver, bool moved, bool sync)
            {
                var args = new object[]{chunker, receiver, moved, sync, true};
                bool original = (bool)policy.GetMethod("StartDespawn", Flags).Invoke(null, args);
                Require(original || !(bool)args[4], "A deferred unload must skip network delivery");
                return original;
            }
            void Reconcile() => policy.GetMethod("Reconcile", Flags).Invoke(null, new object[]{glider});
            bool Pending() => Get(glider, "DeferredUnloads") != null;
            Require(!Allowed(player, true, false) && !Allowed(player, false, true), "Pilot lost the glider during streaming");
            Require(((IList)Get(glider, "DeferredUnloads")).Count == 1, "Duplicate pending unload");
            Reconcile();
            Require(Pending(), "Lost the deferred pilot outside the loaded area");
            Require(Allowed(observer, true, false) && Allowed(player, false, false), "Observer or explicit native despawn intercepted");
            loaded.GetType().GetMethod("Add").Invoke(loaded, new object[]{chunk});
            Reconcile();
            Require(!Pending() && (bool)spawned.GetType().GetMethod("Contains").Invoke(spawned, new object[]{player}), "Glider disappeared upon re-entering visibility");

            Set(right, "interactingWith", null);
            Require(Allowed(player, true, false), "One hand retained glider");
            Set(right, "interactingWith", pickup);
            var otherOwner = Add(Child("Other avatar"), "Alta.Character.PlayerCharacter");
            var rightController = Get(right, "controller");
            Set(rightController, "<PlayerController>k__BackingField", otherOwner);
            Require(Allowed(player, true, false), "Two different players counted as one pilot");
            Set(rightController, "<PlayerController>k__BackingField", owner);
            Set(owner, "<IsDowned>k__BackingField", true);
            Require(Allowed(player, true, false), "Downed pilot retained glider");
            Set(owner, "<IsDowned>k__BackingField", false);
            var dock = Add(Child("Shelf"), "Alta.Inventory.PickupDock");
            Set(docker, "<CurrentDock>k__BackingField", dock);
            Require(Allowed(player, true, false), "Docked glider retained");
            Set(docker, "<CurrentDock>k__BackingField", null);
            Set(prefab, "hash", 61);
            Require(Allowed(player, true, false), "Different prefab retained");
            Set(prefab, "hash", 60);
            Set(entity, "<IsBeingDestroyed>k__BackingField", true);
            Require(Allowed(player, true, false), "Real destruction intercepted");
            Set(entity, "<IsBeingDestroyed>k__BackingField", false);
            loaded.GetType().GetMethod("Remove").Invoke(loaded, new object[]{chunk});
            Require(!Allowed(player, true, false), "Second boundary crossing lost retention");
            // Without a prefab the native EndDespawn performs no socket write.
            Set(entity, "prefab", null);
            Set(right, "interactingWith", null);
            Reconcile();
            Require(!Pending() && !(bool)spawned.GetType().GetMethod("Contains").Invoke(spawned, new object[]{player}), "Release outside visibility left an orphan");
            Set(entity, "prefab", prefab);
            Set(right, "interactingWith", pickup);
            spawned.GetType().GetMethod("Add").Invoke(spawned, new object[]{player});
            Require(!Allowed(player, false, true), "Expected a pending unload before disconnect");
            Set(connection, "isDisposed", true);
            Reconcile();
            Require(!Pending() && !(bool)spawned.GetType().GetMethod("Contains").Invoke(spawned, new object[]{player}), "Disconnect left visibility behind");

            server.SetValue(null, false, null);
            current.SetValue(null, owner);
            local.SetValue(null, loco);
            fall.SetValue(null, Field(loco.GetType(), "timeFalling"));
            Set(loco, "timeFalling", 1f);
            active.SetValue(null, null);
            Set(right, "interactingWith", null);
            var tick = behaviour.GetMethod("Update", Flags);
            tick.Invoke(glider, null);
            Require(active.GetValue(null) == null, "One hand resumed flight");
            Set(right, "interactingWith", pickup);
            tick.Invoke(glider, null);
            Require(ReferenceEquals(active.GetValue(null), glider) && (bool)Get(glider, "_isGliding"), "Restored native grips did not resume flight");
            Set(right, "interactingWith", null);
            tick.Invoke(glider, null);
            Require(active.GetValue(null) == null && !(bool)Get(glider, "_isGliding"), "Release left lift enabled");
            Debug.Log("GLIDER_STREAMING_PASS pilot, observer, explicit destruction, storage, release, re-entry and client grip recovery");
        }
        finally
        {
            current.SetValue(null, oldOwner);
            local.SetValue(null, oldLoco);
            active.SetValue(null, oldActive);
            fall.SetValue(null, oldFall);
            hash.SetValue(null, oldHash);
            server.SetValue(null, previousServer, null);
            Object.DestroyImmediate(root);
        }
    }
}
