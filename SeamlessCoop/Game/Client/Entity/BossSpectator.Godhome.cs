// Adapted from HKMultiplayerMOD PantheonTogether.OnSceneEnd (f982e76b,
// MIT, Yesid Robayo). See THIRD_PARTY.md.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using HutongGames.PlayMaker.Actions;
using Modding;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class BossSpectator {
    private BossSceneController _godhome;
    private bool _nativeVictory;
    private PlayMakerFSM _pendingBattleStart;

    // HKMultiplayerMOD FsmStateSync.IsNoskBattle (MIT). Use its native
    // disguise trigger, but any current participant may initiate the reveal.
    private bool _sentReveal;
    private Collider2D _entryPlatform, _entryActor;
    private CombatArea _entryZone;

    private bool InEntryZone() => _entryZone.OverlapsFootprint(HeroController.instance.GetComponent<Collider2D>());

    // Arena normally removes the approach when the local Knight crosses.
    // A partner can trigger the cinematic while this Knight is still on it.
    internal bool DeferEntryPlatform(ActivateGameObject action) {
        if (!_godhome || !_starter || action.Fsm != _starter.Fsm || action.State.Name != "Arena" ||
            action.activate.Value) return false;
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (!target || target.name != "Entry Plat") return false;
        _entryZone = new CombatArea(_starter.transform.Find("Nosk Transform").GetComponent<BoxCollider2D>(),
            System.Array.Empty<PlayMakerFSM>(), default);
        if (InEntryZone()) return false;
        _entryPlatform = target.GetComponent<Collider2D>();
        _entryActor = _starter.transform.Find("Hornet Nosk").GetComponent<Collider2D>();
        return true;
    }

    private void UpdateReveal(bool host) {
        if (_entryPlatform) {
            if (InEntryZone()) {
                _entryPlatform.gameObject.SetActive(false);
                _entryPlatform = _entryActor = null;
            } else if (_entryActor && _entryActor.isActiveAndEnabled &&
                       !Physics2D.GetIgnoreCollision(_entryActor, _entryPlatform)) {
                // Like the Lords' cage, the deferred approach is local. A
                // low Swoop must not hit a ledge absent from native combat.
                Physics2D.IgnoreCollision(_entryActor, _entryPlatform);
            }
        }
        if (!ActiveAttempt || _attempt == null) return;
        var state = _starter.ActiveStateName;
        if (state == "Idle") {
            if (_attempt.State == BossRoster.Reveal) _starter.SendEvent("ENTER");
            if (_attempt.State == "Battle Start") {
                // A late entrant needs the battle music and arena, not a second
                // transformation over the already active, damaging actor.
                var cue = BossSequenceController.IsInSequence ? "GG Music" : "Orig Music";
                foreach (var action in _starter.GetState(cue).Actions)
                    if (action is ApplyMusicCue or TransitionToAudioSnapshot) action.OnEnter();
                foreach (var action in _starter.GetState("Arena").Actions.OfType<ActivateGameObject>())
                    action.OnEnter();
                _starter.SetState("Battle Start");
            }
        } else if (state == "Battle Start") {
            if (host && _attempt.State != state) Publish(false, state);
        } else if (!_sentReveal && _attempt.State == "Idle" && _client.UpdateManager.Admitted &&
                   state is BossRoster.Reveal or "Transform 2" or "Transform 3" or "Transform 4") {
            _sentReveal = true;
            _client.UpdateManager.AddRoomCommand(new EncounterProgress {
                Room = _client.UpdateManager.Room, RetryLease = RetryLease, State = BossRoster.Reveal,
                Revision = checked(_attempt.Revision + 1)
            });
        }
    }

    // As in HKMultiplayerMOD EnemySync.KeepOrderForTakeOver (MIT), keep a native
    // controller order missed while its listener was disabled by room admission.
    internal void RememberBattleStart(SendEventByName action, IEnumerable<Entity> entities) {
        if (!_godhome || action.sendEvent.Value != "BATTLE START" ||
            action.Fsm.GameObject.name != "Battle Scene" || action.State.Name != "Start") return;
        _pendingBattleStart = entities.Where(e => e.Health != null && e.Object.Host)
            .SelectMany(e => e.Object.Host.GetComponents<PlayMakerFSM>())
            .FirstOrDefault(fsm => fsm.FsmStates.Any(state => state.Name is "Sleep" or "Dormant" &&
                state.Transitions.Any(edge => edge.EventName == "BATTLE START")));
    }

    internal void BindGodhome(Scene scene) {
        if (!_client.UpdateManager.BossRetry) return;
        var controller = BossSceneController.Instance;
        if (!controller || controller.gameObject.scene != scene) return;
        _content = scene;
        _singleRoom = scene.name;
        if (scene.name == BossRoster.Ordeal) BindOrdeal(scene);
        if (scene.name == "GG_Radiance") BindFinale(scene);
        if (scene.name == BossRoster.WingedNosk)
            _starter = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "Battle Scene" &&
                go.transform.Find("Nosk Transform"))?.LocateMyFSM("Battle Control");
        _godhome = controller;
        controller.OnBossesDead += BossesDead;
        if (controller.BossLevel == 2 && !BossSequenceController.IsInSequence)
            ModHooks.SetPlayerVariableHook += KeepRadiantTrophy;
    }

    // BossChallengeUI writes its trophy unconditionally in OnBossesDead.
    // A Radiant hit ends a solo attempt. Our spectator must still take
    // the shared exit without earning (or losing) a personal no-hit trophy.
    private object KeepRadiantTrophy(System.Type type, string field, object value) =>
        type == typeof(BossStatue.Completion) && DefeatedInRadiant
            ? PlayerData.instance.GetVariableInternal<BossStatue.Completion>(field)
            : value;

    private bool DefeatedInRadiant => _godhome && _godhome.BossLevel == 2 && !BossSequenceController.IsInSequence &&
        (PlayerData.instance.health <= 0 || _roster is { Dead: true });

    private void BossesDead() {
        _nativeVictory = true;
        if (!DefeatedInRadiant) return;
        // Clear only the matching statue plaque effect on return.
        PlayerData.instance.currentBossStatueCompletionKey = "";
        PlayerData.instance.bossStatueTargetLevel = -1;
    }

    private void ClearGodhome() {
        ModHooks.SetPlayerVariableHook -= KeepRadiantTrophy;
        On.HeroController.TakeMPQuick -= DrainLiving;
        if (_godhome) _godhome.OnBossesDead -= BossesDead;
        _godhome = null;
        _warriors = _extras = _killCounter = _activeExtra = null;
        _joinedOrdeal = _extraRequested = false;
        _pendingBattleStart = null;
        _sentReveal = false;
        _entryZone = null;
        _entryPlatform = _entryActor = null;
        _nativeVictory = false;
    }

    // EndSceneDelayed aborts the completion callback if vanilla death is
    // taking this Knight out of the scene. A confirmed M12 spectator has
    // no such transition. Retain zero health, colliders off and the same
    // network status. Expose the distinction only inside the native iterator.
    internal IEnumerator EndGodhome(On.BossSceneController.orig_EndSceneDelayed orig,
        BossSceneController controller) {
        var native = orig(controller);
        return controller == _godhome && _nativeVictory && _roster is { Dead: true }
            ? ContinueGodhome(native, controller) : native;
    }

    private IEnumerator ContinueGodhome(IEnumerator native, BossSceneController controller) {
        try {
            while (_client.IsConnected && controller && controller == _godhome && _roster is { Dead: true }) {
                if (_confirmedVictory != RetryLease) {
                    yield return null;
                    continue;
                }
                var hero = HeroController.instance;
                var dead = hero.cState.dead;
                try {
                    hero.cState.dead = false;
                    if (!native.MoveNext()) yield break;
                } finally {
                    hero.cState.dead = dead;
                }
                yield return native.Current;
            }
        } finally {
            (native as System.IDisposable)?.Dispose();
        }
    }

    private void UpdateGodhome(bool host) {
        if (_finished) return;
        if (_singleRoom == "GG_Radiance" && _combat && UpdateRadiance(host)) return;
        if (_attempt?.Activated == true) {
            _finished = true;
            // The local death callback normally ends the scene. Some actors
            // signal only the controller of the simulator. Let each Knight's
            // original controller choose the next scene, bindings and rewards.
            if (!_nativeVictory && _client.UpdateManager.Admitted && !_godhome.customExitPoint &&
                BossSequenceController.IsInSequence && !BossSequenceController.IsLastBossScene)
                _godhome.EndBossScene();
            return;
        }
        var hero = HeroController.instance;
        if (!hero || global::GameManager.instance.IsInSceneTransition) return;
        if (!_client.UpdateManager.Admitted && !hero.cState.dead && _godhome.HasTransitionedIn)
            AdmitInside();

        if (_singleRoom == BossRoster.Ordeal) {
            UpdateOrdeal(host);
            return;
        }
        if (_singleRoom == BossRoster.WingedNosk && _starter) UpdateReveal(host);
        if (!host || !ActiveAttempt || Members.Count == 0) return;
        if (_pendingBattleStart && _pendingBattleStart.isActiveAndEnabled &&
            _pendingBattleStart.ActiveStateName is not (null or "" or "Init")) {
            var receiver = _pendingBattleStart;
            _pendingBattleStart = null;
            if (receiver.ActiveStateName is "Sleep" or "Dormant") receiver.SendEvent("BATTLE START");
        }
        if (_nativeVictory) {
            Publish(true, "End");
            _finished = true;
        } else if (_attempt is not { Members.Length: > 0 }) {
            Publish(false, _singleRoom == BossRoster.WingedNosk ? "Idle" : "Battle Start");
        }
    }
}
