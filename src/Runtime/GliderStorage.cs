using System;
#if QUEST
using Il2CppAlta.Inventory;
using Il2CppAlta.Networking;
using ReleaseHandler = Il2CppSystem.Action<Il2Cpp.Interactable>;
#else
using Alta.Inventory;
using Alta.Networking;
using ReleaseHandler = System.Action<Interactable>;
#endif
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

#if QUEST
        static void SnapGliderIntoDock(PickupDocker __instance, ref bool __3)
        {
            var pickup = __instance.pickup;
            if (pickup != null && pickup.GetComponent<Glider>() != null) __3 = true;
        }
#else
        static void SnapGliderIntoDock(Pickup ___pickup, ref bool __3)
        {
            if (___pickup != null && ___pickup.GetComponent<Glider>() != null) __3 = true;
        }
#endif

        static bool IsStoredGlider(Pickup pickup)
        {
            return pickup != null && pickup.GetComponent<Glider>() != null && pickup.IsDocked;
        }

        static bool KeepDockedRelease(Pickup __instance, ReleaseHandler __2)
        {
            if (!IsStoredGlider(__instance)) return true;

            // Preserve Interactable's release callback. Pickup's override
            // would first apply the hand's world pose and throw velocities.
            if (__instance.IsNetworked) __2.Invoke(__instance);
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
