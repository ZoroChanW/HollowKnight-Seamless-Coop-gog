using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Game.Client.Save;
using Hkmp.Game.Server.Save;
using Hkmp.Networking.Packet.Data;
using static Hkmp.Networking.Packet.Data.StoryBallot;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    // Adapted from HKMultiplayerMOD SharedCutscenes.CheckVotes (MIT, Yesid
    // Robayo). The electorate is the connected campaign, never just witnesses.
    // All handlers run under the existing room lock. No vote survives a login.
    private StoryBallot _decision;
    private uint _nextDecision;
    private HashSet<ushort> _nightmareEntries;

    private void SendDecision(ServerPlayerData peer, StoryBallot ballot) =>
        _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(StoryBallot.Index, ballot.Bytes(peer.Gifts.Login));

    private void PublishDecision(Outcome result) {
        if (_decision == null) return;
        _decision.Result = result;
        foreach (var id in _decision.Votes.Keys)
            if (_playerData.TryGetValue(id, out var peer)) SendDecision(peer, _decision);
        if (result != Outcome.Open) _decision = null;
    }

    private bool CanPropose(ServerPlayerData actor, Choice branch) {
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        var world = ServerSaveData.GlobalSaveData;
        bool Has(string flag) => ServerSaveData.IsSet(world, fields[flag]);
        bool Stage(string key, int value) => world.TryGetValue(fields[key], out var data) &&
            data.Length == sizeof(int) && BitConverter.ToInt32(data, 0) == value;
        if (!ServerSaveData.PlayerSaveData.TryGetValue(actor.AuthKey, out var owner)) return false;
        bool Owns(string key) => ServerSaveData.IsSet(owner, fields[key]);
        if (branch == Choice.Flower)
            return actor.CurrentScene == "GG_Waterways" && !Has("givenGodseekerFlower") &&
                Owns("hasXunFlower") && !Owns("xunFlowerBroken");
        if (Has("destroyedNightmareLantern") || Has("defeatedNightmareGrimm") || !Stage("grimmChildLevel", 3))
            return false;
        return branch switch {
            Choice.Ritual => actor.CurrentScene == BossRoster.Tent && Stage("flamesCollected", GrimmchildGift.Required) &&
                Owns(GrimmchildGift.GotCharm) && Owns("equippedCharm_40") && Owns("hasDreamNail"),
            Choice.Banish => actor.CurrentScene == "Cliffs_06" && Has("brummBrokeBrazier") &&
                _nightmareEntries is not { Count: > 0 },
            _ => false
        };
    }

    private void OnStoryChoice(ServerPlayerData writer, byte[] data) {
        var login = writer.Gifts.Login;
        if (!writer.CooperativeChallenges || login == 0 || data == null) return;
        if (data.Length == 12 && writer.CurrentScene == BossRoster.Tent &&
            BitConverter.ToUInt64(data, 0) == login && writer.LastStoryRequest == BitConverter.ToUInt32(data, 8)) {
            _nightmareEntries?.Remove(writer.Id);
            return;
        }
        if (data.Length == 21) {
            var branch = (Choice) data[0];
            var request = BitConverter.ToUInt32(data, 17);
            if (branch is < Choice.Ritual or > Choice.Flower || request <= writer.LastStoryRequest ||
                BitConverter.ToUInt64(data, 1) != login) return;
            writer.LastStoryRequest = request;
            var ballot = new StoryBallot { Id = checked(++_nextDecision), Request = request,
                Initiator = writer.Id, Branch = branch };
            if (_decision != null || !Finale.MatchesVisit(data.Take(17).ToArray(), login, writer.Room) ||
                !CanPropose(writer, branch) ||
                _playerData.Values.Any(p => !p.CooperativeChallenges || p.PendingAdmission)) {
                ballot.Result = Outcome.Unavailable;
                ballot.Votes.Add(writer.Id, false);
                SendDecision(writer, ballot);
                return;
            }

            // Admission to an already approved live attempt never reopens
            // the choice in the middle of another Knight's fight.
            if (branch == Choice.Ritual && _nightmareEntries is { Count: > 0 }) {
                _nightmareEntries.Add(writer.Id);
                ballot.Result = Outcome.Join;
                ballot.Votes.Add(writer.Id, false);
                SendDecision(writer, ballot);
                return;
            }

            _decision = ballot;
            foreach (var id in _playerData.Keys.OrderBy(id => id)) ballot.Votes.Add(id, false);
            PublishDecision(Outcome.Open);
            return;
        }
        if (data.Length != 13 || data[12] > 1 || login != BitConverter.ToUInt64(data, 0) ||
            _decision == null || _decision.Id != BitConverter.ToUInt32(data, 8) ||
            !_decision.Votes.TryGetValue(writer.Id, out var voted)) return;
        if (data[12] == 0 || _decision.Votes.Count != _playerData.Count ||
            !_playerData.TryGetValue(_decision.Initiator, out var actor) || !CanPropose(actor, _decision.Branch)) {
            PublishDecision(Outcome.Rejected);
            return;
        }
        if (voted) return;
        _decision.Votes[writer.Id] = true;
        if (_decision.Votes.Values.Any(v => !v)) {
            PublishDecision(Outcome.Open);
            return;
        }

        var choice = _decision.Branch;
        PublishDecision(Outcome.Approved);
        if (choice == Choice.Ritual) {
            _nightmareEntries = [actor.Id];
            return;
        }

        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        if (choice == Choice.Banish) {
            CommitTroupeOutcome(true);
        } else {
            // Only this donor gives up a flower. Do not use the grave's
            // CommitFlower, which clears all existing quest carriers.
            ServerSaveData.PlayerSaveData[actor.AuthKey][fields["hasXunFlower"]] = [0];
            CommitEncounterClear(fields["givenGodseekerFlower"]);
        }
    }
}
