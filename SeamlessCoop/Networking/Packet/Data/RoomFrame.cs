using System.Collections.Generic;

namespace Hkmp.Networking.Packet.Data;

// Adapted from HKMultiplayerMOD 999e9563 RoomFrame.Entry/State and bounds checks
// (Yesid Robayo, MIT). Optional session view on the existing reliable v25 channel.
// Never an acquisition or campaign record. Peer zero is valid in HKMP.
internal sealed class RoomFrame {
    internal const ushort Index = ushort.MaxValue - 9;
    internal const int MaxMembers = 64;
    internal const int MaxActors = 64;
    internal static readonly string[] Flags = {
        "zoteRescuedBuzzer", "zoteDead", "gladeDoorOpened", "xunFlowerGiven", "lurienDefeated",
        "hegemolDefeated", "monomonDefeated", "openedBlackEggDoor", "crossroadsInfected", "destroyedNightmareLantern"
    };

    internal uint Sequence;
    internal RoomStamp Room;
    internal uint Membership;
    internal ushort Self;
    internal ushort Committed;
    internal readonly Dictionary<ushort, bool> Ready = new();
    internal readonly List<ushort> Alive = new();

    internal static byte[] Request(RoomStamp room, uint sequence, byte change) {
        var packet = new Packet();
        room.Write(packet);
        packet.Write(sequence);
        packet.Write(change); // 0 = sample, 1 = ready, 2 = not ready
        return packet.ToArray();
    }

    internal static bool TryRequest(byte[] bytes, RoomStamp room, out uint sequence, out byte change) {
        sequence = 0;
        change = 0;
        if (bytes.Length != 17 || room.Lease == 0) return false;
        var packet = new Packet(bytes);
        if (RoomStamp.Read(packet) != room) return false;
        sequence = packet.ReadUInt();
        change = packet.ReadByte();
        return sequence > 0 && change <= 2;
    }

    internal byte[] Bytes() {
        var packet = new Packet();
        Room.Write(packet);
        packet.Write(Sequence);
        packet.Write(Membership);
        packet.Write(Self);
        packet.Write(Committed);
        packet.Write((byte) Ready.Count);
        foreach (var member in Ready) {
            packet.Write(member.Key);
            packet.Write(member.Value);
        }
        packet.Write((byte) Alive.Count);
        foreach (var id in Alive) packet.Write(id);
        return packet.ToArray();
    }

    internal static RoomFrame Read(byte[] bytes) {
        if (bytes.Length < 26 || bytes.Length > 26 + 3 * MaxMembers + 2 * MaxActors) return null;
        var reader = new Packet(bytes);
        var view = new RoomFrame {
            Room = RoomStamp.Read(reader), Sequence = reader.ReadUInt(), Membership = reader.ReadUInt(),
            Self = reader.ReadUShort(), Committed = reader.ReadUShort()
        };
        var count = reader.ReadByte();
        if (view.Sequence == 0 || view.Room.Lease == 0 || count > MaxMembers || reader.Remaining < 3 * count + 1) return null;
        for (var i = 0; i < count; i++) {
            var id = reader.ReadUShort();
            var ready = reader.ReadByte();
            if (ready > 1 || !view.Ready.TryAdd(id, ready == 1)) return null;
        }
        if (!view.Ready.ContainsKey(view.Self)) return null;
        var actors = reader.ReadByte();
        if (actors > MaxActors || reader.Remaining != actors * 2) return null;
        for (var i = 0; i < actors; i++) view.Alive.Add(reader.ReadUShort());
        return view;
    }
}
