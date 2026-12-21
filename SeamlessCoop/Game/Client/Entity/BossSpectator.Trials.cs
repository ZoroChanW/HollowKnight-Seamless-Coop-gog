// Adapted from HKMultiplayerMOD f982e76b (MIT, Yesid Robayo). See THIRD_PARTY.md.
using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet.Data;
using Modding;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class BossSpectator {
    private Entity _trial;
    internal Entity TrialController => _trial;
    private BoxCollider2D _trialGate, _trialCentre;
    private bool _trialEntered;
    private PlayMakerFSM _mimicBottle;
    private bool _bottleBroken;

    internal void CaptureTrial(Scene room) {
        if (!_client.UpdateManager.BossRetry) return;
        var manager = room.GetRootGameObjects().FirstOrDefault(go => go.name == "Colosseum Manager");
        if (manager) _rematch = new ArenaRetry(new[] { manager.transform });
    }

    internal void BindTrialCage(PlayMakerFSM cage, GameObject actor) {
        _rematch?.BindCage(cage, actor);
        TrackBottle(actor);
    }

    // HKMultiplayerMOD FsmStateSync.IsMimicBottle. Never route an ordinary rescue through a wave.
    private void TrackBottle(GameObject actor) {
        if (actor.name.StartsWith("Grub Mimic Bottle", System.StringComparison.Ordinal))
            _mimicBottle = actor.LocateMyFSM("Bottle Control");
    }

    internal bool LocalMimic(ActivateGameObject action) =>
        _mimicBottle && action.Fsm.Name == "Grub Control" && action.State.Name == "Transform" &&
        action.Owner.transform.IsChildOf(_mimicBottle.transform);

    private void ResetTrial(Dictionary<ushort, Entity> entities, OrdinaryTargets targets, bool host) {
        _trialEntered = _bottleBroken = false;
        _mimicBottle = null;
        _rematch.Rebuild(new HashSet<ushort>(Members), entities, targets, host);
        Members.Clear();
        BindTrial(_content, entities.Values);
        BindMembers(_content, entities.Values);
        foreach (var actor in _rematch.WaveActors) {
            var bottle = actor.GetComponentsInParent<PlayMakerFSM>(true).FirstOrDefault(f => f.FsmName == "Bottle Control");
            if (bottle) TrackBottle(bottle.gameObject);
        }
    }

    internal void BindTrial(Scene room, IEnumerable<Entity> entities) {
        if (!_client.UpdateManager.BossRetry) return;
        _trial = entities.FirstOrDefault(e => e.Type == EntityType.ColosseumManager && e.Object.Host.scene == room);
        if (_trial == null) return;
        _content = room;
        _singleRoom = room.name;
        _combat = _trial.Object.Host.LocateMyFSM("Battle Control");
        _trialGate = room.GetRootGameObjects().FirstOrDefault(go => go.name == "Colosseum Gate")?.GetComponent<BoxCollider2D>();
        _trialCentre = _trial.Object.Host.transform.Find("Centre Detect")?.GetComponent<BoxCollider2D>();
    }

    internal bool LocalTrialEvent(SendEventByName action, bool host) {
        if (_mimicBottle && !_bottleBroken && action.Fsm == _mimicBottle.Fsm &&
            action.State.Name == "Shatter" && action.sendEvent.Value == "FREE" && _trialEntered) {
            _bottleBroken = true;
            _client.UpdateManager.AddRoomCommand(new EncounterProgress {
                Room = _client.UpdateManager.Room, RetryLease = RetryLease, State = "Shatter",
                Revision = checked((_attempt?.Revision ?? 0) + 1)
            });
        }
        if (_trial == null || action.Fsm.Name != "Manager" ||
            action.Owner != _trial.Object.Host && action.Owner != _trial.Object.Client) return false;
        var skip = action.sendEvent.Value switch {
            "WAVES START" => !host || _combat.ActiveStateName != "Idle",
            "GATE CLOSE" or "GIVE GEO" => !_trialEntered,
            _ => false
        };
        if (!skip) return false;
        action.Finish();
        return true;
    }

    private void UpdateTrial(bool host) {
        var hero = HeroController.instance;
        if (!hero || !_trialGate || global::GameManager.instance.IsInSceneTransition) return;
        var owner = host ? _trial.Object.Host : _trial.Object.Client;
        if (!owner || !owner.activeInHierarchy) return;
        var manager = owner.LocateMyFSM("Manager");
        if (!manager) return;

        // Detect is further inside than the closed gate. Late entrants can pass inward.
        if (!_trialEntered && !_finished && _attempt?.Activated != true && !hero.cState.dead &&
            hero.GetComponent<Collider2D>().bounds.min.x > _trialGate.transform.TransformPoint(_trialGate.offset).x +
                Mathf.Abs(_trialGate.size.x * _trialGate.transform.lossyScale.x) * 0.5f) {
            _trialEntered = true;
            AdmitInside();
            _trialGate.gameObject.LocateMyFSM("Rise")?.SendEvent("GATE CLOSE");
        }

        if (!_bottleBroken && _attempt?.State == "Shatter" && _mimicBottle &&
            _mimicBottle.isActiveAndEnabled && _mimicBottle.ActiveStateName == "Idle") {
            _bottleBroken = true;
            _mimicBottle.SetState("Shatter");
        }

        if (host && ActiveAttempt) {
            if (Members.Count != 0 && (_attempt == null || _attempt.Members.Length == 0)) Publish(false, "Entry");
            if (manager.ActiveStateName == "Idle" && (!_trialEntered || _combat.ActiveStateName != "Idle"))
                manager.SendEvent("HERO ENTER");
            if (manager.ActiveStateName == "Entry" && _combat.ActiveStateName is not ("" or "Idle" or "Init"))
                manager.SendEvent("HERO CENTRE");
            if (manager.ActiveStateName == "Entry" && _trialCentre) {
                foreach (var survivor in _roster.Survivors) {
                    var partner = LivingPlayer(survivor)?.PlayerObject;
                    if (partner && _trialCentre.OverlapPoint(partner.transform.position)) {
                        manager.SendEvent("HERO CENTRE");
                        break;
                    }
                }
            }
            if (_combat.ActiveStateName == "End" || manager.ActiveStateName == "Reward Antic") Publish(true, "End");
        }

        var rolling = _attempt is { Members.Length: > 0 };
        if (!host && _trialEntered && rolling) {
            if (manager.ActiveStateName == "Idle") manager.SendEvent("HERO ENTER");
            if (manager.ActiveStateName == "Entry") manager.SendEvent("HERO CENTRE");
        }
        if (_attempt?.Activated != true) return;
        _finished = true;
        if (_trialEntered && manager.ActiveStateName == "Waves Start") manager.SendEvent("WAVES COMPLETED");
    }
}
