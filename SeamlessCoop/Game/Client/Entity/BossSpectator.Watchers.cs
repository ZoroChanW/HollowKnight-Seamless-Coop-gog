using System.Collections.Generic;
using System.Linq;
using Hkmp.Game.Client.Save;
using Hkmp.Networking.Packet.Data;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class BossSpectator {
    private readonly Dictionary<ushort, Entity> _watchers = new();
    private PlayMakerFSM _chandelier;


    // Match the native FindChild names. Do not renumber the other five
    // actors after Chandelier Smash removes the third one.
    private Dictionary<GameObject, ushort> WatcherSlots() {
        var slots = new Dictionary<GameObject, ushort>();
        for (var i = 0; i < 6; i++) {
            var actor = _battle.transform.Find("Black Knight " + (i + 1));
            if (actor) slots.Add(actor.gameObject, (ushort)(BossRoster.WatcherFirst + i));
        }
        return slots;
    }

    private void UpdateWatchers(bool host) {
        if (_finished || _watchers.Count != 6) return;
        if (PlayerData.instance.GetBool(BossRoster.Chandelier)) {
            if (_chandelier && _chandelier.ActiveStateName == "Idle") _chandelier.SetState("Drop");
            if (!_chandelier || _chandelier.ActiveStateName is "Slam" or "Activate") {
                var removed = _watchers[BossRoster.UnderChandelier].Object;
                if (removed.Host && removed.Host.activeSelf) removed.Host.SetActive(false);
                if (removed.Client && removed.Client.activeSelf) removed.Client.SetActive(false);
            }
        }
        var stage = _battle.ActiveStateName;
        if (stage == "End" || _attempt?.Activated == true) {
            if (_attempt?.Activated == true && stage != "End") _battle.SetState("End");
            if (host && _attempt?.Activated != true) Publish(true);
            _finished = true;
            OpenTrackedGates();
            return;
        }

        var hero = HeroController.instance;
        if (!_client.UpdateManager.Admitted && hero && !hero.cState.dead &&
            !global::GameManager.instance.IsInSceneTransition && stage == "Close" &&
            _area.Contains(hero.GetComponent<Collider2D>())) AdmitInside();
        if (!ActiveAttempt) return;
        if (stage == "Idle") _battle.SendEvent("ENTER");

        // A cold replica receives tombstones without replaying deaths. Restore
        // only their contribution. The native Skip action owns the chandelier.
        var left = _battle.FsmVariables.GetFsmInt("Battle Enemies");
        var live = _watchers.Values.Count(e => !e.Health.IsTerminal);
        if (left.Value > live) left.Value = live;
        if (host && (_attempt == null || _attempt.Members.Length == 0)) Publish(false);
    }
}
