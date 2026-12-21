using System.Linq;
using Hkmp.Networking.Packet.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class BossSpectator {
    internal void BindTroupe(string room, Scene content) {
        if (!_client.UpdateManager.BossRetry) return;
        var tent = room == BossRoster.Tent;
        var actorName = tent ? "Grimm Boss" : "Nightmare Grimm Boss";
        var actor = content.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<PlayMakerFSM>(true))
            .FirstOrDefault(f => f.name == actorName && f.FsmName == "Control");
        var main = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var fsms = main.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<PlayMakerFSM>(true)).ToArray();
        var intro = fsms.FirstOrDefault(f => f.name == (tent ? "Grimm Scene" : "Grimm Control") &&
            f.FsmName == (tent ? "Initial Scene" : "Control"));
        if (!actor || !intro) return;
        _content = content;
        _singleRoom = room;
        _combat = actor;
        _starter = intro;
        if (tent) {
            // Without the charm the authored Battle Ready never runs its
            // deactivation. Keep the additive actor idle until actual admission.
            if (!PlayerData.instance.equippedCharm_40) actor.gameObject.SetActive(false);
            _passage = fsms.First(f => f.name == "Defeated NPC" && f.FsmName == "Conversation Control");
            _openGates = fsms.Where(f => f.FsmName == "BG Control").ToArray();
            _area = new CombatArea(null, _openGates, actor.transform.position);
        } else {
            var area = main.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<CameraLockArea>(true))
                .First(a => a.name == "CameraLock Battle");
            // The camera extends beyond the barrier on the entry side.
            var gates = fsms.Where(f => f.name == "Dream Gate" && f.FsmName == "Control");
            _area = new CombatArea(area.GetComponent<BoxCollider2D>(), gates, intro.transform.position);
        }
    }

    private void UpdateTroupe(bool host) {
        if (_finished || !_starter || global::GameManager.instance.IsInSceneTransition) return;
        var tent = _singleRoom == BossRoster.Tent;
        var state = _starter.ActiveStateName;
        var end = tent ? _passage && _passage.ActiveStateName is "NPC Activated" or "Idle" :
            state == "Defeated Pause" || state == "Defeat Start";
        if (_attempt?.Activated == true || host && end && _attempt is { Members.Length: > 0 }) {
            if (host && _attempt?.Activated != true) Publish(true);
            if (tent) OpenTrackedGates();
            else if (_client.UpdateManager.Admitted && !end) {
                // A later entrant may still be in their native title sequence.
                if (state != "Fight Start") return;
                _starter.SendEvent("GRIMM DEFEATED");
            }
            _finished = true;
            return;
        }

        var hero = HeroController.instance;
        var start = tent ? "Battle Start" : "Fight Start";
        if (hero && !hero.cState.dead && !_client.UpdateManager.Admitted &&
            (state == start || ActiveAttempt) && _area.Contains(hero.GetComponent<Collider2D>())) AdmitInside();
        if (!ActiveAttempt || !_combat) return;
        // A guest can finish the native intro first. Wake only the combat actor,
        // not the other Knight's dialogue, controls or charm equipment.
        if (tent) {
            if (host && _attempt?.State != start && !_combat.gameObject.activeSelf) _combat.gameObject.SetActive(true);
            if (state is "Battle Ready" or "Absent") _starter.enabled = false;
        } else if (state == "Idle") {
            if (_client.UpdateManager.Admitted) _starter.SendEvent("ENTER");
            else if (host && _combat.ActiveStateName == "Dormant") _combat.SendEvent("WAKE");
        } else if (state is "Pan Over" or "Pan Over 2" && _client.UpdateManager.Admitted) {
            // Late entrant. Take Control 2 has closed the barrier and removed the
            // red vignette. Keep the native music and fade back, skip the title.
            var fader = _starter.FsmVariables.FindFsmGameObject("Black Fader").Value;
            fader.SetActive(true);
            foreach (var action in _starter.FsmStates.First(s => s.Name == "Title Up").Actions)
                if (action is HutongGames.PlayMaker.Actions.ApplyMusicCue or
                    HutongGames.PlayMaker.Actions.TransitionToAudioSnapshot) action.OnEnter();
            _starter.SetState("Return Pause");
        }
        if (host && _principal != null && _attempt?.State != start && _combat.gameObject.activeInHierarchy)
            Publish(false, start);
    }
}
