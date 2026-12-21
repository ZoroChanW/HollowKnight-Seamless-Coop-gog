using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Game.Client.Save;
using Hkmp.Game.Server.Save;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    private void SetTroupeField(string name, byte[] value) {
        var index = SaveDataMapping.Instance.PlayerDataIndices[name];
        ServerSaveData.GlobalSaveData[index] = value;
        foreach (var peer in _playerData.Values)
            _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(index, value);
    }

    private void RecordGrimmAudience(ChallengeParticipants roster) {
        var index = SaveDataMapping.Instance.PersistentBoolIndices[SaveDataMapping.GrimmAudience];
        RecordAudience(BossRoster.Tent, roster, index);
    }

    // Use the same membership boundary as the free Nail Arts. A new arrival
    // is never inferred from an already advanced charm level.
    private void GiveGrimmchild() {
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        foreach (var member in CampaignMemberKeys()) {
            if (!ServerSaveData.PlayerSaveData.TryGetValue(member, out var data))
                ServerSaveData.PlayerSaveData[member] = data = new Dictionary<ushort, byte[]>();
            if (ServerSaveData.IsSet(data, fields[GrimmchildGift.GotCharm])) continue;
            foreach (var key in new[] { GrimmchildGift.GotCharm, "hasCharm", "newCharm_40" }) {
                data[fields[key]] = [1];
            }
            foreach (var peer in _playerData.Values.Where(p => p.AuthKey == member)) {
                _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(fields[GrimmchildGift.GotCharm], [1]);
            }
        }
    }

    private void CommitTroupeOutcome(bool banishment) {
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        var flag = fields[banishment ? "destroyedNightmareLantern" : "defeatedNightmareGrimm"];
        if (!TryCommitWorldFlag(flag)) return;
        CloseTroupe(banishment);
        if (!banishment) SetTroupeField("grimmChildLevel", BitConverter.GetBytes(4));
        PublishWorldFlag(flag);
    }

    private void CloseTroupe(bool banishment) {
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        SetTroupeField("troupeInTown", [0]);
        if (!banishment) return;
        SetTroupeField("divineInTown", [0]);
        SetTroupeField("nymmInTown", [1]);
        foreach (var data in ServerSaveData.PlayerSaveData.Values) {
            if (!ServerSaveData.IsSet(data, fields[GrimmchildGift.GotCharm])) continue;
            data[fields[GrimmchildGift.GotCharm]] = [0];
            data[fields["newCharm_40"]] = [0];
            data[fields["equippedCharm_40"]] = [0];
            if (!data.TryGetValue(fields["equippedCharms"], out var saved)) continue;
            var equipped = (List<int>) EncodeUtil.DecodeSaveDataValue("equippedCharms", saved);
            if (!equipped.Remove(40)) continue;
            data[fields["equippedCharms"]] = EncodeUtil.EncodeSaveDataValue(equipped);
            var used = fields["charmSlotsFilled"];
            if (data.TryGetValue(used, out var cost))
                data[used] = BitConverter.GetBytes(System.Math.Max(0, BitConverter.ToInt32(cost, 0) - 2));
        }
    }

    private bool HandleTroupe(ServerPlayerData writer, string key, byte[] value) {
        if (key is not (GrimmchildGift.Flames or "flamesCollected" or "gotBrummsFlame" or "metGrimm" or
            "grimmChildLevel" or "defeatedNightmareGrimm" or "troupeInTown" or "destroyedNightmareLantern" or
            GrimmchildGift.GotCharm or "nightmareLanternLit" or "nightmareLanternAppeared" or "brummBrokeBrazier" or
            "nymmInTown"))
            return false;
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        var world = ServerSaveData.GlobalSaveData;
        bool Has(string flag) => ServerSaveData.IsSet(world, fields[flag]);
        bool Visited(string scene) => writer.CurrentScene == scene || writer.OccupiedRoomsVisited.ContainsKey(scene);
        var banished = Has("destroyedNightmareLantern");
        var ritual = Has("defeatedNightmareGrimm");
        var level = world.TryGetValue(fields["grimmChildLevel"], out var saved) ? BitConverter.ToInt32(saved, 0) : 1;
        if (key == GrimmchildGift.GotCharm) {
            if (banished) return value is [1] ? writer.CurrentScene != "Town" : true;
            return Has("metGrimm") && value is not [1];
        }
        if (key == "destroyedNightmareLantern") {
            if (!ritual && value is [1] && Visited("Cliffs_06")) CommitTroupeOutcome(true);
            return true;
        }
        if (banished || ritual || key == "nymmInTown") return true;
        switch (key) {
            case "nightmareLanternLit":
            case "nightmareLanternAppeared":
            case "brummBrokeBrazier":
            case "troupeInTown":
                if (value is [1] && Visited("Cliffs_06")) CommitEncounterClear(fields[key]);
                return true;
            case "metGrimm":
                if (value is [1] && Visited(BossRoster.Tent) && TryCommitWorldFlag(fields[key])) {
                    GiveGrimmchild();
                    PublishWorldFlag(fields[key]);
                }
                return true;
            case "defeatedNightmareGrimm":
                if (level == 3 && value is [1] && Visited(BossRoster.Nightmare)) CommitTroupeOutcome(false);
                return true;
            case "flamesCollected":
                // Never add an unqualified client delta. The scene or Brumm is the receipt.
                return true;
        }
        var sources = world.TryGetValue(fields[GrimmchildGift.Flames], out var list)
            ? (List<string>) EncodeUtil.DecodeSaveDataValue(GrimmchildGift.Flames, list) : new List<string>();
        if (key == GrimmchildGift.Flames) {
            var additions = (List<string>) EncodeUtil.DecodeSaveDataValue(key, value);
            foreach (var source in additions)
                if (GrimmchildGift.Source(level, source) && Visited(source) && !sources.Contains(source))
                    sources.Add(source);
            SetTroupeField(key, EncodeUtil.EncodeSaveDataValue(sources));
        } else if (key == "gotBrummsFlame") {
            if (value is not [1] || level != 3 || !Visited("Room_spider_small") || !TryCommitWorldFlag(fields[key])) return true;
            SetTroupeField(key, [1]);
        } else {
            if (value.Length != sizeof(int) || !Visited(BossRoster.Tent) || level is not (1 or 2) ||
                BitConverter.ToInt32(value, 0) != level + 1 ||
                GrimmchildGift.CheckFlames(level, sources, false) != GrimmchildGift.Required) return true;
            level++;
            SetTroupeField(key, value);
        }
        SetTroupeField("flamesCollected", BitConverter.GetBytes(
            GrimmchildGift.CheckFlames(level, sources, Has("gotBrummsFlame"))));
        OnWorldChanged();
        return true;
    }
}
