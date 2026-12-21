// HKMultiplayerMOD 09e8ae3, PartnerTravel.LocalAnswer, Harmful, Place and
// SceneTravel.Begin (MIT, Yesid Robayo). Reuse the authenticated visit channel,
// not the upstream session or temporary writes to the personal Dreamgate.
using System;
using System.Collections;
using System.IO;
using Hkmp.Networking.Packet.Data;
using Hkmp.Ui;
using Hkmp.Util;
using UnityEngine;
using UnityEngine.SceneManagement;
using NativeGame = global::GameManager;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class KnightCombat {
    private uint _travelRevision, _request, _destinationVisit;
    private float _until;
    private bool _asked;
    private ClientPlayerData _destination;
    internal bool? TravelEnabled { get; private set; }

    private void ResetTravel() {
        _destination = null;
        _request = _travelRevision = 0;
        TravelEnabled = null;
        _asked = false;
    }

    private uint TravelPacket(Move op, uint key, Action<BinaryWriter> write) {
        var serial = ++_sequence;
        _send(Combat.Packet(op, Login, _visit, serial, key, write));
        return serial;
    }

    internal void ToggleTravel() {
        if (Host && Supported && TravelEnabled is bool current)
            TravelPacket(Move.TravelToggle, _travelRevision, w => w.Write(!current));
    }

    internal static bool Harmful(Vector2 center, Vector2 size) {
        foreach (var hit in Physics2D.OverlapBoxAll(center + new Vector2(0f, -.3f), size + new Vector2(.4f, .6f), 0f)) {
            var damage = hit.GetComponent<DamageHero>();
            if (damage && damage.isActiveAndEnabled && damage.damageDealt > 0) return true;
        }
        return false;
    }

    private bool LocalAnswer(bool departing, out Vector3 position) {
        position = default;
        var gm = NativeGame.instance;
        var hero = HeroController.UnsafeInstance;
        var pd = PlayerData.instance;
        if (!Supported || TravelEnabled != true || _phase != Round.Idle ||
            (_flags & (Condition.Interrupted | Condition.Encounter)) != 0 || !KnightContacts.CanChallenge() ||
            !OrdinaryArenaScenes.TravelRoom(gm.sceneName) || !gm.HasFinishedEnteringScene ||
            !hero.cState.onGround || hero.cState.attacking || hero.cState.dashing || hero.cState.recoiling ||
            pd.health + pd.healthBlue <= 0 || departing && pd.hasXunFlower && !pd.xunFlowerBroken) return false;
        var box = hero.GetComponent<BoxCollider2D>();
        if (!box || !box.enabled || Harmful(box.bounds.center, box.bounds.size)) return false;
        var feet = hero.transform.position;
        var floor = Physics2D.Raycast(feet, Vector2.down, 2f, LayerMask.GetMask("Terrain"));
        if (!floor.collider || floor.collider.attachedRigidbody || floor.normal.y < .8f ||
            BossSpectator.SafeGround(hero, feet) is not { } safe || Mathf.Abs(safe.y - feet.y) > .25f) return false;
        position = safe;
        return true;
    }

    internal bool RequestTravel(ClientPlayerData player) {
        var entry = ObservationClient.Instance.Partners.Get(player);
        var gm = NativeGame.instance;
        // The equipment card may still say resting after a Knight stands up.
        // Use its visit, but let both live readiness checks decide availability.
        if (entry == null || entry.Visit == 0 || _destination != null ||
            !LocalAnswer(true, out _) || !gm.isPaused) return false;
        _destination = player;
        _destinationVisit = entry.Visit;
        _until = Time.unscaledTime + 6;
        gm.StartCoroutine(gm.PauseGameToggle());
        return true;
    }

    private void Refused() {
        _destination = null;
        _request = 0;
        UiManager.InternalChatBox.AddMessage(UiManager.Label("travelUnsafe"));
    }

    private void UpdateTravel() {
        if (!_asked && Supported) {
            _asked = true;
            Send(Move.TravelHello);
        }
        if (_destination == null) return;
        if (Time.unscaledTime > _until || TravelEnabled != true ||
            ObservationClient.Instance.Partners.Get(_destination)?.Visit != _destinationVisit) {
            Refused();
            return;
        }
        if (_request != 0 || NativeGame.instance.isPaused || !HeroController.instance.acceptingInput) return;
        if (!LocalAnswer(true, out _)) { Refused(); return; }
        _request = TravelPacket(Move.TravelAsk, _travelRevision, w => {
            w.Write(_destination.Id);
            w.Write(_destinationVisit);
        });
    }

    private void AnswerTravel(uint key, ushort from, bool current = true) {
        var point = default(Vector3);
        var ok = current && LocalAnswer(false, out point);
        TravelPacket(Move.TravelAnswer, key, w => {
            w.Write(from);
            w.Write(ok ? point.x : float.NaN);
            w.Write(ok ? point.y : float.NaN);
        });
    }

    // Give a grounded swing already in flight time to finish. Never carry an
    // approval across a new visit, control loss, harm, or a settings change.
    private IEnumerator FinishSwing(uint key, ushort from, HeroController hero) {
        var visit = _visit;
        var generation = _generation;
        var revision = _travelRevision;
        var health = _real;
        var until = Time.unscaledTime + .4f;
        while (hero && hero.cState.attacking && hero.cState.onGround && Time.unscaledTime < until &&
               _generation == generation && _travelRevision == revision && _visit == visit && _real == health)
            yield return null;
        if (_visit != visit || revision != _travelRevision) yield break;
        AnswerTravel(key, from, hero && _generation == generation && _real == health && Time.unscaledTime <= until);
    }

    private void OnTravel(Move op, uint key, BinaryReader reader) {
        if (op == Move.TravelSetting && key >= _travelRevision) {
            _travelRevision = key;
            TravelEnabled = reader.ReadBoolean();
        } else if (op == Move.TravelQuery) {
            var from = reader.ReadUInt16();
            var hero = HeroController.UnsafeInstance;
            if (hero && hero.cState.attacking && hero.cState.onGround && KnightContacts.CanChallenge())
                NativeGame.instance.StartCoroutine(FinishSwing(key, from, hero));
            else AnswerTravel(key, from);
        } else if (op == Move.TravelResult && _destination != null && _request != 0 && key == _request) {
            var gm = NativeGame.instance;
            if (Time.unscaledTime > _until || gm.isPaused || !LocalAnswer(true, out _) ||
                ObservationClient.Instance.Partners.Get(_destination)?.Visit != _destinationVisit ||
                !EncodeUtil.TryGetStringName(reader.ReadUInt16(), out var scene) ||
                !OrdinaryArenaScenes.TravelRoom(scene)) { Refused(); return; }
            var target = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _request = 0;
            _destination = null;
            if (!(Mathf.Abs(target.x) < 2048 && Mathf.Abs(target.y) < 2048)) { Refused(); return; }
            if (gm.sceneName == scene) {
                var hero = HeroController.instance;
                if (BossSpectator.SafeGround(hero, target) is not { } ground ||
                    Mathf.Abs(ground.y - target.y) > .25f) { Refused(); return; }
                ground.z = hero.transform.position.z;
                hero.transform.position = ground;
                hero.SetHazardRespawn(ground, hero.cState.facingRight);
                gm.cameraCtrl.PositionToHero(true);
            } else gm.StartCoroutine(Travel(gm, scene, target));
        }
    }

    // The native dreamGate branch reads FindEntryPoint before the scene fade.
    // Override this one lookup, never edit dreamGateScene/X/Y or the bench.
    private static IEnumerator Travel(NativeGame gm, string scene, Vector2 point) {
        Vector2? EntryPoint(On.GameManager.orig_FindEntryPoint orig, NativeGame self, string gate, Scene filter) =>
            self == gm && gate == "dreamGate" && self.entryGateName == gate &&
            (!filter.IsValid() || filter.name == scene)
                ? point : orig(self, gate, filter);

        On.GameManager.FindEntryPoint += EntryPoint;
        try {
            gm.BeginSceneTransition(new NativeGame.SceneLoadInfo {
                SceneName = scene,
                // LeaveScene(null) keeps the previous doorway's transition_vel.
                // Use the native zero-velocity departure for a fixed entry point.
                HeroLeaveDirection = GlobalEnums.GatePosition.bottom,
                EntryGateName = "dreamGate",
                EntryDelay = 0f,
                PreventCameraFadeOut = false,
                WaitForSceneTransitionCameraFade = true,
                AlwaysUnloadUnusedAssets = true
            });
            yield return null;
            while (gm && gm.IsInSceneTransition) yield return null;
        } finally {
            On.GameManager.FindEntryPoint -= EntryPoint;
        }
        var hero = HeroController.UnsafeInstance;
        if (gm && hero && gm.sceneName == scene && gm.entryGateName == "dreamGate" && !hero.cState.dead) {
            hero.SetHazardRespawn(hero.transform.position, hero.cState.facingRight);
            gm.cameraCtrl.PositionToHero(true);
            // DoEnterSceneDreamGate completes entry and control, but relies on
            // its caller for the fade. As in HKMultiplayerMOD SceneTravel.Update.
            gm.FadeSceneIn();
        }
    }
}
