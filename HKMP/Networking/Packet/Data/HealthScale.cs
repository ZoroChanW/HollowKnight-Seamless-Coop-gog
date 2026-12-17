using System;

namespace Hkmp.Networking.Packet.Data;

/// <summary>Native integer projection of a pool, independent of room and authority lifetime.</summary>
internal static class HealthScale {
    public static int Maximum(int nativeMaximum, int population, bool encounterMember) {
        if (nativeMaximum <= 0) throw new ArgumentOutOfRangeException(nameof(nativeMaximum));
        if (population <= 0) throw new ArgumentOutOfRangeException(nameof(population));
        // 0.35 is exactly 7/20. Preserve positive midpoints without binary floating point.
        var numerator = encounterMember ? 20L * population : 20L + 7L * (population - 1);
        return checked((int)((checked(nativeMaximum * numerator) + 10) / 20));
    }

    // The fraction at the last native health mutation is the source of every projection.
    // A membership-only change must never replace it with a rounded projection.
    public static int Project(int currentAtMutation, int maximumAtMutation, int newMaximum) {
        if (maximumAtMutation <= 0 || newMaximum <= 0) throw new ArgumentOutOfRangeException();
        if (currentAtMutation < 0 || currentAtMutation > maximumAtMutation)
            throw new ArgumentOutOfRangeException(nameof(currentAtMutation));
        if (currentAtMutation == 0) return 0;
        var numerator = (long)currentAtMutation * newMaximum;
        return System.Math.Max(1, (int)((numerator + maximumAtMutation / 2) / maximumAtMutation));
    }
}

// Original pool and the exact wound at the most recent native HP change.
// Membership-only projections leave this value intact.
internal readonly record struct HealthProgress(int NativeMaximum, int Current, int Maximum, bool EncounterMember) {
    internal const int WireSize = 3 * sizeof(int) + 1;
    internal bool Valid => NativeMaximum > 0 && Maximum > 0 && Current >= 0 && Current <= Maximum;
    internal int Project(int population) => HealthScale.Project(Current, Maximum, ScaledMaximum(population));
    internal int ScaledMaximum(int population) => HealthScale.Maximum(NativeMaximum, population, EncounterMember);
    // Preserve the exact side of a cutoff when roster projection rounds a wound onto it.
    internal int CompareToThreshold(int nativeThreshold) =>
        ((long)Current * NativeMaximum).CompareTo((long)nativeThreshold * Maximum);

    internal void Write(IPacket packet) {
        packet.Write(NativeMaximum);
        packet.Write(Current);
        packet.Write(Maximum);
        packet.Write(EncounterMember);
    }
    internal static HealthProgress Read(IPacket packet) => new(packet.ReadInt(), packet.ReadInt(), packet.ReadInt(), packet.ReadBool());
}
