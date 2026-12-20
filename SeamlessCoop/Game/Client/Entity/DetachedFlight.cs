using System;
using System.Linq;
using Hkmp.Game.Client.Entity.Component;
using Hkmp.Networking.Packet.Data;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Modding;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

/// <summary>Bootstraps Greenpath's authored needle without replaying the owner's Throw actions.</summary>
internal sealed class DetachedFlight {
    private const string Needle = "Needle";
    private readonly PlayMakerFSM _host;
    private readonly PlayMakerFSM _replica;
    private readonly Action<EntityNetworkData> _send;
    private readonly Func<uint> _lease;
    private uint _sequence;
    private ulong _received;

    private enum Flight : byte { Inactive, Out, Decel, Return }

    private Flight? _sent;
    private float _nextSample;
    private GameObject _tweenObject;
    private Vector3 _tweenOrigin;
    private float _tweenTime;
    private float _tweenElapsed;
    private bool _bootstrapped;
    private bool _waitingForReturn;
    private readonly Vector3 _needleScale;

    internal DetachedFlight(PlayMakerFSM host, PlayMakerFSM replica, Func<uint> lease, Action<EntityNetworkData> send) {
        _host = host;
        _replica = replica;
        _send = send;
        _lease = lease;

        // The authored projectile is activeSelf before its parent's first wake.
        // Only a live launch or an active room baseline should show it on a replica.
        _needleScale = Part(replica, Needle).transform.localScale;
        Part(replica, Needle).SetActive(false);
    }

    private static GameObject Part(PlayMakerFSM controller, string name) =>
        controller.FsmVariables.FindFsmGameObject(name)?.Value;

    internal void PublishChanges() {
        var needle = Part(_host, Needle);
        if (needle.activeInHierarchy) AlignParts(_host, needle);
        var fsm = needle.LocateMyFSM("Control");
        var flight = needle.activeInHierarchy ? fsm.ActiveStateName switch {
            "Out" => Flight.Out,
            "Decel" => Flight.Decel,
            "Return" => Flight.Return,
            _ => Flight.Inactive
        } : Flight.Inactive;
        if (_sent == flight && (flight == Flight.Inactive || Time.unscaledTime < _nextSample)) return;

        iTween tween = null;
        if (flight == Flight.Return) {
            tween = needle.GetComponent<iTween>();
            if (!tween || ReflectionHelper.GetField<iTween, Vector3[]>(tween, "vector3s") == null) return;
        }

        _sent = flight;
        _nextSample = Time.unscaledTime + .08f;
        var data = new EntityNetworkData { Type = EntityComponentType.DetachedFlight };
        data.Packet.Write(((ulong)_lease() << 32) | checked(++_sequence));
        data.Packet.Write((byte)flight);
        if (flight != Flight.Inactive) {
            var position = needle.transform.position;
            var target = fsm.FsmVariables.FindFsmVector3("Return Vector").Value;
            var body = needle.GetComponent<Rigidbody2D>();
            data.Packet.Write(position.x);
            data.Packet.Write(position.y);
            data.Packet.Write(position.z);
            data.Packet.Write(body.velocity.x);
            data.Packet.Write(body.velocity.y);
            data.Packet.Write(needle.transform.eulerAngles.z);
            data.Packet.Write(target.x);
            data.Packet.Write(target.y);
            data.Packet.Write(target.z);
            if (flight == Flight.Out) {
                var wait = fsm.Fsm.ActiveState.Actions.OfType<Wait>().Single();
                data.Packet.Write(ReflectionHelper.GetField<Wait, float>(wait, "timer"));
            } else if (tween) {
                var origin = ReflectionHelper.GetField<iTween, Vector3[]>(tween, "vector3s")[0];
                data.Packet.Write(origin.x);
                data.Packet.Write(origin.y);
                data.Packet.Write(origin.z);
                data.Packet.Write(ReflectionHelper.GetField<iTween, float>(tween, "time"));
                data.Packet.Write(ReflectionHelper.GetField<iTween, float>(tween, "runningTime"));
            }
        }
        _send(data);
    }

    internal void Apply(EntityNetworkData data, bool baseline) {
        // Warm replica motion comes from the existing native launch actions.
        // A transfer baseline must leave an already-running local part alone.
        var needle = Part(_replica, Needle);
        if (!data.AcceptDetachedFlight(_lease(), baseline, ref _received)) return;
        data.Packet.ReadULong();
        var flight = (Flight)data.Packet.ReadByte();
        if (flight == Flight.Inactive) {
            if (_bootstrapped) {
                _waitingForReturn = true;
                RetireAfterReturn(needle);
            }
            return;
        }
        if (needle.activeInHierarchy) return;
        // A dropped launch action has the same recovery path as a late join.
        // Do not replay a finished throw from a delayed in-flight sample.
        if (!baseline && (flight != Flight.Out || _waitingForReturn)) return;
        var position = ReadPosition(data);
        var velocity = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var direction = data.Packet.ReadFloat();
        var destination = ReadPosition(data);
        var fsm = needle.LocateMyFSM("Control");
        var state = fsm.FsmStates.First(s => s.Name == flight.ToString());
        var thread = needle.transform.Find("Thread").gameObject;

        var waits = new NativeWaitSnapshot();
        if (flight == Flight.Out) {
            var wait = state.Actions.OfType<Wait>().Single();
            var elapsed = data.Packet.ReadFloat();
            waits.Accept(new EntityHostFsmData {
                WaitRevision = 1,
                Waits = new[] { new NativeWaitSample((ushort)Array.IndexOf(state.Actions, wait), wait.time.Value, elapsed, false) }
            });
        } else if (flight == Flight.Return) {
            _tweenOrigin = ReadPosition(data);
            _tweenTime = data.Packet.ReadFloat();
            _tweenElapsed = data.Packet.ReadFloat();
            _tweenObject = needle;
            On.iTween.GenerateMoveToTargets += ResumeTween;
        }

        EntityInitializer.CheckPreProcessFsm(fsm);
        fsm.FsmVariables.FindFsmGameObject("Parent").Value = _replica.gameObject;
        fsm.FsmVariables.FindFsmGameObject("Thread").Value = thread;
        fsm.FsmVariables.FindFsmVector3("Return Vector").Value = destination;
        needle.transform.SetParent(null);
        needle.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, direction));
        // PlayMaker starts on enable. Enter the selected state with the same native
        // Wait restoration hook used by entity promotion.
        fsm.enabled = false;
        needle.SetActive(true);
        var body = needle.GetComponent<Rigidbody2D>();
        body.velocity = velocity;
        waits.Restore(fsm, state, state.Actions);
        var restart = fsm.Fsm.RestartOnEnable;
        try {
            fsm.Fsm.RestartOnEnable = false;
            fsm.enabled = true;
        } finally {
            fsm.Fsm.RestartOnEnable = restart;
        }
        thread.SetActive(flight != Flight.Return);

        var tink = Part(_replica, "Needle Tink");
        var follow = tink.LocateMyFSM("Setup and Follow");
        tink.transform.SetParent(null);
        AlignParts(_replica, needle);
        tink.transform.position = position;
        follow.FsmVariables.FindFsmGameObject("Hornet").Value = _replica.gameObject;
        follow.FsmVariables.FindFsmGameObject(Needle).Value = needle;
        follow.FsmVariables.FindFsmGameObject("Self").Value = tink;
        tink.SetActive(true);
        follow.SetState("Follow");
        _bootstrapped = true;
    }

    internal bool DeferRetirement(FsmStateAction action) {
        if (!_bootstrapped || action is not ActivateGameObject activation || activation.activate.Value ||
            activation.Fsm.GetOwnerDefaultTarget(activation.gameObject) != Part(_replica, Needle))
            return false;

        _waitingForReturn = true;
        RetireAfterReturn(Part(_replica, Needle));
        return true;
    }

    // The native flight rotates the detached parts itself. Detaching from
    // a reflected actor must not also mirror the renderer or collider offset.
    private void AlignParts(PlayMakerFSM controller, GameObject needle) {
        if (needle.transform.parent == null) {
            needle.transform.localScale = _needleScale;
            // A late scene load skipped the intro that shows the projectile.
            // Out, Decel and Return all use the visible native damage polygon.
            // As in EnemySync's detached part restore (MIT), restore the
            // renderer with its part, without changing any collision window.
            var sprite = needle.GetComponent<Renderer>();
            if (!sprite.enabled && needle.LocateMyFSM("Control").ActiveStateName is "Out" or "Decel" or "Return")
                sprite.enabled = true;
        }
        var tink = Part(controller, "Needle Tink");
        if (tink && tink.transform.parent == null) tink.transform.localScale = _needleScale;
    }

    internal void TickReplica() {
        var needle = Part(_replica, Needle);
        if (!needle) return;
        if (needle.activeInHierarchy) AlignParts(_replica, needle);
        if (_waitingForReturn) RetireAfterReturn(needle);
    }

    private void RetireAfterReturn(GameObject needle) {
        if (needle.activeInHierarchy && needle.LocateMyFSM("Control").ActiveStateName != "Notify") return;
        needle.SetActive(false);
        _bootstrapped = _waitingForReturn = false;
    }

    private static Vector3 ReadPosition(EntityNetworkData data) =>
        new(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());

    private void ResumeTween(On.iTween.orig_GenerateMoveToTargets orig, iTween tween) {
        orig(tween);
        if (tween.gameObject != _tweenObject) return;
        var targets = ReflectionHelper.GetField<iTween, Vector3[]>(tween, "vector3s");
        targets[0] = _tweenOrigin;
        ReflectionHelper.SetField(tween, "time", _tweenTime);
        ReflectionHelper.SetField(tween, "runningTime", _tweenElapsed);
        ReflectionHelper.SetField(tween, "percentage", _tweenElapsed / _tweenTime);
        Destroy();
    }

    internal void Destroy() {
        if (!ReferenceEquals(_tweenObject, null)) On.iTween.GenerateMoveToTargets -= ResumeTween;
        _tweenObject = null;
    }
}
