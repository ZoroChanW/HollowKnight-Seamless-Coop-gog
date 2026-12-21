using System;
using System.Diagnostics;

namespace Hkmp.Networking.Packet.Data;

// Negotiated HKMP addon. A view can be replaced by its next sample. No scene
// command, reliable resend, shared save or entity identity uses this channel.
internal enum ObservationId { Request, Frame, Cloak, Outfit, Ask, Piece, Vitals, Pins, Quick, Dialogue, Companions, Gate, Hazards, Combat }

internal sealed class Observation : IPacketData {
    internal const int Chunk = 832;
    internal const int KeySize = 32;
    internal const byte Count = 14;
    internal bool Spare;
    internal bool Reliable;
    public bool IsReliable => Reliable;
    internal bool Keep;
    internal bool ReplaceInFrame;
    internal bool Urgent; // Scheduling only. Never serialized or accepted from a peer.
    public bool DropReliableDataIfNewerExists => !Keep;
    internal ushort Peer;
    internal uint Token, Sequence;
    internal byte[] Data = Array.Empty<byte>();

    // Only timed room samples, in half-milliseconds. The client, relay and
    // Unity queues run independently. Never compare different PCs' clocks.
    internal long QueuedAt;
    internal int QueueDelay => QueuedAt == 0 ? 0 :
        (int) System.Math.Min(ushort.MaxValue, (Stopwatch.GetTimestamp() - QueuedAt) * 2000 / Stopwatch.Frequency);

    public void WriteData(IPacket packet) {
        packet.Write(Peer);
        packet.Write(Token);
        packet.Write(Sequence);
        packet.Write(checked((ushort) Data.Length));
        if (QueuedAt == 0) {
            foreach (var b in Data) packet.Write(b);
            return;
        }

        // Several peers may share Data. Do not increment that shared buffer.
        for (var i = 0; i < PartnerData.HazardHeader - 2; i++) packet.Write(Data[i]);
        packet.Write((ushort) System.Math.Min(ushort.MaxValue,
            BitConverter.ToUInt16(Data, PartnerData.HazardHeader - 2) + QueueDelay));
        for (var i = PartnerData.HazardHeader; i < Data.Length; i++) packet.Write(Data[i]);
    }

    public void ReadData(IPacket packet) {
        Peer = packet.ReadUShort();
        Token = packet.ReadUInt();
        Sequence = packet.ReadUInt();
        var size = packet.ReadUShort();
        if (size > 1024) throw new ArgumentException("Oversize view data");
        Data = new byte[size];
        for (var i = 0; i < Data.Length; i++) Data[i] = packet.ReadByte();
    }
}
