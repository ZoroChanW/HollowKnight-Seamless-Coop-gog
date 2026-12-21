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

    // Only the active attempt owns these identities. Removing a connection
    // retires its visit, never its elimination or the matching Shade.
    private readonly Dictionary<(ushort Peer, uint Visit), string> _members = new();
    private readonly Dictionary<string, (System.Guid Owner, uint Generation)?> _fallen = new();
    internal readonly Dictionary<string, Networking.Packet.Data.EncounterReturn> Away = new();
    internal IEnumerable<string> FallenMembers => _fallen.Keys;
    internal bool Eliminated(string member) => _fallen.ContainsKey(member);
    internal (System.Guid Owner, uint Generation)? FallenShade(string member) =>
        _fallen.TryGetValue(member, out var shade) ? shade : null;

    internal void CarryAbsent(ChallengeParticipants next) {
        foreach (var pair in Away) {
            if (_fallen.TryGetValue(pair.Key, out var shade)) next._fallen[pair.Key] = shade;
            // The new simulator supplies the destination generation and
            // position. The Core's coordinates have no meaning in the dream.
            next.Away[pair.Key] = pair.Value with {
                Scene = Networking.Packet.Data.Finale.Dream, RoomGeneration = 0
            };
        }
        Away.Clear();
    }

    internal bool Admit(string member, ushort peer, uint visit, bool dead) {
        var key = (peer, visit);
        var returning = _fallen.TryGetValue(member, out var shade);
        if (!Record(peer, visit, dead || returning)) return false;
        _members[key] = member;
        Away.Remove(member);
        if (shade.HasValue) _shades[key] = shade.Value;
        if (dead && !returning)
            _fallen.Add(member, _shades.TryGetValue(key, out var born) ? born : null);
        return true;
    }

    internal bool Entered(ushort peer, uint visit) => _lives.ContainsKey((peer, visit));

    // A dream entry in the final fight changes rooms, not attempts. Carry
    // only this visit's spectator and Shade, never an earlier exploration loss.
    internal void CarryDeath(ushort peer, uint visit, ChallengeParticipants next, uint arrival) {
        if (!Dead(peer, visit) || _revived.Contains((peer, visit))) return;
        if (_members.TryGetValue((peer, visit), out var member)) {
            if (!next.Admit(member, peer, arrival, true)) return;
        } else if (!next.Record(peer, arrival, true)) return;
        if (_shades.TryGetValue((peer, visit), out var shade))
            next.MarkShade(peer, arrival, shade.Owner, shade.Generation);
    }

    internal void MarkShade(ushort peer, uint visit, System.Guid owner, uint generation) {
        var key = (peer, visit);
        if (!_lives.ContainsKey(key) || _revived.Contains(key)) return;
        _shades[key] = (owner, generation);
        if (_members.TryGetValue(key, out var member) && Dead(peer, visit)) _fallen[member] = (owner, generation);
    }

    internal (System.Guid Owner, uint Generation)? VictoryShade(ushort peer, uint visit) =>
        _revived.Contains((peer, visit)) && _shades.TryGetValue((peer, visit), out var shade) ? shade : null;

    internal bool Restore(ushort peer, uint visit) {
        if (!Dead(peer, visit) || !_revived.Add((peer, visit))) return false;
        if (_members.TryGetValue((peer, visit), out var member)) _fallen.Remove(member);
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
        if (!_lives.ContainsKey(key)) return;
        _lostConnection |= disconnected;
        _lives.Remove(key);
        _members.Remove(key);
        _revived.Remove(key);
        _shades.Remove(key);
        Revision++;
    }
}
