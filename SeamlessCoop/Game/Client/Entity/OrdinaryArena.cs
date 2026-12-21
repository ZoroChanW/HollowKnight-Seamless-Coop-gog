using System;
using System.Collections.Generic;
using Hkmp.Networking.Packet.Data;
using Hkmp.Networking.Client;
using Hkmp.Game.Client.Save;
using Logger = Hkmp.Logging.Logger;
using Object = UnityEngine.Object;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hkmp.Game.Client.Entity;

/// <summary>Separates the ordinary Battle Control start from each Knight's local gate and camera.</summary>
internal sealed class OrdinaryArena {
    private readonly PlayMakerFSM _battle;
    private readonly Collider2D[] _regions;
    private readonly FsmGameObject _guard;
    private readonly GameObject _introduction;
    private readonly CombatArea _combatArea;
    private readonly Trigger2dEvent _entry;
    private readonly SendEventByName _close;
    private readonly Dictionary<PlayMakerFSM, BoxCollider2D> _gates;
    private readonly List<BoxCollider2D> _boundaries = new();
    private readonly HashSet<HealthManager> _actors;
    private readonly HashSet<string> _sharedWaveKeys;
    internal ArenaRetry Retry { get; }
    private readonly HashSet<GameObject> _shots = new();
    private readonly HashSet<ushort> _spawned = new();
    private readonly Dictionary<ushort, uint> _admitted = new();
    private readonly Dictionary<ushort, uint> _failedVisits = new();
    private readonly List<(GameObject Area, ActivateGameObject Entry, bool Outside)> _cameras = new();
    private readonly FsmInt _remaining;
    private readonly string _terminal;
    private bool Open => _battle.ActiveStateName == _terminal;
    private readonly FsmBool _activated;
    private EncounterProgress _progress;
    private bool _ready;
    internal uint AttemptLease => _progress?.RetryLease ?? 0;
    internal bool VictoryReady => _battle && (_guard != null || Open && !_boundaryClosed) &&
        _progress is { Activated: true, Remaining: 0 };
    private bool _mirroring;
    private bool _resumeAfterBootstrap;
    private bool _started;
    private Wait _resumedWait;
    private FsmFloat _authoredWait;
    private bool _sharedBroadcast;
    private bool _boundaryClosed;
    private bool _startedFromPeer;
    private bool _localEntered;

    private OrdinaryArena(PlayMakerFSM battle, Collider2D region, Trigger2dEvent entry, SendEventByName close,
        Dictionary<PlayMakerFSM, BoxCollider2D> gates) {
        _battle = battle;
        _regions = battle.gameObject.scene.name == OrdinaryArenaScenes.LurkerRoom
            ? battle.GetComponents<Collider2D>() : [region];
        _entry = entry;
        _close = close;
        _gates = gates;
        // Palace guards and the manual-sleep sentry signal a kill instead
        // of decrementing a wave counter. Open is the exit after the wait.
        var start = battle.FsmStates.First(s => s.Actions.Contains(close));
        _terminal = battle.FsmStates.Any(s => s.Name == "Open") ? "Open" : "End";
        _remaining = battle.FsmVariables.FindFsmInt("Battle Enemies") ?? new FsmInt();
        _activated = battle.FsmVariables.GetFsmBool("Activated");
        // Resolve the authored bindings before entity discovery, including inactive camera children.
        var initialization = battle.FsmStates.Where(s => s.Name == battle.Fsm.StartState || s.Name == "Init")
            .SelectMany(s => s.Actions).ToArray();
        foreach (var action in initialization) {
            if (action is GetOwner owner) owner.storeGameObject.Value = battle.gameObject;
            else if (action is FindChild find) {
                var parent = battle.Fsm.GetOwnerDefaultTarget(find.gameObject);
                if (parent) find.storeResult.Value = parent.transform.Find(find.childName.Value)?.gameObject;
            } else if (action is FindGameObject lookup && lookup.withTag.Value == "Untagged" && !string.IsNullOrEmpty(lookup.objectName.Value)) {
                var obj = GameObject.Find(lookup.objectName.Value);
                if (!obj || obj.scene != battle.gameObject.scene)
                    obj = battle.gameObject.scene.GetRootGameObjects().FirstOrDefault(root => root.name == lookup.objectName.Value);
                if (obj) lookup.store.Value = obj;
            }
        }
        foreach (var activate in start.Actions.OfType<ActivateGameObject>()) {
            var target = battle.Fsm.GetOwnerDefaultTarget(activate.gameObject);
            if (target && target.GetComponent<CameraLockArea>()) {
                var initial = initialization.OfType<ActivateGameObject>().LastOrDefault(action =>
                    battle.Fsm.GetOwnerDefaultTarget(action.gameObject) == target);
                _cameras.Add((target, activate, initial?.activate.Value ?? target.activeSelf));
            }
        }
        // The chase has a single authored guard instead of a wave tree.
        // The floor and the tall side gate enclose the room. Neither of the
        // two approach triggers is the full area after the floor closes.
        if (battle.gameObject.scene.name == OrdinaryArenaScenes.LurkerRoom) {
            _guard = battle.FsmVariables.FindFsmGameObject("Pale Lurker");
            _introduction = battle.transform.Find("Lurker Intro").gameObject;
            var side = battle.transform.Find("Lurker Gate").GetComponent<PlayMakerFSM>();
            _combatArea = new CombatArea(region, gates.Keys.Append(side), region.bounds.center, true);
        }
        Retry = _guard == null ? new ArenaRetry(battle, _terminal == "Open") :
            new ArenaRetry(new[] { _guard.Value.transform });
        _actors = new HashSet<HealthManager>(Retry.WaveActors);
        _sharedWaveKeys = _actors.Where(a => a.transform.IsChildOf(battle.transform) &&
                a.TryGetComponent<PersistentBoolItem>(out var item) && item.semiPersistent)
            .GroupBy(a => a.name).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        // Count the authored guard, not its pool of summons. Detect still
        // starts the fight. Late arrivals may enter through either gate.
        if (gates.Count == 2 && _actors.Count(actor => !actor.transform.IsChildOf(battle.transform) &&
                (Component.HealthManagerComponent.NativeBattle(actor) == battle.gameObject ||
                 initialization.OfType<SetFsmGameObject>().Any(a => a.setValue.Value == battle.gameObject &&
                     battle.Fsm.GetOwnerDefaultTarget(a.gameObject) == actor.gameObject))) == 1)
            _combatArea = new CombatArea(region, gates.Keys, battle.transform.position);
    }

    internal static OrdinaryArena Bind(Scene scene) {
        if (!OrdinaryArenaScenes.HasLocalBattleGates(scene.name)) return null;
        var fsms = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true)).ToArray();
        var guard = scene.name == OrdinaryArenaScenes.LurkerRoom;
        if (guard && SaveDataMapping.BattleCleared(SaveDataMapping.LurkerClear)) return null;
        var control = guard ? "Battle Start" : "Battle Control";
        var battle = fsms.FirstOrDefault(fsm => fsm.FsmName == control &&
            fsm.name == OrdinaryArenaScenes.Controller(scene.name));
        if (!battle || !battle.TryGetComponent(out Collider2D region)) return null;
        // The trigger action points at the opening state's BG CLOSE. Some native
        // controllers call that state Start and others call it Wave 1.
        var opening = (from state in battle.FsmStates
                       from trigger in state.Actions.OfType<Trigger2dEvent>()
                       from transition in state.Transitions
                       where transition.FsmEvent == trigger.sendEvent
                       let start = battle.Fsm.GetState(transition.ToState)
                       from broadcast in start.Actions.OfType<SendEventByName>()
                       where broadcast.sendEvent.Value == "BG CLOSE" ||
                             broadcast.sendEvent.Value == "WAKE" && start.Transitions.Any(t => t.EventName == "ROYAL GUARD KILLED")
                       select (trigger, broadcast)).FirstOrDefault();
        var (entry, close) = opening;
        if (entry == null) return null;
        var gates = fsms.Where(g => g.FsmName == "BG Control" && g.GetComponent<BoxCollider2D>() &&
            g.FsmStates.Any(s => s.Transitions.Any(t => t.FsmEvent.Name == close.sendEvent.Value)))
            .ToDictionary(g => g, g => g.GetComponent<BoxCollider2D>());
        return gates.Count == 0 && close.sendEvent.Value != "WAKE" ? null : new OrdinaryArena(battle, region, entry, close, gates);
    }

    // The native "Activate" branch on a later visit can leave Wave 1 alive.
    // Retire only the authored wave bindings. Never send Die or reward events.
    private bool _retiredClear;
    internal void RetireClearedWaves(Dictionary<ushort, Entity> entities) {
        if (_retiredClear || !_battle || _started || !_activated.Value || _battle.ActiveStateName != "Activate") return;
        _retiredClear = true;
        foreach (var id in Retry.WaveIds) {
            if (!entities.TryGetValue(id, out var actor)) continue;
            if (actor.Object.Host) actor.Object.Host.SetActive(false);
            if (actor.Object.Client) actor.Object.Client.SetActive(false);
        }
    }

    // HKMultiplayerMOD EnemySync.KeepArenaRestartable / ArenaUnwon and
    // SceneObjectSync's Start hook (MIT). Different waves can reuse the
    // exact same native save key. Only their encounter slot can say which
    // body died. The controller's own Activated still owns permanent clear.
    internal bool KeepArenaRestartable(PersistentBoolItem item) {
        if (_sharedWaveKeys.Count == 0 || !_battle || item.gameObject.scene != _battle.gameObject.scene ||
            !item.semiPersistent || !_sharedWaveKeys.Contains(item.GetId()) ||
            !item.TryGetComponent<HealthManager>(out _)) return false;

        item.OnGetSaveState += (ref bool dead) => {
            if (dead && _battle && !_activated.Value) dead = false;
        };
        return !_activated.Value;
    }

    internal bool Fighting => _started && !_activated.Value;
    internal bool Contains(HealthManager actor) => _actors.Contains(actor) || Component.HealthManagerComponent.IsEncounterRelease(actor);
    internal void AddReleased(HealthManager actor) => _actors.Add(actor);
    internal bool OwnsEmitter(GameObject obj) => obj && (Retry.OwnsSource(obj.transform) ||
        obj.GetComponentInParent<HealthManager>() is { } hp && Contains(hp));
    internal void AddSpawn(Entity entity) {
        _spawned.Add(entity.Id);
        entity.Health?.SetEncounterMember(true);
        if (entity.Object.Host.TryGetComponent<HealthManager>(out var host)) _actors.Add(host);
    }
    internal void TrackShot(ushort emitter, GameObject shot) {
        if (Retry.WaveIds.Contains(emitter) || _spawned.Contains(emitter)) _shots.Add(shot);
    }
    internal void Recycled(GameObject shot) => _shots.Remove(shot);
    internal bool Participates(ClientPlayerData player) => player == null
        ? _localEntered
        : _admitted.TryGetValue(player.Id, out var visit) && visit == player.RoomVisit;
    internal void Leave(ushort id) {
        _admitted.Remove(id);
        _failedVisits.Remove(id);
    }

    internal bool OwnsCamera(GameObject obj) => _cameras.Any(camera => camera.Area == obj);

    internal GameObject FindLocalCamera(FindGameObject lookup) {
        if (lookup.Fsm != _battle.Fsm) return null;
        foreach (var camera in _cameras)
            if (camera.Area.name == lookup.objectName.Value) return camera.Area;
        return null;
    }

    private void RestoreOutsideCamera() {
        foreach (var camera in _cameras) camera.Area.SetActive(camera.Outside);
    }

    // A detached guard only notifies its simulator. A witness who entered before the
    // first wave snapshot may still be in Start, even with the persistent clear set.
    private bool NeedsRestore(EncounterProgress progress) =>
        _mirroring || progress.Activated && progress.State == _terminal && !Open;

    internal void Bootstrap(EncounterProgress progress, bool initial, bool host) {
        _ready = true;
        if (progress == null) return;
        if (progress.State.Length == 0) {
            _progress = progress;
            return;
        }
        if (initial && !host) _mirroring = true;
        _resumeAfterBootstrap = host && (_mirroring || _battle.ActiveStateName != progress.State);
        if (_resumeAfterBootstrap) _mirroring = true;
        _progress = progress;
        if (NeedsRestore(progress)) Restore(progress, false);
        else if (host) _remaining.Value = progress.Remaining;
    }

    // HKMultiplayerMOD EnemySync.Detached (MIT, Yesid Robayo). A live wave
    // body cannot be under its spent summon on the sender. HKMP already
    // carries both active states. Read them before promotion consumes either
    // replica, without replaying the summon or touching future waves.
    internal void RestoreReleasedChildren(Dictionary<ushort, Entity> entities) {
        foreach (var id in Retry.WaveIds) {
            if (!entities.TryGetValue(id, out var actor) || actor.Health == null ||
                !actor.Object.Host || !actor.Object.Client || !actor.Object.Client.activeSelf) continue;
            var body = actor.Object.Host.transform;
            if (!body.parent) continue;
            var source = body.parent.gameObject;
            if (entities.Values.Any(e => e.TargetFsm == "summon" && e.Object.Host == source &&
                    e.Object.Client && !e.Object.Client.activeSelf))
                body.SetParent(null, true);
        }
    }

    internal void FinishBootstrap() {
        if (!_resumeAfterBootstrap) return;
        _resumeAfterBootstrap = false;
        _mirroring = false;
        Restore(_progress, true);
    }

    internal void Receive(EncounterProgress progress) {
        if (_progress != null && progress.Revision <= _progress.Revision) return;
        _progress = progress;
        if (_guard != null && progress.Activated) {
            _activated.Value = true;
            if (progress.State == "End" && _battle.ActiveStateName == "Start") {
                // Only the two native opening messages follow this wait.
                _mirroring = false;
                _battle.Fsm.Event("SHINY PICKED UP");
            }
            return;
        }
        if (NeedsRestore(progress)) Restore(progress, false);
    }

    internal void Restart(EncounterProgress progress, Dictionary<ushort, Entity> entities, OrdinaryTargets targets, bool host) {
        _ready = false;
        _sharedBroadcast = _boundaryClosed = false;
        _localEntered = _started = _startedFromPeer = false;
        _mirroring = _resumeAfterBootstrap = false;
        // The retry bootstrap can outrun the final death notification. A
        // failed body's last pose cannot start or target the next attempt.
        foreach (var peer in _admitted) _failedVisits[peer.Key] = peer.Value;
        _admitted.Clear();
        if (_resumedWait != null) {
            _resumedWait.time = _authoredWait;
            _resumedWait = null;
        }
        _progress = progress;
        foreach (var shot in _shots.ToArray()) {
            if (!shot || !shot.activeInHierarchy) continue;
            var instance = shot.GetInstanceID();
            shot.Recycle();
            Logger.Info($"[Arena] retired effect={instance} active={shot && shot.activeInHierarchy} retry={progress.RetryLease}");
        }
        _shots.Clear();
        foreach (var box in _boundaries) box.enabled = false;
        foreach (var gate in _gates.Keys)
            if (gate.FsmVariables.FindFsmBool("Start Closed")?.Value != true) gate.SendEvent("BG OPEN");
        RestoreOutsideCamera();
        var retired = new HashSet<ushort>(progress.Retired);
        retired.UnionWith(_spawned);
        _spawned.Clear();
        foreach (var entity in entities.Values)
            if (entity.Object.Host && entity.Object.Host.TryGetComponent<HealthManager>(out var hp) &&
                Component.HealthManagerComponent.IsEncounterRelease(hp)) retired.Add(entity.Id);
        Retry.Rebuild(retired, entities, targets, host);
        _actors.Clear();
        _actors.UnionWith(Retry.WaveActors);
        if (_guard != null) _guard.Value = _actors.Single().gameObject;
        _remaining.Value = 0;
        _activated.Value = false;
        _battle.Fsm.SetState(_battle.Fsm.StartState);
        Logger.Info($"[Arena] native retry lease={progress.RetryLease} state={_battle.ActiveStateName} members={Retry.WaveIds.Count}");
    }

    private void Restore(EncounterProgress progress, bool resume) {
        var state = _battle.Fsm.GetState(progress.State);
        if (state == null) return;
        _started = true;
        _startedFromPeer = !_localEntered;
        _remaining.Value = progress.Remaining;
        _activated.Value = progress.Activated;
        if (resume || _battle.Fsm.ActiveState != state) {
            var authored = state.Actions;
            // SetState registers its active actions on entry. Replay no spawn, counter reset, or reward.
            // An inactive paired guard can remain a child on the mirror. Only the
            // simulator decides GameObjectHasChildren. Replay the native exit and
            // camera release on every witness after the committed Open.
            state.Actions = state.Name == _terminal && (_terminal == "Open" || _guard != null) ? authored :
                resume ? authored.Where(a => a is IntCompare or Wait or RandomWait or GameObjectHasChildren).ToArray() :
                Array.Empty<FsmStateAction>();
            var wait = state.Actions.OfType<Wait>().FirstOrDefault();
            if (wait != null) {
                _resumedWait = wait;
                _authoredWait = wait.time;
                wait.time = Mathf.Max(.001f, progress.WaitRemaining);
            }
            try {
                _battle.Fsm.SetState(state.Name);
            } finally {
                state.Actions = authored;
            }
        }
        if (state.Name == _terminal) {
            if (_terminal == "End" && _guard == null) {
                // The native clear releases even initially locked exits for the whole room.
                // Only a failed attempt restores the authored entrance/exit distinction.
                foreach (var gate in _gates.Keys) gate.SendEvent("BG OPEN");
                if (_localEntered) RestoreOutsideCamera();
            }
            _boundaryClosed = false;
        } else if (!_localEntered) {
            CloseBoundary();
        }
        Logger.Info($"[Seamless Phase1] encounter restore state={state.Name} remaining={_remaining.Value} rev={progress.Revision} resume={resume}");
    }

    internal void Update(IEnumerable<ClientPlayerData> players, bool host, ClientUpdateManager updates) {
        var hero = HeroController.instance;
        if (!hero || !_battle) return;
        if (_resumedWait != null && _resumedWait.State != _battle.Fsm.ActiveState) {
            _resumedWait.time = _authoredWait;
            _resumedWait = null;
        }
        if (host && _ready && (_started || Open) &&
            (_guard == null || !_activated.Value && _battle.ActiveStateName == "Start")) {
            var state = _battle.Fsm.ActiveState;
            var wait = state.Actions.OfType<Wait>().FirstOrDefault();
            var complete = _activated.Value && (_terminal != "Open" || Open);
            var waitRemaining = wait == null ? 0f : Mathf.Max(0f, wait.time.Value - state.StateTime);
            if (_progress == null || _progress.State != state.Name || _progress.Remaining != _remaining.Value ||
                _progress.Activated != complete || waitRemaining + .1f < _progress.WaitRemaining) {
                _progress = new EncounterProgress {
                    Room = updates.Room, Revision = checked((_progress?.Revision ?? 0) + 1), State = state.Name,
                    Remaining = _remaining.Value, Activated = complete,
                    WaitRemaining = waitRemaining, RetryLease = _progress?.RetryLease ?? 0,
                    Members = Retry.WaveIds.ToArray()
                };
                updates.AddRoomCommand(_progress);
            }
        }
        if (_guard != null && _started && _introduction && _introduction.activeSelf) _introduction.SetActive(false);
        if (!_localEntered && !hero.cState.dead && Overlaps(hero.GetComponent<Collider2D>())) {
            _localEntered = true;
            if (_startedFromPeer && !Open) {
                foreach (var camera in _cameras) camera.Entry.OnEnter();
                foreach (var gate in _gates.Keys) gate.Fsm.Event(FsmEventTarget.Self, _close.sendEvent.Value);
            }
        }
        if (_ready && _localEntered && !_activated.Value && !hero.cState.dead) updates.AdmitToArena();
        foreach (var player in players) {
            if (Participates(player) || _failedVisits.TryGetValue(player.Id, out var failed) &&
                failed == player.RoomVisit) continue;
            if (Overlaps(player.LiveBody)) _admitted[player.Id] = player.RoomVisit;
        }
        if (_ready && !_mirroring && !_started && (_localEntered || _admitted.Count != 0) && _battle.Fsm.ActiveState == _entry.State) {
            _startedFromPeer = !_localEntered;
            _battle.Fsm.Event(_entry.sendEvent);
        }
        for (var i = 0; i < _boundaries.Count; i++) {
            var box = _boundaries[i];
            box.enabled = _boundaryClosed && !box.transform.parent.GetComponent<BoxCollider2D>().enabled;
        }
    }

    private bool Overlaps(Collider2D body) {
        if (!body || !body.isActiveAndEnabled) return false;
        if (_started && _combatArea != null) return _combatArea.Contains(body);
        foreach (var region in _regions)
            if (region.isActiveAndEnabled && region.Distance(body).isOverlapped) return true;
        return false;
    }

    internal void SendClose(On.HutongGames.PlayMaker.Actions.SendEventByName.orig_OnEnter orig, SendEventByName action) {
        if (action == _close) _started = true;
        if (!_startedFromPeer || _localEntered || action != _close) {
            orig(action);
            return;
        }
        // Leave the native broadcast intact for pooled actors and other shared recipients.
        _sharedBroadcast = true;
        try {
            orig(action);
        } finally {
            _sharedBroadcast = false;
        }
        CloseBoundary();
    }

    private void CloseBoundary() {
        _boundaryClosed = true;
        if (_boundaries.Count != 0) return;
        foreach (var gate in _gates.Values) {
            // Authored-size enemy blocker adapted from HKMultiplayerMOD FsmStateSync.AddEnemyBlocker (MIT).
            var obj = new GameObject("Encounter boundary") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            obj.transform.SetParent(gate.transform, false);
            var box = obj.AddComponent<BoxCollider2D>();
            box.size = gate.size;
            box.offset = gate.offset;
            box.sharedMaterial = gate.sharedMaterial;
            var mask = LayerMask.GetMask("Enemies", "Terrain Detector", "Enemy Attack", "Projectiles")
                & Physics2D.GetLayerCollisionMask(gate.gameObject.layer);
            box.includeLayers = mask;
            box.excludeLayers = ~mask;
            _boundaries.Add(box);
        }
    }

    internal bool DeferGate(HutongGames.PlayMaker.Fsm fsm, FsmEvent evt) {
        if (fsm == _battle.Fsm && _guard != null && evt.Name == "SHINY PICKED UP")
            return _progress?.State != "End";
        if (fsm == _battle.Fsm && (_mirroring || !_ready && evt == _entry.sendEvent)) return true;
        if (_boundaryClosed && evt.Name == "BG OPEN" && _gates.Keys.Any(gate => gate.Fsm == fsm)) {
            _boundaryClosed = false;
        }
        return _sharedBroadcast && evt.Name == _close.sendEvent.Value && _gates.Keys.Any(gate => gate.Fsm == fsm);
    }

    internal bool DeferCamera(ActivateGameObject action) {
        if (!_startedFromPeer || _localEntered || action.State != _close.State) return false;
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (!target || !target.TryGetComponent<CameraLockArea>(out _)) return false;
        return true;
    }

    internal void Dispose() {
        Retry.Dispose();
        foreach (var box in _boundaries) {
            if (box) Object.Destroy(box.gameObject);
        }
    }
}
