using System;
using Il2CppAlta.Inventory;
using Il2CppAlta.Networking;

namespace HangGlider;

public partial class Glider
{
    public Glider(IntPtr pointer) : base(pointer) { }

    private Il2CppSystem.Action<Interactable, Interactor> started, ended;
    private Il2CppSystem.Action<Interactor, Pickup, PickupDock> docked, undocked;
    private EntityDespawnedHandler removed;

    private void SubscribeQuestEvents()
    {
        started ??= (Action<Interactable, Interactor>)InteractionStarted;
        ended ??= (Action<Interactable, Interactor>)InteractionEnded;
        docked ??= (Action<Interactor, Pickup, PickupDock>)Docked;
        undocked ??= (Action<Interactor, Pickup, PickupDock>)Undocked;
        removed ??= (Action<NetworkEntity, bool>)RemovedByScene;
        pickup.add_InteractionStarted(started);
        pickup.add_InteractionEnded(ended);
        pickup.add_Docked(docked);
        pickup.add_Undocked(undocked);
        trackedEntity = GetComponent<NetworkEntity>();
        if (trackedEntity != null) trackedEntity.add_DestroyedByScene(removed);
    }

    private void UnsubscribeQuestEvents()
    {
        pickup.remove_InteractionStarted(started);
        pickup.remove_InteractionEnded(ended);
        pickup.remove_Docked(docked);
        pickup.remove_Undocked(undocked);
        if (trackedEntity != null) trackedEntity.remove_DestroyedByScene(removed);
    }
}
