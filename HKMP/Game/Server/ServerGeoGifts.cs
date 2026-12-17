using System;
using Hkmp.Logging;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    // PartyActions.OnGift / SendGeo (MIT, Yesid Robayo). Resolve the live route under
    // the same lock as disconnect, ShadeChange, key payments and campaign snapshots.
    private void SettleGift(ServerPlayerData sender, GeoGift gift) {
        var state = sender.Gifts;
        if (state.Login == 0 || gift.Login != state.Login || gift.Request <= 0) return;
        var last = System.Math.Abs(state.Receipt);
        if (gift.Request <= last) {
            SendGiftBalance(sender);
            return;
        }
        if (gift.Request != last + 1) return;

        var record = CampaignMember(sender.AuthKey);
        if (GeoGift.Receipt(record) != state.Receipt) return;
        var from = ReadPersonalInt(sender.AuthKey, "geo");
        var accepted = _playerData.TryGetValue(gift.Target, out var target) && !target.PendingAdmission && target.Gifts.Login != 0 &&
            target.AuthKey != sender.AuthKey && target.Id != sender.Id &&
            target.Room.Visit != 0 && sender.Room.Visit != 0 &&
            gift.CanPay(from, ReadPersonalInt(target.AuthKey, "geo"), state.Net);
        if (accepted) {
            var to = ReadPersonalInt(target.AuthKey, "geo");
            WritePersonal(sender.AuthKey, "geo", from - gift.Amount);
            WritePersonal(target.AuthKey, "geo", to + gift.Amount);
            target.Gifts = target.Gifts with { Revision = target.Gifts.Revision + 1, Net = target.Gifts.Net + gift.Amount };
        }
        var receipt = accepted ? gift.Request : -gift.Request;
        record[GeoGift.ReceiptIndex] = BitConverter.GetBytes(receipt);
        sender.Gifts = new GiftBalance(state.Login, state.Revision + 1, receipt, state.Net - (accepted ? gift.Amount : 0));
        OnWorldChanged();
        Logger.Info($"[M16] sender={sender.Id} target={gift.Target} amount={gift.Amount} receipt={receipt} balance={ReadPersonalInt(sender.AuthKey, "geo")}");
        SendGiftBalance(sender);
        if (accepted) SendGiftBalance(target);
    }

    private void SendGiftBalance(ServerPlayerData peer) =>
        _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(GeoGift.Index, peer.Gifts.Bytes());
}
