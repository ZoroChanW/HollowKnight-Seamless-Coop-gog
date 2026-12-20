using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hkmp.Game.Client.Save;
using Hkmp.Game.Server.Save;
using Hkmp.Logging;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    private Dictionary<ushort, byte[]> CampaignMember(string member) {
        if (!ServerSaveData.PlayerSaveData.TryGetValue(member, out var record))
            ServerSaveData.PlayerSaveData.Add(member, record = new Dictionary<ushort, byte[]>());
        return record;
    }

    // Called under the same room/save lock as the T44 member transaction and native save snapshot.
    private void SettleDoor(ServerPlayerData writer, PaidDoor door, ushort index, byte[] value) {
        if (value.Length != sizeof(uint) || writer.CurrentScene != door.Scene) return;
        var request = BitConverter.ToUInt32(value, 0);
        if (request <= writer.LastDoorRequest) return;
        writer.LastDoorRequest = request;
        if (ServerSaveData.IsSet(ServerSaveData.GlobalSaveData, index)) {
            _netServer.GetUpdateManagerForClient(writer.Id)?.SetSaveUpdate(index, [1]);
            return;
        }
        var online = _playerData.Values.Where(peer => !peer.PendingAdmission).ToArray();
        var missing = online.Where(peer => !ServerSaveData.PlayerSaveData.TryGetValue(peer.AuthKey, out var record) ||
                !KeyPayments.From(record).Has(door))
            .Select(peer => peer.Username).ToArray();
        if (missing.Length != 0) {
            var names = Encoding.UTF8.GetBytes(string.Join(", ", missing));
            var denial = new byte[sizeof(uint) + names.Length];
            value.CopyTo(denial, 0);
            names.CopyTo(denial, sizeof(uint));
            _netServer.GetUpdateManagerForClient(writer.Id)?.SetSaveUpdate(KeyPayments.ReplyIndex, denial);
            Logger.Info($"[M15] refused {door.Flag} request={request} missing={string.Join(",", missing)}");
            return;
        }

        foreach (var member in CampaignMemberKeys()) {
            var record = CampaignMember(member);
            var keys = KeyPayments.From(record);
            var paid = keys with { Paid = (byte)(keys.Paid | door.Bit) };
            paid.Store(record);
        }
        TryCommitWorldFlag(index);
        foreach (var peer in online) SendDoorKeys(peer);
        PublishWorldFlag(index);
        Logger.Info($"[M15] committed {door.Flag} opener={writer.Id} request={request} members={ServerSaveData.PlayerSaveData.Count}");
    }

    private void AcceptKeyAcquisition(ServerPlayerData peer, byte[] bytes) {
        if (!KeyPayments.Read(bytes, out var observed)) return;
        var record = CampaignMember(peer.AuthKey);
        var old = KeyPayments.From(record);
        // Clients report their cumulative native acquisitions. Only this server writes costs.
        var next = old.Merge(observed with { Paid = 0, Unique = (byte)(observed.Unique & 7) });
        if (old == next) return;
        next.Store(record);
        SendDoorKeys(peer);
        OnWorldChanged();
    }

    private void SendDoorKeys(ServerPlayerData peer) =>
        _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(KeyPayments.UpdateIndex,
            KeyPayments.From(CampaignMember(peer.AuthKey)).Bytes());
}
