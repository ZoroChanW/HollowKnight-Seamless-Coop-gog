using System;
using System.Collections.Generic;
using Hkmp.Game.Client.Save;

namespace Hkmp.Networking.Packet.Data;

// Door flag/key pairs adapted from HKMultiplayerMOD KeyDoors.DoorFlags (MIT).
// Bit positions are persisted personal payment receipts. Append new entries.
internal sealed record PaidDoor(string Flag, string Scene, byte Bit, byte Unique) {
    internal static readonly PaidDoor[] All = {
        new("jijiDoorUnlocked", "Town", 1, 0), new("godseekerUnlocked", "GG_Waterways", 2, 0),
        new("openedWaterwaysManhole", "Ruins1_05b", 4, 0), new("bathHouseOpened", "Ruins2_04", 8, 0),
        new("openedCityGate", "Fungus2_21", 16, 1), new("openedMageDoor_v2", "Ruins1_31", 32, 2),
        new("openedLoveDoor", "Ruins2_11_b", 64, 4)
    };

    internal static PaidDoor Find(string flag) => Array.Find(All, door => door.Flag == flag);
    internal static bool IsKey(string field) => field is "simpleKeys" or "hasCityKey" or "hasWhiteKey" or "usedWhiteKey" or "hasLoveKey";
}

internal readonly record struct KeyPayments(int Acquired, byte Unique, byte Paid) {
    internal const ushort UpdateIndex = ushort.MaxValue - 1;
    internal const ushort ReplyIndex = ushort.MaxValue - 2;
    internal static ushort PaidIndex, UniqueIndex;
    // Acquired is the lifetime simple-key count since adoption. The native balance
    // may be negative for an absent member, as in upstream SpendSimpleKey.
    internal int Available => Acquired - ((Paid & 1) + ((Paid >> 1) & 1) + ((Paid >> 2) & 1) + ((Paid >> 3) & 1));
    internal bool Has(PaidDoor door) => door.Unique == 0 ? Available > 0 :
        (Unique & door.Unique) != 0 && (Paid & door.Bit) == 0 && (door.Unique != 2 || (Unique & 8) == 0);
    internal static void Register(SaveDataMapping map, ref ushort index) {
        PaidIndex = index++;
        UniqueIndex = index++;
        foreach (var item in new[] { ("PaidDoors", PaidIndex), ("AcquiredDoorKeys", UniqueIndex) }) {
            var key = new PersistentItemKey { SceneName = "SeamlessCampaign", Id = item.Item1 };
            map.PersistentIntIndices.Add(key, item.Item2);
            map.PersistentIntVarProperties.Add(key, new SaveDataMapping.VarProperties { SyncType = SaveDataMapping.SyncType.Player });
        }
    }
    internal static bool IsReceipt(ushort index) => index == PaidIndex || index == UniqueIndex;

    internal byte[] Bytes() {
        var bytes = new byte[6];
        BitConverter.GetBytes(Acquired).CopyTo(bytes, 0);
        bytes[4] = Unique;
        bytes[5] = Paid;
        return bytes;
    }

    internal static bool Read(byte[] bytes, out KeyPayments keys) {
        keys = default;
        if (bytes.Length != 6 || bytes[4] > 15 || bytes[5] > 127) return false;
        keys = new KeyPayments(BitConverter.ToInt32(bytes, 0), bytes[4], bytes[5]);
        return keys.Acquired >= 0;
    }

    internal KeyPayments Merge(KeyPayments other) => new(System.Math.Max(Acquired, other.Acquired),
        (byte)(Unique | other.Unique), (byte)(Paid | other.Paid));

    internal static KeyPayments From(Dictionary<ushort, byte[]> record) {
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        bool Has(string name) => record.TryGetValue(fields[name], out var b) && b is [1];
        byte Byte(ushort index) => record.TryGetValue(index, out var b) ? b[0] : (byte)0;
        var simple = record.TryGetValue(fields["simpleKeys"], out var s) ? BitConverter.ToInt32(s, 0) : 0;
        var keys = new KeyPayments(0, (byte)(Byte(UniqueIndex) | (Has("hasCityKey") ? 1 : 0) |
            (Has("hasWhiteKey") ? 2 : 0) | (Has("hasLoveKey") ? 4 : 0) | (Has("usedWhiteKey") ? 8 : 0)), Byte(PaidIndex));
        return keys with { Acquired = simple - keys.Available };
    }

    internal void Store(Dictionary<ushort, byte[]> record) {
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        record[fields["simpleKeys"]] = BitConverter.GetBytes(Available);
        record[fields["hasCityKey"]] = [(byte)(City ? 1 : 0)];
        record[fields["hasWhiteKey"]] = [(byte)(Elegant ? 1 : 0)];
        record[fields["usedWhiteKey"]] = [(byte)(UsedElegant ? 1 : 0)];
        record[fields["hasLoveKey"]] = [(byte)(Love ? 1 : 0)];
        record[PaidIndex] = [Paid];
        record[UniqueIndex] = [Unique];
    }

    internal bool City => (Unique & 1) != 0 && (Paid & 16) == 0;
    internal bool Elegant => (Unique & 2) != 0;
    internal bool UsedElegant => (Unique & 8) != 0 || (Elegant && (Paid & 32) != 0);
    internal bool Love => (Unique & 4) != 0 && (Paid & 64) == 0;
}
