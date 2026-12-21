using System.Collections.Generic;
using System.Linq;

namespace Hkmp.Game.Server;

// One attempt. The room owner, spectators and perception targets have no implicit entry.
internal sealed class ChallengeParticipants {
    private readonly Dictionary<(ushort Peer, uint Visit), bool> _lives = new();
    private readonly HashSet<(ushort Peer, uint Visit)> _revived = new();
    // A disconnect counts toward a wipe, but its transport ID can be reused.
    // Never send the departed visit as a corpse to a future occupant.
    private bool _lostConnection;
    // A previously parked Shade must never be paid for a different death. Birth
    // can arrive on either side of the death report. The roster dies with the attempt.
    private readonly Dictionary<(ushort Peer, uint Visit), (System.Guid Owner, uint Generation)> _shades = new();

    internal bool Entered(ushort peer, uint visit) => _lives.ContainsKey((peer, visit));

    // A dream entry in the final fight changes rooms, not attempts. Carry
    // only this visit's spectator and Shade, never an earlier exploration loss.
    internal void CarryDeath(ushort peer, uint visit, ChallengeParticipants next, uint arrival) {
        if (!Dead(peer, visit) || _revived.Contains((peer, visit)) || !next.Record(peer, arrival, true)) return;
        if (_shades.TryGetValue((peer, visit), out var shade))
            next.MarkShade(peer, arrival, shade.Owner, shade.Generation);
    }

    internal void MarkShade(ushort peer, uint visit, System.Guid owner, uint generation) {
        var key = (peer, visit);
        if (_lives.ContainsKey(key) && !_revived.Contains(key)) _shades[key] = (owner, generation);
    }

    internal (System.Guid Owner, uint Generation)? VictoryShade(ushort peer, uint visit) =>
        _revived.Contains((peer, visit)) && _shades.TryGetValue((peer, visit), out var shade) ? shade : null;

    internal bool Restore(ushort peer, uint visit) {
        if (!Dead(peer, visit) || !_revived.Add((peer, visit))) return false;
        Revision++;
        return true;
    }

    internal Networking.Packet.Data.VictoryRoster Roster(ushort peer, Networking.Packet.Data.RoomStamp room) =>
        new() { Room = room, Revision = Revision, Dead = Dead(peer, room.Visit) && !_revived.Contains((peer, room.Visit)), Survivors = Survivors,
            Fallen = _lives.Where(pair => !pair.Value && !_revived.Contains(pair.Key)).Select(pair => pair.Key).ToArray(),
            Revived = _revived.ToArray() };

    internal uint Revision { get; private set; }
    internal (ushort Peer, uint Visit)[] Survivors => _lives.Where(kv => kv.Value).Select(kv => kv.Key).ToArray();
    internal bool Dead(ushort peer, uint visit) => _lives.TryGetValue((peer,visit), out var living) && !living;
    internal int Living => _lives.Values.Count(alive => alive);
    internal bool Failed => (_lostConnection || _lives.ContainsValue(false)) && !_lives.ContainsValue(true);

    internal bool Record(ushort peer, uint visit, bool dead) {
        var key = (peer, visit);
        if (_lives.TryGetValue(key, out var alive) && (!alive || !dead)) return false;
        // A stamped death also proves prior admission if the entry message is still in flight.
        _lives[key] = !dead;
        Revision++;
        return true;
    }

    internal void Leave(ushort peer, uint visit, bool disconnected) {
        var key = (peer, visit);
        // A connected spectator may still need CarryDeath on dream entry.
        if (!_lives.TryGetValue(key, out var alive) || !alive && !disconnected) return;
        _lostConnection |= disconnected;
        _lives.Remove(key);
        _revived.Remove(key);
        _shades.Remove(key);
        Revision++;
    }
}
