using System;
using System.Collections.Generic;
using Alta.Networking;
using HarmonyLib;

namespace HangGlider
{
    internal static class GliderVisibility
    {
        static uint prefabHash;
        static HarmonyLib.Harmony installer;
        static Action<string> report;

        internal static void Install(HarmonyLib.Harmony harmony, uint hash, Action<string> logger)
        {
            prefabHash = hash;
            report = logger;
            if (installer == harmony) return;
            var map = typeof(Chunker).GetInterfaceMap(typeof(IChunker));
            var slot = Array.FindIndex(map.InterfaceMethods, m => m.Name == nameof(IChunker.StartDespawn));
            if (slot < 0) throw new MissingMethodException("IChunker.StartDespawn");
            harmony.Patch(map.TargetMethods[slot], prefix: new HarmonyMethod(typeof(GliderVisibility), nameof(StartDespawn)));
            installer = harmony;
        }

        // StartDespawn removes the player from the visibility set and queues
        // a destroy message. Defer that pair together during chunk streaming.
        static bool StartDespawn(Chunker __instance, Player __0, bool __1, bool __2, ref bool __result)
        {
            if ((!__1 && !__2) || !NetworkSceneManager.IsServer || __instance.IsServerOnly) return true;
            var entity = __instance.NetworkEntity;
            if (entity == null || entity.IsBeingDestroyed || entity.Prefab == null || entity.Prefab.Hash != prefabHash
                || __instance.Chunk == null || __0 == null || !__instance.SpawnedForPlayers.Contains(__0)) return true;
            var glider = entity.GetComponent<Glider>();
            if (glider == null || !HeldBy(glider.pickup, __0)) return true;

            if (glider.DeferredUnloads == null) glider.DeferredUnloads = new List<Player>(1);
            if (!glider.DeferredUnloads.Contains(__0))
            {
                glider.DeferredUnloads.Add(__0);
                report?.Invoke("HANG_GLIDER_PILOT_RETAINED entity=" + entity.Identifier + " chunk=" + __instance.Chunk.name);
            }
            __result = false;
            return false;
        }

        static bool HeldBy(Pickup item, Player player)
        {
            if (item == null || !item.IsInteractedWith || item.IsDocked || player.IsBeingDestroyed
                || player.ConnectionToRemotePlayer == null || player.ConnectionToRemotePlayer.IsDisposed) return false;
            var owner = player.PlayerController;
            if (owner == null || !owner.IsAlive || owner.IsDowned) return false;
            bool left = false, right = false;
            foreach (var hand in item.Interactors)
            {
                if (hand == null || hand.InteractingWith != item || hand.Controller == null || hand.Controller.PlayerController != owner) continue;
                if (hand.Controller == owner.LeftController) left = true;
                if (hand.Controller == owner.RightController) right = true;
            }
            return left && right;
        }

        internal static void Reconcile(Glider glider)
        {
            var pending = glider.DeferredUnloads;
            var item = glider.pickup;
            if (item == null || item.Entity == null || item.Entity.IsBeingDestroyed)
            {
                glider.DeferredUnloads = null;
                return;
            }
            var chunker = ((IChunkedEntity)item.Entity).Chunker;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var player = pending[i];
                if (player == null)
                {
                    chunker.SpawnedForPlayers.Remove(player);
                }
                else if (player.ConnectionToRemotePlayer == null || player.ConnectionToRemotePlayer.IsDisposed)
                {
                    // Run native disconnect callbacks without sending to a closed socket.
                    ((IChunker)chunker).StartDespawn(player, false, false);
                }
                else if (chunker.SpawnedForPlayers.Contains(player))
                {
                    bool visible = chunker.Chunk != null && !chunker.IsServerOnly &&
                        (chunker.Parent != null ? chunker.Parent.SpawnedForPlayers.Contains(player) : player.LoadedChunks.Contains(chunker.Chunk));
                    if (!visible)
                    {
                        if (!chunker.IsServerOnly && chunker.Chunk != null && HeldBy(item, player)) continue;
                        pending.RemoveAt(i);
                        chunker.DespawnFor(player, isUnload: true);
                        continue;
                    }
                    // The native parent can be visible before the area finishes loading.
                    // Keep the deferred check until release or normal chunk visibility.
                    if (!player.LoadedChunks.Contains(chunker.Chunk) && HeldBy(item, player)) continue;
                }
                pending.RemoveAt(i);
            }
            if (pending.Count == 0) glider.DeferredUnloads = null;
        }
    }
}
