using System.Linq;
using Hkmp.Networking.Packet.Data;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class BossSpectator {
    private bool Sanctum => _content.name == BossRoster.SoulRoom + "_boss";
    private CombatArea _wakeZone, _lowerFloor;
    private PlayMakerFSM _second, _window, _reward;
    private GameObject _decoy;
    private bool _phaseSent;

    private void ClearSanctum() {
        _wakeZone = _lowerFloor = null;
        _second = _window = _reward = null;
        _decoy = null;
        _phaseSent = false;
    }

    private void BindSanctum(Scene content) {
        var actors = content.GetRootGameObjects().SelectMany(root =>
            root.GetComponentsInChildren<PlayMakerFSM>(true)).ToArray();
        _combat = actors.First(f => f.FsmName == "Mage Lord");
        _second = actors.First(f => f.FsmName == "Mage Lord 2");
        _window = actors.First(f => f.name == "mage_window" && f.FsmName == "Break");
        _decoy = actors.First(f => f.FsmName == "Quake Fake").gameObject;
        _content = content;
        var room = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        var main = room.SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true)).ToArray();
        _reward = main.First(f => f.name == "Quake Pickup");
        // The other gate is the lower exit, opened by each Knight's real Dive.
        _openGates = main.Where(f => f.FsmName == "BG Control" && f.name == "Battle Gate").ToArray();
        _entry = _combat.transform.Find("Start Range").GetComponent<Collider2D>();
        _wakeZone = new CombatArea(_entry, System.Array.Empty<PlayMakerFSM>(), _combat.transform.position);
        _area = new CombatArea(_entry, _openGates, _combat.transform.position);
        BindLowerFloor(room);
    }

    private void BindLowerFloor(GameObject[] room) {
        var lower = room.SelectMany(root => root.GetComponentsInChildren<CameraLockArea>(true))
            .First(zone => zone.name == "CameraLockArea Stay");
        _lowerFloor = new CombatArea(lower.GetComponent<Collider2D>(), System.Array.Empty<PlayMakerFSM>(),
            _second.transform.position);
    }

    internal void SanctumSignal(SendEventByName action, bool host) {
        if (!Sanctum || _finished) return;
        var signal = action.sendEvent.Value;
        if (signal == BossRoster.SoulEnd && action.Owner.name.StartsWith("Corpse Mage Lord 2")) {
            if (host) Publish(true);
            _finished = true;
        } else if (action.Owner.name == "Knight Get Quake Fake" && _client.UpdateManager.Admitted &&
                   signal == BossRoster.SoulBreak) {
            Hkmp.Logging.Logger.Info($"[Boss] decoy signal={signal}");
            _client.UpdateManager.AddRoomCommand(new EncounterProgress {
                Room = _client.UpdateManager.Room, RetryLease = RetryLease,
                Revision = checked((_attempt?.Revision ?? 0) + 1), State = signal
            });
        }
    }

    private void UpdateSanctum(bool host) {
        if (_finished) return;
        if (_attempt?.Activated == true) {
            _finished = true;
            if (_reward && _reward.ActiveStateName == "Idle") _reward.SendEvent(BossRoster.SoulEnd);
            return;
        }
        var hero = HeroController.instance;
        if (!_client.UpdateManager.Admitted && hero && !hero.cState.dead &&
            !global::GameManager.instance.IsInSceneTransition && hero.TryGetComponent<Collider2D>(out var body) &&
            (!ActiveAttempt ? _wakeZone.OverlapsFootprint(body) : _area.Contains(body) ||
                _attempt?.State == BossRoster.SoulBreak && _lowerFloor.OverlapsFootprint(body))) AdmitInside();
        if (host && ActiveAttempt && _combat && _combat.ActiveStateName == "Sleep") _combat.SendEvent("WAKE");
        if (host && ActiveAttempt && Members.Count != 0 && (_attempt == null || _attempt.Members.Length == 0))
            Publish(false);
        if (_attempt?.State != BossRoster.SoulBreak) return;
        // HKMultiplayerMOD FsmStateSync (MIT): retire the false orb only.
        // Its sibling Knight runs the collecting player's own cutscene.
        if (_decoy && _decoy.activeSelf) _decoy.SetActive(false);
        if (!host) return;
        if (_window && _window.ActiveStateName == "Idle") _window.SendEvent(BossRoster.SoulBreak);
        WakeLowerFloor();
    }

    private void WakeLowerFloor() {
        // The native Init height check starts phase two when a Knight falls.
        // The simulation owner can still be upstairs while a peer lands.
        if (!_phaseSent && _second && _second.ActiveStateName == "Init" &&
            _players.Any(p => _lowerFloor.OverlapsFootprint(p.LiveBody) && Participant(p.Id, p.RoomVisit))) {
            _phaseSent = true;
            _second.SendEvent(BossRoster.SoulPhase);
        }
    }
}
