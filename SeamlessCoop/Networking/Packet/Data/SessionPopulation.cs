namespace Hkmp.Networking.Packet.Data;

// Server session membership, independent of scene visits and simulation leases.
internal sealed class SessionPopulation : IPacketData {
    // Host plus five guests. Count admitted connections even before their first room acknowledgement.
    internal const int Capacity = 6;
    internal const int MinBossBonus = 35, DefaultBossBonus = 100, MaxBossBonus = 150;

    internal static int ValidBonus(int value) =>
        value is >= MinBossBonus and <= MaxBossBonus ? value : DefaultBossBonus;

    public uint Revision { get; set; }
    public int Count { get; set; }
    internal int BossBonus { get; set; } = DefaultBossBonus;
    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => true;

    // Full Sync rule 4. Count and bonus arrive atomically, including on login.
    // Preserve the v25 eight-byte frame and the original bytes at the default.
    public void WriteData(IPacket packet) {
        packet.Write(Revision);
        packet.Write(Count | (BossBonus == DefaultBossBonus ? 0 : ValidBonus(BossBonus) << 8));
    }

    public void ReadData(IPacket packet) {
        Revision = packet.ReadUInt();
        var packed = packet.ReadInt();
        Count = packed & 255;
        BossBonus = ValidBonus(packed >> 8);
    }
}
