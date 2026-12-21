// Adapted from HKMultiplayerMOD Game/Players/PartnerSpiderBench.cs at f982e76b.
// Copyright (c) 2026 Yesid Robayo, MIT. See docs/licenses/HKMultiplayerMOD.txt.
using System.Collections.Generic;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

// Presentation only. The local Bench Control Spider and Fade always own
// capture, escape, checkpoints, input and the controlling Knight's camera.
internal sealed class PartnerSpiderBench {
    private const string BenchFsm = "Bench Control Spider";
    private const string DenFsm = "Fade";

    private static readonly string[] FreeStates = { "Pause Frame", "Init", "Idle", "In Range", "Can Rest?", "Cancel Frame" };

    private const float ReachX = 1.5f;
    private const float ReachY = 2.5f;

    private readonly GameObject _bench;
    private readonly PlayMakerFSM _fsm;
    private readonly SpriteRenderer _benchSprite;
    private readonly SpriteRenderer _webbed;
    private readonly MeshRenderer _knight;
    private readonly tk2dSpriteAnimator _knightAnimator;
    private readonly PlayMakerFSM _denFsm;
    private readonly Transform _denKnight;
    private readonly MeshRenderer _denKnightMesh;
    private readonly PlayMakerFSM _denWebbing;

    private readonly List<MeshRenderer> _hidden = new();
    private bool _showingDen;
    private bool _capturedInDen;
    private bool _showing;
    private bool _captured;

    internal PartnerSpiderBench(GameObject bench) {
        _bench = bench;
        foreach (var fsm in _bench.GetComponents<PlayMakerFSM>()) {
            if (fsm.FsmName == BenchFsm) {
                _fsm = fsm;
            } else if (fsm.FsmName == DenFsm) {
                _denFsm = fsm;
            }
        }

        _benchSprite = _bench.GetComponent<SpriteRenderer>();
        _webbed = _bench.transform.Find("Webbed")?.GetComponent<SpriteRenderer>();
        var knight = _bench.transform.Find("Knight Anim");
        _knight = knight != null ? knight.GetComponent<MeshRenderer>() : null;
        _knightAnimator = knight != null ? knight.GetComponent<tk2dSpriteAnimator>() : null;
        _denKnight = _bench.transform.Find("Webbed Knight");
        _denKnightMesh = _denKnight != null ? _denKnight.GetComponent<MeshRenderer>() : null;
        var webbing = _denKnight != null ? _denKnight.Find("Webbing") : null;
        _denWebbing = webbing != null ? PlayMakerFSM.FindFsmOnGameObject(webbing.gameObject, "FSM") : null;
    }

    private void Begin() {
        foreach (var mesh in _hidden)
            if (mesh) mesh.forceRenderingOff = false;
        _hidden.Clear();
        _captured = _capturedInDen = false;
    }

    internal void Clear() {
        Begin();
        if (_bench) End();
    }

    internal void Update(IEnumerable<ClientPlayerData> players) {
        Begin();
        if (!_bench) return;
        foreach (var peer in players) {
            var body = peer.PlayerObject;
            // HKMP sends the real Knight's Sit clip at both anchors.
            // A nearby standing or walking avatar is not a capture.
            if (!peer.IsInLocalScene || peer.IsDead || !body ||
                body.GetComponent<tk2dSpriteAnimator>().CurrentClip?.name != "Sit") continue;
            var position = body.transform.position;
            if (Near(position, _bench.transform.position) && _knight) _captured = true;
            else if (_denKnightMesh && Near(position, _denKnight.position)) _capturedInDen = true;
            else continue;

            var mesh = body.GetComponent<MeshRenderer>();
            if (mesh && !mesh.forceRenderingOff) {
                mesh.forceRenderingOff = true;
                _hidden.Add(mesh);
            }
        }
        End();
    }

    private static bool Near(Vector3 position, Vector3 anchor) =>
        Mathf.Abs(position.x - anchor.x) <= ReachX && Mathf.Abs(position.y - anchor.y) <= ReachY;

    private void End() {
        EndDen();

        // After the local escape the native seat stays hidden, but a
        // later visitor can still use the trap on their own visit.
        var escaped = _denFsm && _denFsm.ActiveStateName == "Relinquish Control";
        var localOnIt = !escaped && _fsm && System.Array.IndexOf(FreeStates, _fsm.ActiveStateName) < 0;
        var show = _captured && !localOnIt;
        if (show == _showing) {
            return;
        }

        if (localOnIt && _showing) {
            _showing = false;
            return;
        }

        _showing = show;
        if (_benchSprite != null) {
            _benchSprite.enabled = !show && !escaped;
        }

        if (_webbed != null) {
            _webbed.enabled = show;
        }

        if (_knight != null) {
            _knight.enabled = show;
        }

        if (show && _knightAnimator != null && _knightAnimator.GetClipByName("Shake") != null) {
            _knightAnimator.Play("Shake");
        }
    }

    private void EndDen() {
        if (_denKnightMesh == null) {
            return;
        }

        var localInDen = _denFsm != null && _denFsm.ActiveStateName is not ("Idle" or "Relinquish Control");
        if (localInDen) {
            _showingDen = false;
            return;
        }

        if (_capturedInDen == _showingDen) {
            return;
        }

        _showingDen = _capturedInDen;
        _denKnightMesh.enabled = _showingDen;
        if (_denWebbing != null) {
            _denWebbing.SendEvent(_showingDen ? "UP" : "DOWN");
        }
    }
}
