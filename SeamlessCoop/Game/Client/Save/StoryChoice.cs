using System.Linq;
using Hkmp.Game.Client.Entity;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Ui;
using Hkmp.Util;
using HutongGames.PlayMaker;
using UnityEngine;
using static Hkmp.Networking.Packet.Data.StoryBallot;

namespace Hkmp.Game.Client.Save;

internal sealed class StoryChoice {
    private readonly NetClient _client;
    private readonly EntityManager _entities;
    private ulong _login;
    private string _username;
    private uint _request, _finished;
    private PlayMakerFSM _actor, _flowerGreeting;
    private Vector2 _position;
    private Choice _branch;
    private bool _approved, _withdrawing, _answered;
    internal StoryBallot Pending { get; private set; }

    internal StoryChoice(NetClient client, EntityManager entities) {
        _client = client;
        _entities = entities;
    }

    internal void Connect(ulong login, string username) {
        _login = login;
        _username = username;
        SessionMenu.Decisions = this;
    }

    internal void Disconnect() {
        _login = _finished = _request = 0;
        SessionMenu.Decisions = null;
        _actor = _flowerGreeting = null;
        Pending = null;
        _approved = _withdrawing = _answered = false;
    }

    private bool Owner => Pending?.Initiator == _entities.LocalPeer;
    internal bool Answered => _answered || _withdrawing;
    internal string Name(ushort id) => id == _entities.LocalPeer ? _username :
        _entities.Players.FirstOrDefault(p => p.Id == id)?.Username ?? string.Empty;

    // Keep the authoring FSM in a native safe state while everyone decides.
    // No delayed Take Control, charge, conversation or camera lock is held.
    internal bool Intercept(FsmState state) {
        if (_login == 0) return false;
        var fsm = state.Fsm.FsmComponent;
        var obj = state.Fsm.GameObject;
        if (state.Name == "Box Up" && _flowerGreeting && fsm == _flowerGreeting) {
            _flowerGreeting = null;
            fsm.SetState("Box Up 3");
            return true;
        }
        if (_approved && fsm == _actor) return false;
        Choice branch;
        string cancel;
        switch (state.Name) {
            case "Take Control" when state.Fsm.Name == "Control" && obj.name == "Dream Enter Grimm" &&
                obj.scene.name == BossRoster.Tent:
                branch = Choice.Ritual;
                cancel = "Idle";
                break;
            case "Spark 2" when state.Fsm.Name == "grimm_brazier" && obj.scene.name == "Cliffs_06":
                branch = Choice.Banish;
                cancel = "Level 2";
                break;
            case "Yes" when state.Fsm.Name == "Conversation Control" && obj.name == "Godseeker Awake" &&
                obj.scene.name == "GG_Waterways":
                branch = Choice.Flower;
                cancel = "Decline Pause";
                break;
            default: return false;
        }

        fsm.SetState(cancel);
        if (_actor || Pending != null || !_entities.IsSceneHostDetermined) return true;
        _actor = fsm;
        _branch = branch;
        _position = HeroController.instance.transform.position;
        _client.UpdateManager.SetSaveUpdate(StoryBallot.Index, Propose(_login, _entities.LocalRoom, branch, ++_request));
        return true;
    }

    internal void Receive(byte[] bytes, PlayerData previous) {
        var ballot = StoryBallot.Read(bytes, _login);
        if (ballot == null || !ballot.Votes.ContainsKey(_entities.LocalPeer)) return;
        var mine = ballot.Initiator == _entities.LocalPeer && ballot.Request == _request;
        if (ballot.Result == Outcome.Unavailable) {
            if (mine && _actor && !_approved) {
                _actor = null;
                UiManager.InternalChatBox?.AddMessage(UiManager.Label("choiceUnavailable"));
            }
            return;
        }

        if (ballot.Id <= _finished || ballot.Id < Pending?.Id) return;
        if (ballot.Result == Outcome.Open) {
            if (ballot.Id != Pending?.Id) {
                _answered = _withdrawing = false;
                if (!mine) _actor = null;
            } else if (Pending.Votes.Any(v => v.Value && (!ballot.Votes.TryGetValue(v.Key, out var yes) || !yes))) return;
            Pending = ballot;
            return;
        }

        // The approved ballot is the donor's receipt, even for the host
        // (whose ordinary personal save updates are ignored). Settle once,
        // before waiting for the NPC or input to become available again.
        if (mine && ballot.Branch == Choice.Flower && ballot.Result == Outcome.Approved) {
            PlayerData.instance.hasXunFlower = false;
            if (previous != null) previous.hasXunFlower = false;
        }
        _finished = ballot.Id;
        Pending = null;
        _answered = _withdrawing = false;
        _approved = mine && _actor && _branch == ballot.Branch && ballot.Result is Outcome.Approved or Outcome.Join;
        if (!_approved) _actor = null;
        if (ballot.Result == Outcome.Rejected)
            UiManager.InternalChatBox?.AddMessage(UiManager.Label("choiceCancelled"));
    }

    internal bool CanOpen() {
        var combat = KnightCombat.Instance;
        return _entities.IsSceneHostDetermined && (!Owner || AtSource()) &&
            !_entities.Boss.Participant(_entities.LocalPeer, _entities.LocalVisit) &&
            !(_entities.Arena is { Fighting: true } arena && arena.Participates(null)) &&
            !combat.Playing && !combat.Eliminated && combat.Countdown == 0 &&
            !KnightCombat.Harmful(HeroController.UnsafeInstance.transform.position, new Vector2(8f, 5f));
    }

    private bool AtSource() {
        var hero = HeroController.UnsafeInstance;
        return _actor && _actor.isActiveAndEnabled && hero && !hero.cState.dead &&
            _entities.LocalRoom.Visit != 0 && !global::GameManager.instance.IsInSceneTransition &&
            ((Vector2) hero.transform.position - _position).sqrMagnitude < 9f;
    }

    private bool Eligible() {
        var pd = PlayerData.instance;
        return AtSource() && (_branch switch {
            Choice.Flower => pd.hasXunFlower && !pd.xunFlowerBroken && !pd.givenGodseekerFlower,
            Choice.Ritual => pd.equippedCharm_40 && pd.hasDreamNail && pd.gotCharm_40,
            _ => pd.brummBrokeBrazier
        });
    }

    internal void Reply(bool approve) {
        if (Pending == null || _withdrawing || approve && _answered) return;
        if (Owner && !Eligible()) approve = false;
        _withdrawing = !approve;
        _answered = approve;
        _client.UpdateManager.SetSaveUpdate(StoryBallot.Index, StoryBallot.Reply(_login, Pending.Id, approve));
    }

    internal bool OwnPresentation(Choice branch) => _actor && _branch == branch;

    internal void Update(SaveChanges changes) {
        if (Owner && !Eligible()) Reply(false);
        if (!_approved) return;
        var gm = global::GameManager.instance;
        if (gm.isPaused || UIManager.instance.IsAnimatingMenus || UIManager.instance.IsFadingMenu) return;
        var present = AtSource();
        if (present && !KnightContacts.CanChallenge()) return;
        if (!present) {
            if (_branch == Choice.Ritual)
                _client.UpdateManager.SetSaveUpdate(StoryBallot.Index, WithdrawEntry(_login, _request));
            if (_branch == Choice.Flower) changes.QueueStoryPresentation("givenGodseekerFlower");
            if (_branch == Choice.Banish) changes.QueueStoryPresentation("destroyedNightmareLantern");
        } else if (_branch == Choice.Flower) {
            // Reacquire the NPC's own movement and conversation lock. The
            // original Yes/No has already closed via its Decline Pause.
            _flowerGreeting = _actor;
            KeyDoors.Enter(_actor.gameObject.LocateMyFSM("npc_control"), "Take Control");
        } else {
            KeyDoors.Enter(_actor, _branch == Choice.Ritual ? "Take Control" : "Spark 2");
        }
        _approved = false;
        _actor = null;
    }
}
