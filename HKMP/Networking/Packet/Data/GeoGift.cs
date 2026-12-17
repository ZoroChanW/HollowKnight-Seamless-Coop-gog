using System;
using System.Collections.Generic;
using Hkmp.Game.Client.Save;

namespace Hkmp.Networking.Packet.Data;

// A login-scoped offer on the same reliable v25 save channel as KeyPayments.
// Only the signed request number is durable. Negative means refused.
internal readonly record struct GeoGift(ulong Login, int Request, ushort Target, int Amount, int Wallet) {
    internal const ushort Index = ushort.MaxValue - 3;
    internal const int Limit = 9999999;
    internal static ushort ReceiptIndex;

    internal static void Register(SaveDataMapping map, ref ushort index) {
        ReceiptIndex = index++;
        var key = new PersistentItemKey { SceneName = "SeamlessCampaign", Id = "GeoGiftReceipt" };
        map.PersistentIntIndices.Add(key, ReceiptIndex);
        map.PersistentIntVarProperties.Add(key, new SaveDataMapping.VarProperties { SyncType = SaveDataMapping.SyncType.Player });
    }

    internal static int Receipt(Dictionary<ushort, byte[]> record) =>
        record.TryGetValue(ReceiptIndex, out var bytes) ? BitConverter.ToInt32(bytes, 0) : 0;

    internal byte[] Bytes() {
        var packet = new Packet();
        packet.Write(Login);
        packet.Write(Request);
        packet.Write(Target);
        packet.Write(Amount);
        packet.Write(Wallet);
        return packet.ToArray();
    }

    internal static GeoGift Read(byte[] bytes) {
        if (bytes.Length != 22) return default;
        var p = new Packet(bytes);
        return new GeoGift(p.ReadULong(), p.ReadInt(), p.ReadUShort(), p.ReadInt(), p.ReadInt());
    }

    internal bool CanPay(int sender, int recipient, int net) =>
        Amount > 0 && Amount <= sender && recipient >= 0 && recipient <= Limit - Amount &&
        (long)Wallet + net == sender;
}

// Cumulative delivery tolerates reordered, lost and duplicated acknowledgements.
internal readonly record struct GiftBalance(ulong Login, uint Revision, int Receipt, int Net) {
    internal byte[] Bytes() {
        var p = new Packet();
        p.Write(Login);
        p.Write(Revision);
        p.Write(Receipt);
        p.Write(Net);
        return p.ToArray();
    }

    internal static GiftBalance Read(byte[] bytes) {
        if (bytes.Length != 20) return default;
        var p = new Packet(bytes);
        return new GiftBalance(p.ReadULong(), p.ReadUInt(), p.ReadInt(), p.ReadInt());
    }
}
