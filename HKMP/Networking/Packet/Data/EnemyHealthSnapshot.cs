using System;
using System.Collections.Generic;

namespace Hkmp.Networking.Packet.Data;

/// <summary>Absolute ordinary-enemy state carried in HKMP's reliable entity component payload.</summary>
internal sealed class EnemyHealthSnapshot {
    public string Scene;
    public uint Lease;
    public uint Revision;
    public uint Epoch;
    // Atomic with HP, including a blocked native hit or a lethal hit.
    public uint ContactReceipt;
    // Health revision at the last native release/return of a reusable target.
    public uint Release;
    public int Hp;
    public bool Dead;
    // The native death action returned this actor to its release source with its native HP; an exhausted pool member can have zero until its next release.
    public bool Returned;
    public bool EncounterRelease;
    internal RecentBossDamage BossDamage;
    public HealthProgress? Progress;
    private const byte ScalingFlag = 16;
    private const byte DamageFlag = 8;
    private const byte EncounterReleaseFlag = 4;
    public float? Direction;
    public byte Attack;
    public bool IgnoreEvasion;
    // Cumulative eligible remote nail hits in this entity lifetime. A newer HP snapshot
    // can overtake an older one without losing the older attacker's credit.
    public Dictionary<ushort, ushort> NailCredits;

    public EntityNetworkData Encode() {
        var data = new EntityNetworkData { Type = Game.Client.Entity.Component.EntityComponentType.HealthSnapshot };
        var packet = data.Packet;
        packet.Write(Scene);
        packet.Write(Lease);
        packet.Write(Epoch);
        packet.Write(Revision);
        packet.Write(ContactReceipt);
        packet.Write(Release);
        packet.Write(Hp);
        packet.Write((byte)((Returned ? 2 : Dead ? 1 : 0) | (EncounterRelease ? EncounterReleaseFlag : 0) | (BossDamage != null ? DamageFlag : 0) | (Progress.HasValue ? ScalingFlag : 0)));
        if (Dead || Returned) {
            packet.Write(Direction.HasValue);
            if (Direction.HasValue) packet.Write(Direction.Value);
            packet.Write(Attack);
            packet.Write(IgnoreEvasion);
        }
        Progress?.Write(packet);
        BossDamage?.Write(packet);
        if (NailCredits is { Count: > 0 }) {
            packet.Write(checked((ushort)NailCredits.Count));
            foreach (var pair in NailCredits) {
                packet.Write(pair.Key);
                packet.Write(pair.Value);
            }
        }
        return data;
    }

    /// <summary>Read a complete component without consuming its forwarding buffer. Invalid state is discarded.</summary>
    public static EnemyHealthSnapshot Decode(EntityNetworkData data) {
        var bytes = data.Packet.ToArray();
        const int headerLength = sizeof(ushort) + 5 * sizeof(uint) + sizeof(int) + sizeof(byte);
        if (bytes.Length < headerLength) {
            return null;
        }
        var nameLength = BitConverter.ToUInt16(bytes, 0);
        var liveLength = headerLength + nameLength;
        if (nameLength == 0 || bytes.Length < liveLength) {
            return null;
        }
        var outcome = bytes[liveLength - 1] & ~(EncounterReleaseFlag | DamageFlag | ScalingFlag);
        var stateLength = liveLength;
        if (outcome is 1 or 2 && bytes.Length >= liveLength + 3) {
            var hasDirection = bytes[liveLength];
            if (hasDirection > 1) return null;
            stateLength += 3 + hasDirection * sizeof(float);
        } else if (outcome != 0) {
            return null;
        }
        if (bytes.Length < stateLength) return null;
        var scaled = (bytes[liveLength - 1] & ScalingFlag) != 0;
        if (scaled) stateLength += HealthProgress.WireSize;
        if (bytes.Length < stateLength) return null;
        var hasDamage = (bytes[liveLength - 1] & DamageFlag) != 0;
        ushort owners = 0;
        if (hasDamage) {
            if (bytes.Length < stateLength + 2) return null;
            owners = BitConverter.ToUInt16(bytes, stateLength);
            stateLength += 2 + 10 * owners;
            if (bytes.Length < stateLength) return null;
        }
        var extra = bytes.Length - stateLength;
        if (extra != 0 && (extra < 6 || extra != 2 + 4 * BitConverter.ToUInt16(bytes, stateLength))) return null;
        var packet = new Packet(bytes);
        var state = new EnemyHealthSnapshot {
            Scene = packet.ReadString(),
            Lease = packet.ReadUInt(),
            Epoch = packet.ReadUInt(),
            Revision = packet.ReadUInt(),
            ContactReceipt = packet.ReadUInt(),
            Release = packet.ReadUInt(),
            Hp = packet.ReadInt()
        };
        state.EncounterRelease = (packet.ReadByte() & EncounterReleaseFlag) != 0;
        state.Dead = outcome == 1;
        state.Returned = outcome == 2;
        if (state.Dead || state.Returned) {
            if (packet.ReadBool()) state.Direction = packet.ReadFloat();
            state.Attack = packet.ReadByte();
            state.IgnoreEvasion = packet.ReadBool();
        }
        if (scaled) {
            var progress = HealthProgress.Read(packet);
            if (!progress.Valid || (state.Hp == 0) != (progress.Current == 0)) return null;
            state.Progress = progress;
        }
        if (hasDamage) {
            packet.ReadUShort();
            state.BossDamage = RecentBossDamage.Read(packet, owners, data.ReceivedAt == 0 ? System.Diagnostics.Stopwatch.GetTimestamp() : data.ReceivedAt);
            if (state.BossDamage == null) return null;
        }
        if (extra != 0) {
            var count = packet.ReadUShort();
            state.NailCredits = new Dictionary<ushort, ushort>(count);
            for (var i = 0; i < count; i++) {
                var actor = packet.ReadUShort();
                var hits = packet.ReadUShort();
                if (hits == 0 || state.NailCredits.ContainsKey(actor)) return null;
                state.NailCredits.Add(actor, hits);
            }
        }
        return state.Lease != 0 && state.Revision != 0 && (state.Hp > 0 ? !state.Dead : state.Hp == 0 && (state.Dead || state.Returned)) ? state : null;
    }

    public bool Follows(EnemyHealthSnapshot previous) =>
        previous == null || (!previous.Dead && Revision > previous.Revision);
}
