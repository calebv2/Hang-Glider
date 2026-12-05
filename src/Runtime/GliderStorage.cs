using System;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;

namespace HangGlider
{
    internal static class GliderStorage
    {
        internal static Action<string> Report;

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(PickupDocker), nameof(PickupDocker.DockInto)),
                prefix: new HarmonyMethod(typeof(GliderStorage), nameof(SnapGliderIntoDock)));
            harmony.Patch(AccessTools.Method(typeof(Pickup), nameof(Pickup.NetworkStopInteraction)),
                prefix: new HarmonyMethod(typeof(GliderStorage), nameof(KeepDockedRelease)));
            var syncGuard = new HarmonyMethod(typeof(GliderStorage), nameof(AllowFreeBodySync));
            harmony.Patch(AccessTools.Method(typeof(NetworkRigidbody), "ApplySerializedValues"), prefix: syncGuard);
            harmony.Patch(AccessTools.Method(typeof(NetworkRigidbody), nameof(NetworkRigidbody.ClientUpdate)), prefix: syncGuard);
        }

        static void SnapGliderIntoDock(Pickup ___pickup, ref bool __3)
        {
            if (___pickup != null && ___pickup.GetComponent<Glider>() != null) __3 = true;
        }

        static bool IsStoredGlider(Pickup pickup)
        {
            return pickup != null && pickup.GetComponent<Glider>() != null && pickup.IsDocked;
        }

        static bool KeepDockedRelease(Pickup __instance, Action<Interactable> __2)
        {
            if (!IsStoredGlider(__instance)) return true;

            // Preserve Interactable's release callback. Pickup's override
            // would first apply the hand's world pose and throw velocities.
            if (__instance.IsNetworked) __2(__instance);
            return false;
        }

        static bool AllowFreeBodySync(NetworkRigidbody __instance)
        {
            var entity = __instance.Entity;
            // While docked, the native snap point owns the pose.
            return entity == null || !IsStoredGlider(entity.CommonPickup);
        }
    }
}
