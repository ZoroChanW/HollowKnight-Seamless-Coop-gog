// Adapted from HKMultiplayerMOD f982e76b (MIT, Yesid Robayo). See THIRD_PARTY.md.
using System;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Game.Client.Save;

internal sealed class ColosseumEntry {
    private const string GateName = "Colosseum Gate";
    private const string GateFsm = "Control";
    private const string ExitName = "right1";
    private const string GateOpenEvent = "GATE OPEN";
    private string _scene = string.Empty;
    private PlayMakerFSM _gate;
    private TransitionPoint _exit;
    private float _nextLookup;

    private bool _announced;

    private string _pendingArena;

    internal void Receive(byte[] signal, ulong login, RoomStamp room) {
        if (!Finale.MatchesVisit(signal, login, room) || NailEconomy.Board(signal[0]) is not { } board ||
            SceneUtil.GetCurrentSceneName() != NailEconomy.Foyer) return;
        if (_scene != NailEconomy.Foyer) Reset(NailEconomy.Foyer);
        if (!_announced) _pendingArena = board.Arena;
    }

    internal void Update(NetClient net, ulong login) {
        var scene = SceneUtil.GetCurrentSceneName();
        if (scene != _scene) Reset(scene);
        if (scene != NailEconomy.Foyer || login == 0 || net.UpdateManager.Room.Generation == 0) return;
        UpdateUnlocks();
        if (!FindObjects()) return;
        var state = _gate.ActiveStateName;
        if (_pendingArena != null && state is "Closed" or "Close") {
            // Keep the native conversation local until its requester releases input.
            var owner = GameObject.Find("Little Fool NPC");
            if (owner && FSMUtility.LocateFSM(owner, "npc_control")?.ActiveStateName == "Convo Start") return;
            OpenFor(_pendingArena);
            _pendingArena = null;
            return;
        }
        if (!_announced && state == "Open" &&
            Array.Find(NailEconomy.Trials, trial => trial.Arena == _exit.targetScene) is { } trial) {
            _announced = true;
            net.UpdateManager.SetSaveUpdate(NailEconomy.TrialDoor, Finale.Signal(login, net.UpdateManager.Room, trial.Code));
        }
    }

    private static readonly (Func<PlayerData, bool> Opened, string Board, string Event)[] Trials = {
        (pd => pd.colosseumBronzeOpened, "Bronze Trial Board", "UNLOCK BRONZE"),
        (pd => pd.colosseumSilverOpened, "Silver Trial Board", "UNLOCK SILVER"),
        (pd => pd.colosseumGoldOpened, "Gold Trial Board", "UNLOCK GOLD")
    };

    private const string UnlockFsm = "Unlock Anim";

    private readonly bool[] _trialOpened = new bool[Trials.Length];
    private bool _trialsRead;

    private void UpdateUnlocks() {
        var pd = PlayerData.instance;
        if (pd == null) {
            return;
        }

        for (var i = 0; i < Trials.Length; i++) {
            var opened = Trials[i].Opened(pd);
            if (_trialsRead && opened && !_trialOpened[i]) {
                var board = GameObject.Find(Trials[i].Board);
                var unlock = board != null ? FSMUtility.LocateFSM(board, UnlockFsm) : null;
                if (unlock != null && unlock.ActiveStateName == "Idle") {
                    unlock.SendEvent(Trials[i].Event);
                }
            }

            _trialOpened[i] = opened;
        }

        _trialsRead = true;
    }

    internal void Reset(string scene = "") {
        _trialsRead = false;
        _scene = scene;
        _gate = null;
        _exit = null;
        _announced = false;
        _pendingArena = null;
        _nextLookup = 0f;
    }

    private bool FindObjects() {
        if (_gate != null && _exit != null) {
            return true;
        }

        if (Time.unscaledTime < _nextLookup) {
            return false;
        }

        _nextLookup = Time.unscaledTime + 1f;
        var gate = GameObject.Find(GateName);
        _gate = gate != null ? FSMUtility.LocateFSM(gate, GateFsm) : null;
        var exit = GameObject.Find(ExitName);
        _exit = exit != null ? exit.GetComponent<TransitionPoint>() : null;
        return _gate != null && _exit != null;
    }

    private void OpenFor(string arena) {
        _announced = true;
        _exit.SetTargetScene(arena);
        PlayMakerFSM.BroadcastEvent(GateOpenEvent);
    }
}
