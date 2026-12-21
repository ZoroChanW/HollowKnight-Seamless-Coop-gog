using System;
using Hkmp.Game.Client.Save;
using Hkmp.Game.Server.Save;
using Hkmp.Logging;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    // Same native integer as T54. A confirmed encounter can finish before
    // the local zero-HP FSM write arrives. Never issue Essence at this step.
    private void CommitWarriorDefeat(ushort index) {
        var world = ServerSaveData.GlobalSaveData;
        if (world.TryGetValue(index, out var data) && BitConverter.ToInt32(data, 0) != 0) return;
        var defeated = BitConverter.GetBytes(1);
        world[index] = defeated;
        OnWorldChanged();
        foreach (var peer in _playerData.Values) _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(index, defeated);
    }

    // OnSaveUpdate holds the same room lock as campaign snapshots and member admission.
    // Only a live 1 -> 2 transition captures membership. Old world state is never a grant.
    private bool HandleAbsorption(ServerPlayerData writer, SaveUpdate update, WarriorEssence warrior) {
        var world = ServerSaveData.GlobalSaveData;
        var index = update.SaveDataIndex;
        if (update.Value.Length != sizeof(int)) return true;
        var prior = world.TryGetValue(index, out var old) ? BitConverter.ToInt32(old, 0) : 0;
        var next = BitConverter.ToInt32(update.Value, 0);
        if (prior >= WarriorEssence.Absorbed || next <= prior) return true;
        if (!writer.WarriorRewards || next == 1) return false; // Original scene-host defeat path.
        if (prior != 1 || next != WarriorEssence.Absorbed ||
            !Array.Exists(warrior.Scenes, scene => scene == writer.CurrentScene ||
                writer.OccupiedRoomsVisited.ContainsKey(scene))) return true;

        CommitEssenceSource(update, warrior.Bit);
        return true;
    }

    private int DreamWins(string name) =>
        ServerSaveData.GlobalSaveData.TryGetValue(SaveDataMapping.Instance.PlayerDataIndices[name], out var wins)
            ? BitConverter.ToInt32(wins, 0) : 0;

    // The Defender's counter advances before the outro. Only the later
    // Wake up? branch closes his entrance. The Prince closes on the tenth
    // increment itself. Never infer membership from a loaded world flag.
    private bool HandleDreamClosure(ServerPlayerData writer, string name, SaveUpdate update) {
        var defender = name == "dungDefenderAwoken";
        var wake = defender ? DreamWake.Defender : DreamWake.Prince;
        if (writer.CurrentScene != wake.Battle &&
            !(writer.CurrentScene == wake.Room && writer.OccupiedRoomsVisited.ContainsKey(wake.Battle))) return true;

        if (defender) {
            if (update.Value is not [1] || ServerSaveData.IsSet(ServerSaveData.GlobalSaveData, update.SaveDataIndex) ||
                DreamWins("whiteDefenderDefeats") < 5) return true;
        } else {
            var wins = DreamWins(name);
            if (update.Value.Length != sizeof(int) || BitConverter.ToInt32(update.Value, 0) != 1 || wins >= 10)
                return true;
            if (wins < 9) return false; // Normal scene-authority additive update.
            update.Value = BitConverter.GetBytes(10);
        }
        CommitEssenceSource(update, wake.Reservation, wake);
        return true;
    }

    private void CommitEssenceSource(SaveUpdate update, int bit, DreamWake wake = null) {
        var index = update.SaveDataIndex;
        ServerSaveData.GlobalSaveData[index] = update.Value;
        var members = CampaignMemberKeys();
        foreach (var member in members) {
            var record = CampaignMember(member);
            if (wake != null && (DreamWake.Claims(record) & wake.Bit) != 0) continue;
            record[WarriorEssence.ReceiptIndex] = BitConverter.GetBytes(WarriorEssence.Receipt(record) | bit);
        }
        OnWorldChanged();
        foreach (var peer in _playerData.Values) {
            var send = _netServer.GetUpdateManagerForClient(peer.Id);
            send?.SetSaveUpdate(index, update.Value);
            if (peer.WarriorRewards && !peer.PendingAdmission &&
                CampaignMember(peer.AuthKey).TryGetValue(WarriorEssence.ReceiptIndex, out var receipt))
                send?.SetSaveUpdate(WarriorEssence.ReceiptIndex, receipt);
        }
        Logger.Info($"[T54] committed Essence source index={index} members={members.Length}");
    }

    // An earlier native wake remains a personal claim in the return room.
    // After closure only a captured member reservation can open a new claim.
    private bool CanClaimWake(ServerPlayerData peer, DreamWake wake, int receipt) {
        if ((receipt & wake.Reservation) != 0) return true;
        if (peer.CurrentScene != wake.Room && !peer.OccupiedRoomsVisited.ContainsKey(wake.Room)) return false;
        return wake == DreamWake.Prince ? DreamWins("greyPrinceDefeats") is > 0 and < 10 :
            DreamWins("whiteDefenderDefeats") > 0 && !ServerSaveData.IsSet(ServerSaveData.GlobalSaveData,
                SaveDataMapping.Instance.PlayerDataIndices["dungDefenderAwoken"]);
    }

    private void SettleEssence(ServerPlayerData peer, EssenceUpdate update) {
        if (update.Login == 0 || update.Login != peer.Gifts.Login || update.Sequence <= peer.EssenceSequence ||
            update.Balance < 0) return;
        var record = CampaignMember(peer.AuthKey);
        var receipt = WarriorEssence.Receipt(record);
        var claimed = (byte)(receipt >> 8);
        if ((update.Claimed & ~receipt) != 0 || (claimed & ~update.Claimed) != 0) return;

        var paid = DreamWake.Claims(record);
        if ((update.Wakes & ~(DreamWake.Defender.Bit | DreamWake.Prince.Bit)) != 0 ||
            (paid & ~update.Wakes) != 0) return;
        var added = update.Wakes & ~paid;
        foreach (var wake in DreamWake.Both)
            if ((added & wake.Bit) != 0 && !CanClaimWake(peer, wake, receipt)) return;

        peer.EssenceSequence = update.Sequence;
        foreach (var wake in DreamWake.Both)
            if ((added & wake.Bit) != 0) WritePersonal(peer.AuthKey, wake.Claim, true);
        WritePersonal(peer.AuthKey, WarriorEssence.Balance, update.Balance);
        if (claimed != update.Claimed) {
            record[WarriorEssence.ReceiptIndex] = BitConverter.GetBytes(receipt | update.Claimed << 8);
            Logger.Info($"[T54] peer={peer.Id} claimed={update.Claimed} essence={update.Balance}");
        }
        OnWorldChanged();
    }
}
