using System;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server.Save;

internal enum ShadeStatus { Living, AwaitingOwner, Recovered }

// Immutable so an in-progress disk snapshot cannot change when the next event is applied.
internal sealed record PersonalShade(Guid Owner, uint Generation, int StoredGeo, ShadeStatus Status) {
    public uint Sequence { get; init; }
    public ShadeAppearance Appearance { get; init; }
}
