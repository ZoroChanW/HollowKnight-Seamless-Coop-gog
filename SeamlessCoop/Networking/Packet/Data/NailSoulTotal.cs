namespace Hkmp.Networking.Packet.Data;

/// <summary>Session total of eligible nail contacts confirmed for this recipient by remote room authorities.</summary>
internal class NailSoulTotal : IPacketData {
    public uint Count { get; set; }
    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => true;
    public void WriteData(IPacket packet) => packet.Write(Count);
    public void ReadData(IPacket packet) => Count = packet.ReadUInt();
}
