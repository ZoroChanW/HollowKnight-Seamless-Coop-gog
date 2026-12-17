namespace Hkmp.Networking.Packet.Data;

// Server session membership, independent of scene visits and simulation leases.
internal sealed class SessionPopulation : IPacketData {
    // Host plus five guests. Count admitted connections even before their first room acknowledgement.
    internal const int Capacity = 6;

    public uint Revision { get; set; }
    public int Count { get; set; }
    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => true;
    public void WriteData(IPacket packet) { packet.Write(Revision); packet.Write(Count); }
    public void ReadData(IPacket packet) { Revision = packet.ReadUInt(); Count = packet.ReadInt(); }
}
