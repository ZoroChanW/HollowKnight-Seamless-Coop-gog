using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker.Actions;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Game.Client.Entity.Component;

// HKMultiplayerMOD FsmStateSync: White Palace Lift is a moving platform, not a
// battle (MIT, f982e76b). Use HKMP's existing lease and native input channel.
internal sealed class LiftControlComponent : EntityComponent {
    private readonly PlayMakerFSM _lever;
    private readonly PlayMakerFSM _lift;
    private readonly HeroPlatformStick _platform;
    private readonly Transform _replicaReturn;
    private readonly HeroPlatformStick _cityStick;
    private static readonly List<LiftControlComponent> Cars = new();
    private readonly HostClientPair<BoxCollider2D> _floor;
    private float _previousY;
    private float _speed;
    private float _movedAt = float.NegativeInfinity;

    internal LiftControlComponent(NetClient client, ushort id, HostClientPair<GameObject> objects)
        : base(client, id, objects) {
        if (objects.Host.name.StartsWith("White Palace Lift", System.StringComparison.Ordinal)) {
            _lift = objects.Host.LocateMyFSM("Control");
            _platform = objects.Client.GetComponent<HeroPlatformStick>();
            // The native trigger reads its parent, then detaches at the
            // bottom. A snapshot may activate the parent at the top instead.
            AnchorReturn(objects.Host);
            _replicaReturn = AnchorReturn(objects.Client);
            On.HeroPlatformStick.OnCollisionEnter2D += OnBoard;
            On.HutongGames.PlayMaker.Actions.SendTrigger2DEventByName.DoTriggerEnter2D += OnReturn;
            return;
        }
        // A call lever is independent of the button inside the car.
        _cityStick = objects.Client.GetComponent<HeroPlatformStick>();
        _floor = new HostClientPair<BoxCollider2D> {
            Host = objects.Host.GetComponent<BoxCollider2D>(),
            Client = objects.Client.GetComponent<BoxCollider2D>()
        };
        _previousY = objects.Host.transform.position.y;
        Cars.Add(this);
        var lever = objects.Host.transform.Find("Control Lever");
        var replica = objects.Client.transform.Find("Control Lever");
        if (!lever || !replica) return;
        _lift = objects.Host.LocateMyFSM("Lift Control");
        _lever = lever.gameObject.LocateMyFSM("Control Lever");
        var control = replica.gameObject.LocateMyFSM("Control Lever");
        if (!_lever || !control || !control.FsmStates.Any(s => s.Name == "Hit Effect")) return;
        control.InsertMethod("Hit Effect", 0, () => SendStroke());
    }

    private static Transform AnchorReturn(GameObject lift) {
        var range = lift.transform.Find("Return Range");
        var bottom = range.position;
        range.gameObject.LocateMyFSM("FSM").InsertMethod("On Stay?", 0, () => range.position = bottom);
        return range;
    }

    private void SendStroke(bool? call = null) {
        if (!IsControlled) return;
        var request = new EntityNetworkData { Type = EntityComponentType.NativeStrike };
        request.Packet.Write(RoomLease);
        if (call.HasValue) request.Packet.Write(call.Value);
        SendData(request);
    }

    private void OnBoard(On.HeroPlatformStick.orig_OnCollisionEnter2D orig, HeroPlatformStick stick, Collision2D hit) {
        orig(stick, hit);
        // Native Check reads the Player tag and tests Normal Y against -1 ± 0.1.
        if (stick == _platform && hit.gameObject.CompareTag("Player") && hit.contactCount > 0 &&
            hit.GetContact(0).normal.y <= -.9f) SendStroke(false);
    }

    private void OnReturn(On.HutongGames.PlayMaker.Actions.SendTrigger2DEventByName.orig_DoTriggerEnter2D orig,
        SendTrigger2DEventByName action, Collider2D body) {
        orig(action, body);
        if (IsControlled && action.sendEvent.Value == "RETURN" && body.CompareTag("Player") &&
            action.Fsm.GetOwnerDefaultTarget(action.eventTarget.gameObject) == GameObject.Client)
            SendStroke(true);
    }

    internal void Follow(string state) {
        if (_cityStick) {
            if (state is "Move Up Start" or "Move Down Start" or "Move Up" or "Move Down") _cityStick.Activate();
            else if (state is null or "Idle" or "Pause") _cityStick.Deactivate();
        }
        if (!_platform) return;
        if (state == null && _replicaReturn) _replicaReturn.gameObject.SetActive(false);
        if (state is "Rise" or "Return") _platform.Activate();
        else _platform.Deactivate();
    }

    // HKMultiplayerMOD FsmStateSync.TrackLiftMotion and RideHeight
    // (904ccf0, MIT). The sender reports actual attachment. Only the
    // rendered rider follows this client's floor, never its network pose.
    internal static void TrackLiftMotion() {
        var dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;
        foreach (var car in Cars) {
            var floor = car.IsControlled ? car._floor.Client : car._floor.Host;
            if (!floor || !floor.gameObject.activeInHierarchy) continue;
            var y = floor.transform.position.y;
            var dy = Mathf.Abs(y - car._previousY);
            if (dy > 0.0005f) {
                car._speed = dy / dt;
                car._movedAt = Time.unscaledTime;
            }
            car._previousY = y;
        }
    }

    internal static bool RideHeight(Vector3 position, out float y) {
        y = position.y;
        var hero = HeroController.UnsafeInstance;
        if (!hero || !hero.TryGetComponent<BoxCollider2D>(out var box)) return false;
        foreach (var car in Cars) {
            if (Time.unscaledTime - car._movedAt > 1f) continue;
            var floor = car.IsControlled ? car._floor.Client : car._floor.Host;
            if (!floor || !floor.isActiveAndEnabled) continue;
            var bounds = floor.bounds;
            if (position.x < bounds.min.x - 0.3f || position.x > bounds.max.x + 0.3f) continue;
            var standY = bounds.max.y + (hero.transform.position.y - box.bounds.min.y);
            if (Mathf.Abs(position.y - standY) > car._speed * 0.6f + 1.5f) continue;
            y = standY;
            return true;
        }
        return false;
    }

    public override void InitializeHost() { }

    public override void Destroy() {
        On.HeroPlatformStick.OnCollisionEnter2D -= OnBoard;
        On.HutongGames.PlayMaker.Actions.SendTrigger2DEventByName.DoTriggerEnter2D -= OnReturn;
        Cars.Remove(this);
        Follow(null);
    }

    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (IsControlled || alreadyInSceneUpdate || !_lift || data.Packet.Length != sizeof(uint) + (_platform ? 1 : 0) ||
            data.Packet.ReadUInt() != RoomLease) return;
        if (_platform) {
            if (data.Packet.ReadBool()) {
                if (_lift.ActiveStateName == "Hit Top") _lift.SendEvent("RETURN");
            } else if (_lift.ActiveStateName == "Bot") _lift.SetState("Antic Pause");
        } else if (_lift.ActiveStateName == "Idle" && _lever) _lever.SendEvent("NAIL HIT");
    }
}
