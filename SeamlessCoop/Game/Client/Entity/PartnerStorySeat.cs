// Remote mesh handling adapted from HKMultiplayerMOD PartnerSpiderBench (MIT).
// Copyright (c) 2026 Yesid Robayo. See docs/licenses/HKMultiplayerMOD.txt.
using System.Collections.Generic;
using Hkmp.Networking.Packet.Data;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

// The Blue Lake epilogue hides the hero and animates a separate Knight.
// Only arrange these visual actors. The lake is not a save bench.
internal sealed class PartnerStorySeat {
    private readonly MeshRenderer _actor;
    private readonly List<(ushort Id, MeshRenderer Body)> _seated = new();
    private readonly List<MeshRenderer> _copies = new();
    private readonly List<MeshRenderer> _hidden = new();
    private Vector3? _origin;
    internal bool Sitting => _actor && _actor.enabled && _actor.gameObject.activeInHierarchy;

    internal PartnerStorySeat(MeshRenderer actor) => _actor = actor;

    private void Restore() {
        foreach (var body in _hidden)
            if (body) body.forceRenderingOff = false;
        _hidden.Clear();
        if (_actor && _origin is { } original) _actor.transform.position = original;
        _origin = null;
    }

    internal void Clear() {
        Restore();
        foreach (var actor in _copies)
            if (actor) Object.Destroy(actor.gameObject);
        _copies.Clear();
    }

    internal void Update(ushort local, IEnumerable<ClientPlayerData> players) {
        Restore();
        if (!_actor) return;
        _seated.Clear();
        var region = _actor.transform.parent;
        var partners = ObservationClient.Instance?.Partners;
        foreach (var peer in players) {
            if (!peer.IsInLocalScene || peer.IsDead || !peer.PlayerObject ||
                partners?.Get(peer) is not { Status: PartnerData.StorySeat } pose || pose.Visit != peer.RoomVisit ||
                Vector2.Distance(region.position, peer.PlayerObject.transform.position) > 2f) continue;
            _seated.Add((peer.Id, peer.PlayerObject.GetComponent<MeshRenderer>()));
        }

        var count = _seated.Count;
        for (var i = count; i < _copies.Count; i++) _copies[i].enabled = false;
        if (count == 0) return;
        if (Sitting) {
            _origin = _actor.transform.position;
            _seated.Add((local, null));
        }
        _seated.Sort((a, b) => a.Id.CompareTo(b.Id));

        // Quirrel is seated immediately to the left. Use the open stretch
        // on his right, in the same order as a shared bench.
        var index = 0;
        for (var i = 0; i < _seated.Count; i++) {
            var (id, body) = _seated[i];
            var position = region.position;
            position.x = _seated.Count == 1 ? body.transform.position.x : position.x + i * BenchSeating.BenchGap;
            if (id == local) {
                _actor.transform.position = new Vector3(position.x, _origin.Value.y, _origin.Value.z);
                continue;
            }
            if (!body.forceRenderingOff) {
                body.forceRenderingOff = true;
                _hidden.Add(body);
            }
            // Knight Sit is only a mesh/filter, tk2d sprite and animator.
            // Its parent contains the entire trigger and must not be cloned.
            if (index == _copies.Count) {
                var actor = Object.Instantiate(_actor);
                actor.enabled = false;
                _copies.Add(actor);
            }
            var copy = _copies[index++];
            if (!copy.enabled) {
                copy.enabled = true;
                copy.GetComponent<tk2dSpriteAnimator>().Play("Knight Sit");
            }
            copy.transform.position = new Vector3(position.x, body.transform.position.y, _actor.transform.position.z);
        }
    }
}
