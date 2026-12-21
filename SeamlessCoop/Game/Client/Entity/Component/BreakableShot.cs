using System.Collections.Generic;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Game.Client.Entity.Component;

// As for the lift lever, only forward a native contact. Never run the replica's AI.
// An authority receives a request, not a despawn or a successful hit.
internal sealed class BreakableShot : EntityComponent {
    private static readonly Dictionary<GameObject, BreakableShot> Replicas = new();
    private readonly PlayMakerFSM _control;
    private readonly NetClient _client;

    internal BreakableShot(NetClient client, ushort id, HostClientPair<GameObject> objects)
        : base(client, id, objects) {
        _client = client;
        _control = objects.Host.LocateMyFSM("Control");
        Replicas[objects.Client] = this;
    }

    internal static void Contact(On.NailSlash.orig_OnTriggerEnter2D orig, NailSlash attack, Collider2D hit) {
        orig(attack, hit);
        if (!hit || !Replicas.TryGetValue(hit.gameObject, out var shot) || !shot.IsControlled ||
            !shot._client.UpdateManager.Admitted || !hit.isActiveAndEnabled ||
            !attack.transform.IsChildOf(HeroController.instance.transform)) return;
        var request = new EntityNetworkData { Type = EntityComponentType.NativeStrike };
        request.Packet.Write(shot.RoomLease);
        shot.SendData(request);
    }

    public override void InitializeHost() { }

    public override void Destroy() => Replicas.Remove(GameObject.Client);

    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (IsControlled || alreadyInSceneUpdate || data.Packet.Length != sizeof(uint) ||
            data.Packet.ReadUInt() != RoomLease || !_control || _control.ActiveStateName != "Barb") return;
        _control.SendEvent("BLOCKED HIT");
    }
}
