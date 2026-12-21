using System;
using System.Collections.Generic;
using System.Linq;

namespace Hkmp.Networking.Packet.Data;

// A transient session message, never a save entry. Actor requests use the
// existing authenticated visit, while responses follow the voter across rooms.
internal sealed class StoryBallot {
    internal const ushort Index = ushort.MaxValue - 11;
    internal enum Choice : byte { Ritual = 1, Banish, Flower }
    internal enum Outcome : byte { Open, Rejected, Approved, Join, Unavailable }

    internal uint Id, Request;
    internal ushort Initiator;
    internal Choice Branch;
    internal Outcome Result;
    internal readonly Dictionary<ushort, bool> Votes = new();

    internal static byte[] Propose(ulong login, RoomStamp room, Choice branch, uint request) =>
        [.. Finale.Signal(login, room, (byte) branch), .. BitConverter.GetBytes(request)];

    internal static byte[] WithdrawEntry(ulong login, uint request) =>
        [.. BitConverter.GetBytes(login), .. BitConverter.GetBytes(request)];

    internal static byte[] Reply(ulong login, uint id, bool approve) =>
        [.. BitConverter.GetBytes(login), .. BitConverter.GetBytes(id), (byte) (approve ? 1 : 0)];

    internal byte[] Bytes(ulong login) {
        var packet = new Packet();
        packet.Write(login);
        packet.Write(Id);
        packet.Write(Request);
        packet.Write(Initiator);
        packet.Write((byte) Branch);
        packet.Write((byte) Result);
        foreach (var vote in Votes) {
            packet.Write(vote.Key);
            packet.Write(vote.Value);
        }
        return packet.ToArray();
    }

    internal static StoryBallot Read(byte[] bytes, ulong login) {
        if (bytes == null || bytes.Length < 23 || bytes.Length > 20 + 3 * SessionPopulation.Capacity ||
            (bytes.Length - 20) % 3 != 0 || login == 0) return null;
        var packet = new Packet(bytes);
        if (packet.ReadULong() != login) return null;
        var ballot = new StoryBallot {
            Id = packet.ReadUInt(), Request = packet.ReadUInt(), Initiator = packet.ReadUShort(),
            Branch = (Choice) packet.ReadByte(), Result = (Outcome) packet.ReadByte()
        };
        if (ballot.Id == 0 || ballot.Request == 0 || ballot.Branch is < Choice.Ritual or > Choice.Flower ||
            ballot.Result > Outcome.Unavailable) return null;
        for (var i = 20; i < bytes.Length; i += 3) {
            var peer = packet.ReadUShort();
            var value = packet.ReadByte();
            if (value > 1 || !ballot.Votes.TryAdd(peer, value == 1)) return null;
        }
        return ballot.Votes.ContainsKey(ballot.Initiator) &&
            (ballot.Result != Outcome.Approved || ballot.Votes.Values.All(v => v)) ? ballot : null;
    }
}
