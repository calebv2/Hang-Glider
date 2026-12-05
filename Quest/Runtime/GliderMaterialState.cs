using System;
using System.Linq;
using Il2CppAlta.Networking;
using Il2CppAlta.Networking.Scripts.Player;
using UnityEngine;
using Stream = Il2CppAlta.Serialization.Stream;

namespace HangGlider;

public sealed class GliderMaterialState : NetworkEntityBehaviour
{
    public GliderMaterialState(IntPtr pointer) : base(pointer) { }

    internal const int Count = 10;
    private uint[] palette = new uint[Count];
    private bool crafted;
    private bool changed;
    private float retryAt;
    private SerializeMethod sync;

    public override void Initialize()
    {
        sync = (Action<IPlayer, Stream>)SyncMaterial;
        Entity.MessageHandler.SetHandler(EntityMessageType.SyncMaterial, sync);
    }

    private void SyncMaterial(IPlayer player, Stream stream)
    {
        // The PC server owns the saved section palette and sends it to all observing clients.
        if (stream.IsReading && NetworkSceneManager.IsServer)
            return;
        uint schema = 1;
        bool isCrafted = crafted;
        var values = (uint[])palette.Clone();
        stream.SerializeUnsignedInt(ref schema);
        stream.SerializeBool(ref isCrafted);
        for (int i = 0; i < Count; i++)
            stream.SerializeUnsignedInt(ref values[i]);

        if (!stream.IsReading)
            return;
        if (schema != 1 || (isCrafted && values.Any(hash => hash == 0)))
            throw new InvalidOperationException("Invalid hang glider material payload.");
        palette = values;
        crafted = isCrafted;
        changed = true;
    }

    private void LateUpdate()
    {
        if (!changed || !crafted || Time.unscaledTime < retryAt)
            return;
        retryAt = Time.unscaledTime + 1;
        if (GliderMaterialAppearance.Apply(gameObject, palette))
            changed = false;
    }
}
