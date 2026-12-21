// Adapted from HKMultiplayerMOD Game/Scene/HazardSync.cs and ScenePaths.cs
// f982e76b (MIT, Yesid Robayo). See THIRD_PARTY.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hkmp.Networking.Packet.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hkmp.Game.Client.Entity;

// Seek the moving parent, never a substitute collider or a private quest FSM.
// HKMP owns Goam, Lumafly and Garpede already. No second motion source.
internal sealed class HazardSync {
    private const float SendInterval = 1f;
    private const float Tolerance = 0.03f;
    private readonly Dictionary<uint, Animator> _byId = new();
    private float _nextSend;
    private uint _sent, _received, _lease;

    internal void Clear() {
        _byId.Clear();
        _sent = _received = _lease = 0;
        _nextSend = 0;
    }

    // Capture authored hierarchy once, including inactive children. Only
    // crushers and always-running damaging assemblies move these obstacles.
    // A culled rotation on an individual wheel does not move its circle.
    internal void Scan(Scene scene) {
        if (scene.buildIndex < 0) return;
        foreach (var animator in UnityEngine.Object.FindObjectsByType<Animator>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (animator.gameObject.scene != scene || !animator.runtimeAnimatorController) continue;
            if (!animator.GetComponent<StopAnimatorsAtPoint>() &&
                (animator.cullingMode != AnimatorCullingMode.AlwaysAnimate ||
                 !animator.GetComponentInChildren<DamageHero>(true))) continue;
            if (animator.GetComponentInParent<HealthManager>(true) ||
                animator.GetComponentInParent<HeroController>(true)) continue;
            _byId.TryAdd(Hash(animator.transform), animator);
        }
    }

    private static uint Hash(Transform transform) {
        var path = new StringBuilder();
        for (var t = transform; t != null; t = t.parent) {
            path.Insert(0, t.GetSiblingIndex()).Insert(0, '#').Insert(0, t.name).Insert(0, '/');
        }

        path.Insert(0, transform.gameObject.scene.name);
        return DropSeeds.Fnv(path.ToString());
    }

    private static bool Running(Animator animator) {
        if (!animator || !animator.isActiveAndEnabled || animator.speed == 0f) return false;
        if (animator.cullingMode != AnimatorCullingMode.CullCompletely) return true;
        // Mines_37 pauses these off screen. A frozen clock must not keep
        // rewinding a distant Knight's moving crusher.
        foreach (var renderer in animator.GetComponentsInChildren<Renderer>()) {
            if (renderer.isVisible) return true;
        }
        return false;
    }

    internal void Update(RoomStamp room, IEnumerable<ClientPlayerData> players, Action<ObservationId, Observation> send) {
        if (_byId.Count == 0 || room.Lease == 0 || Time.unscaledTime < _nextSend) return;
        _nextSend = Time.unscaledTime + SendInterval;
        foreach (var peer in players) {
            if (!peer.IsInLocalScene) continue;
            Send(room, send);
            break;
        }
    }

    private void Send(RoomStamp room, Action<ObservationId, Observation> send) {
        using var stream = new MemoryStream(PartnerData.HazardHeader + _byId.Count * PartnerData.HazardSize);
        using var writer = new BinaryWriter(stream);
        writer.Write(room.Lease);
        writer.Write(++_sent);
        writer.Write((ushort) 0);
        var count = 0;
        foreach (var (id, animator) in _byId) {
            if (!Running(animator)) continue;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (!state.loop) continue;
            writer.Write(id);
            writer.Write(state.fullPathHash);
            writer.Write(Mathf.Repeat(state.normalizedTime, 1f));
            if (++count == PartnerData.MaxHazards) break;
        }
        if (count == 0) return;
        send(ObservationId.Hazards, new Observation {
            Token = room.Visit, Data = stream.ToArray(), QueuedAt = System.Diagnostics.Stopwatch.GetTimestamp()
        });
    }

    internal void OnPhases(BinaryReader reader, uint lease, int deliveryDelay) {
        if (reader.ReadUInt32() != lease || lease == 0) return;
        var sequence = reader.ReadUInt32();
        if (lease == _lease && sequence <= _received) return;
        _lease = lease;
        _received = sequence;
        var delay = (reader.ReadUInt16() + deliveryDelay) * .0005f;
        if (delay >= SendInterval) return;
        while (reader.BaseStream.Position < reader.BaseStream.Length) {
            var id = reader.ReadUInt32();
            var stateHash = reader.ReadInt32();
            var time = reader.ReadSingle();
            if (!_byId.TryGetValue(id, out var animator) || !Running(animator)) continue;
            var local = animator.GetCurrentAnimatorStateInfo(0);
            if (local.fullPathHash != stateHash || !local.loop) {
                continue;
            }

            var expected = Mathf.Repeat(time + delay / Mathf.Max(local.length, 0.01f), 1f);
            var difference = Mathf.Repeat(local.normalizedTime - expected + 0.5f, 1f) - 0.5f;
            if (Mathf.Abs(difference) <= Tolerance) {
                continue;
            }

            animator.Play(stateHash, 0, expected);
            KeepStopWindow(animator, expected);
        }
    }

    // Restore the last crossed stop event. Do not replay sound, a lever
    // transaction or the stopping action when seeking within a cycle.
    private static void KeepStopWindow(Animator animator, float normalized) {
        var stopper = animator.GetComponent<StopAnimatorsAtPoint>();
        if (stopper == null) return;
        var clips = animator.GetCurrentAnimatorClipInfo(0);
        if (clips.Length == 0 || clips[0].clip == null) {
            return;
        }

        var clip = clips[0].clip;
        var at = Mathf.Repeat(normalized, 1f) * clip.length;
        AnimationEvent before = null, last = null;
        foreach (var animationEvent in clip.events) {
            if (animationEvent.functionName != nameof(StopAnimatorsAtPoint.SetCanStop) &&
                animationEvent.functionName != nameof(StopAnimatorsAtPoint.SetCannotStop)) {
                continue;
            }

            if (last == null || animationEvent.time >= last.time) {
                last = animationEvent;
            }

            if (animationEvent.time <= at && (before == null || animationEvent.time >= before.time)) {
                before = animationEvent;
            }
        }

        var window = before ?? last;
        if (window != null) {
            if (window.functionName == nameof(StopAnimatorsAtPoint.SetCanStop)) stopper.SetCanStop();
            else stopper.SetCannotStop();
        }
    }
}
