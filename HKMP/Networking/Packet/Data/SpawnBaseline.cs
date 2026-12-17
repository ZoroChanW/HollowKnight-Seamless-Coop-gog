using System.Collections.Generic;

namespace Hkmp.Networking.Packet.Data;

internal sealed class RestCommit : IRoomData {
    public RoomStamp Room { get; set; }
    public uint Sequence { get; set; }
    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => false;
    public void WriteData(IPacket packet) { Room.Write(packet); packet.Write(Sequence); }
    public void ReadData(IPacket packet) { Room = RoomStamp.Read(packet); Sequence = packet.ReadUInt(); }
}

// Each key addresses a single authored spawn in the recipient's scene. Epoch changes
// only for spawns refreshed by a committed rest. Terminal entries suppress cold materialization.
internal readonly record struct SpawnLife(uint Epoch, bool Dead, int Hp = 0) {
    public HealthProgress? Progress { get; init; }
}

internal sealed class SpawnBaseline : IRoomData {
    public RoomStamp Room { get; set; }
    public Dictionary<ushort, SpawnLife> Lives { get; set; } = new();
    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => false;
    public void WriteData(IPacket packet) {
        Room.Write(packet);
        packet.Write(checked((ushort)Lives.Count));
        foreach (var pair in Lives) {
            packet.Write(pair.Key);
            packet.Write(pair.Value.Epoch);
            packet.Write(pair.Value.Dead);
            // Native HP is nonnegative. Its complement tags a negotiated exact wound.
            packet.Write(pair.Value.Progress.HasValue ? ~pair.Value.Hp : pair.Value.Hp);
            pair.Value.Progress?.Write(packet);
        }
    }
    public void ReadData(IPacket packet) {
        Room = RoomStamp.Read(packet);
        var count = packet.ReadUShort();
        for (var i = 0; i < count; i++) {
            var id = packet.ReadUShort();
            var epoch = packet.ReadUInt();
            var dead = packet.ReadBool();
            var hp = packet.ReadInt();
            Lives.Add(id, hp >= 0 ? new SpawnLife(epoch, dead, hp) :
                new SpawnLife(epoch, dead, ~hp) { Progress = HealthProgress.Read(packet) });
        }
    }
}
