// The vanilla Eternal Ordeal reuses a fixed set of actors. Replicate their
// ordinary HKMP state, leaving the random child draw to one scene simulator.
using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class BossSpectator {
    private PlayMakerFSM _killCounter, _warriors, _extras;
    private bool _joinedOrdeal, _extraRequested;
    private PlayMakerFSM _activeExtra;

    private void BindOrdeal(Scene scene) {
        var battle = scene.GetRootGameObjects().Single(root => root.name == "Battle Control");
        _starter = battle.LocateMyFSM("Control");
        _killCounter = battle.LocateMyFSM("Kill Counter");
        _warriors = battle.transform.Find("Dormant Warriors").gameObject.LocateMyFSM("Spawn");
        _extras = battle.transform.Find("Extra Zotes").gameObject.LocateMyFSM("Control");

        // A late score crosses several thresholds in one frame. The
        // leading IntCompare would leave each state before its original
        // SetParent / START, losing waves if this Knight takes over.
        foreach (var state in _starter.FsmStates) {
            if (state.Actions.Length > 1 && state.Actions[0] is IntCompare)
                state.Actions = state.Actions.OrderBy(action => action is IntCompare).ToArray();
        }
        On.HeroController.TakeMPQuick += DrainLiving;

        // The menu action writes platform data. Only run it on receipt
        // of the server's participant award, never on score catch-up.
        foreach (var action in _starter.GetState("Menu Unlock").Actions)
            if (action is MenuStyleUnlockAction or SetPlayerDataBool) action.Enabled = false;
    }

    // Salubra sends TakeMPQuick straight to the local Hero, also on
    // replicas. A death spectator has no collider to reject this attack.
    private void DrainLiving(On.HeroController.orig_TakeMPQuick orig, HeroController hero, int amount) {
        if (!hero.cState.dead) orig(hero, amount);
    }

    internal bool ReplicaOrdealEvent(HutongGames.PlayMaker.Fsm fsm, string message) {
        if (!_killCounter) return false;
        if (fsm == _killCounter.Fsm) return message is "ZOTE WARRIOR KILLED" or "ZOTELING KILLED";
        if (message != "START") return false;
        if (fsm == _extras.Fsm) {
            _extraRequested = true;
            return true;
        }
        return fsm == _warriors.Fsm;
    }

    private void UpdateOrdeal(bool host) {
        if (!ActiveAttempt || Members.Count == 0) return;
        var count = _starter.FsmVariables.GetFsmInt("Kills");
        var score = _attempt?.Remaining ?? 0;
        if (host) {
            // The native extra pool already contains a turret at zero kills.
            // Wait for the suppressed START and for any current draw to return.
            if (_extraRequested && (!_activeExtra || ReadyForDraw(_activeExtra))) {
                _extraRequested = false;
                _activeExtra = null;
                _extras.SendEvent("START");
            }
            if (_attempt is not { Members.Length: > 0 } || count.Value > score)
                Publish(false, BossRoster.OrdealWave, count.Value);
            return;
        }
        if (score == 0) return;

        // Native first kill normally reaches Music Init through the corpse.
        // History has no corpse event. A late visit starts at the live waves.
        if (_starter.ActiveStateName == "Music Init") {
            if (_joinedOrdeal) _starter.SetState("Start Warriors");
            else _starter.SendEvent("FIRST ZOTE END");
        }
        if (count.Value == score) return;
        count.Value = score;
        _killCounter.FsmVariables.GetFsmInt("Kills").Value = score;
        _killCounter.SetState("Counter Active?");
    }

    private static bool ReadyForDraw(PlayMakerFSM control) =>
        control.Fsm.ActiveState.Transitions.Any(edge => edge.EventName == "GO");

    // The spawn limit is a count of children, not a replicated variable.
    // Rebuild the active group after HKMP has restored each native FSM.
    internal void PromoteOrdeal(IEnumerable<Entity> entities) {
        if (!_killCounter || _attempt is not { Remaining: > 0 }) return;
        var active = _warriors.FsmVariables.GetFsmGameObject("Active Warriors").Value.transform;
        foreach (var entity in entities) {
            var body = entity.Object.Host;
            if (!body) continue;
            if (entity.Type is EntityType.TurretZoteling or EntityType.FlukeZoteling or EntityType.HeadOfZote) {
                var control = body.LocateMyFSM("Control");
                if (control.Fsm.ActiveState != null && !ReadyForDraw(control)) _activeExtra = control;
                continue;
            }
            if (entity.Type is not (EntityType.WarriorZoteling or EntityType.HeavyZoteling or EntityType.LankyZoteling))
                continue;
            if (body.LocateMyFSM("Control").ActiveStateName is not
                (null or "" or "Init" or "Dormant" or "Death" or "Death Reset"))
                body.transform.SetParent(active, true);
        }
        if (_warriors.ActiveStateName == "Dormant") _warriors.SendEvent("START");
    }
}
