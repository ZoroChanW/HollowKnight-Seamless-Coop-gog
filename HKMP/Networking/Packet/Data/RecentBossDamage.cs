using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Hkmp.Networking.Packet.Data;

// A snapshot is an absolute contribution at a monotonic instant local to its receiver.
// Only decayed magnitudes cross the wire, never another machine's clock.
internal sealed class RecentBossDamage {
    internal const double HalfLife = 2;
    private readonly Dictionary<(ushort Peer, uint Visit), float> _weights = new();
    private readonly long _origin;
    internal RecentBossDamage() : this(Stopwatch.GetTimestamp()) { }
    private RecentBossDamage(long origin) => _origin = origin;
    private double Factor => System.Math.Pow(.5, (Stopwatch.GetTimestamp() - _origin) / (Stopwatch.Frequency * HalfLife));

    internal float Points((ushort Peer, uint Visit) key) =>
        _weights.TryGetValue(key, out var weight) ? (float)(weight * Factor) : 0;

    internal RecentBossDamage WithHit((ushort Peer, uint Visit) owner, int amount) {
        var next = new RecentBossDamage();
        var factor = Factor;
        foreach (var pair in _weights) {
            var value = (float)(pair.Value * factor);
            if (value >= .01f) next._weights.Add(pair.Key, value);
        }
        next._weights.TryGetValue(owner, out var previous);
        next._weights[owner] = previous + amount;
        return next;
    }

    internal void Write(IPacket packet) {
        var factor = Factor;
        packet.Write(checked((ushort)_weights.Count));
        foreach (var pair in _weights) {
            packet.Write(pair.Key.Peer);
            packet.Write(pair.Key.Visit);
            packet.Write((float)(pair.Value * factor));
        }
    }

    internal static RecentBossDamage Read(IPacket packet, ushort count, long receivedAt) {
        var history = new RecentBossDamage(receivedAt);
        for (var i = 0; i < count; ++i) {
            var peer = packet.ReadUShort();
            var visit = packet.ReadUInt();
            var value = packet.ReadFloat();
            if (visit == 0 || float.IsNaN(value) || float.IsInfinity(value) || value < 0 ||
                !history._weights.TryAdd((peer, visit), value)) return null;
        }
        return history;
    }
}
