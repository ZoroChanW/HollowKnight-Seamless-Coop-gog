namespace Hkmp.Networking.Packet.Data;

// Optional v25 save-channel extension. No new save indices or packet IDs.
internal enum MatchAction : byte { Settings, Enable, Disable, Request, Preview, Confirm, Cancel, Applied, Refused, Current }

internal readonly record struct MatchLevel(MatchAction Action, ulong Login, uint Visit, int Request) {
    internal const ushort Index = ushort.MaxValue - 8;
    internal const int Header = 17;
    internal const int ConfirmSeconds = 20;

    internal byte[] Bytes(params byte[] data) {
        var p = new Packet();
        p.Write((byte)Action);
        p.Write(Login);
        p.Write(Visit);
        p.Write(Request);
        foreach (var value in data) p.Write(value);
        return p.ToArray();
    }

    internal static MatchLevel Read(byte[] bytes) {
        if (bytes.Length < Header) return default;
        var p = new Packet(bytes);
        return new MatchLevel((MatchAction)p.ReadByte(), p.ReadULong(), p.ReadUInt(), p.ReadInt());
    }
}
