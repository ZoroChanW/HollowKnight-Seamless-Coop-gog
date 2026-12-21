using System;
using System.Collections.Generic;
using System.Diagnostics;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    protected byte KnockbackMode;
    private readonly Dictionary<string, RoomBout> _bouts = new();
    private uint _combatSerial, _knockbackRevision;
    private static long CombatTime => (long) (Stopwatch.GetTimestamp() * (1000d / Stopwatch.Frequency));

    internal void OnCombat(byte addon, ushort id, Observation packet) {
        lock (_roomLock) {
            if (!OwnsLocalSaveCampaign || !_playerData.TryGetValue(id, out var peer) || !peer.MatchOffered ||
                peer.PendingAdmission || string.IsNullOrEmpty(peer.CurrentScene) || peer.Room.Visit == 0 ||
                packet.Token != peer.Room.Visit || packet.Data.Length < 13 || peer.Gifts.Login == 0 ||
                BitConverter.ToUInt64(packet.Data, 1) != peer.Gifts.Login) return;
            var now = CombatTime;
            var owner = OwnsLocalSave(peer.AuthKey);
            if (packet.Data[0] >= (byte) Move.TravelHello) {
                OnTravel(addon, peer, owner, packet, now);
                return;
            }
            var scene = peer.CurrentScene;
            if (!_bouts.TryGetValue(scene, out var bout)) {
                if (packet.Data[0] != (byte) Move.Status) return;
                _bouts[scene] = bout = new RoomBout((to, data) =>
                    _netServer.GetUpdateManagerForClient(to)?.SetAddonDataAsCollection(addon,
                        (byte) ObservationId.Combat, Observation.Count, data),
                    () => ++_combatSerial, KnockbackMode, _knockbackRevision);
            }
            if (packet.Data[0] == (byte) Move.Mode) {
                if (!owner || !Combat.Open(packet, peer.Gifts.Login, peer.Room.Visit, out var reader,
                        out _, out _)) return;
                using (reader) {
                    if (reader.ReadUInt32() != _knockbackRevision || reader.ReadByte() != (KnockbackMode + 1) % 3)
                        return;
                }
                KnockbackMode = (byte) ((KnockbackMode + 1) % 3);
                _knockbackRevision++;
                foreach (var room in _bouts.Values) room.Mode(KnockbackMode, _knockbackRevision, now);
                OnWorldChanged();
                return;
            }
            if (packet.Data[0] == (byte) Move.Contact && packet.Data.Length == 38) {
                var target = BitConverter.ToUInt16(packet.Data, 25);
                if (!_playerData.TryGetValue(target, out var other) || other.CurrentScene != scene ||
                    other.Room.Visit == 0) return;
                // The actual overlap is sampled on the attacker's native frame.
                // Do not impose a melee range on travelling spell projectiles.
                if (packet.Data[31] <= 5 && (System.Math.Abs(other.Position.X - peer.Position.X) > 16 ||
                                              System.Math.Abs(other.Position.Y - peer.Position.Y) > 12)) return;
            }
            var active = _arenaLives.TryGetValue(scene, out var roster) && roster.Entered(id, peer.Room.Visit) &&
                         (!_encounters.TryGetValue(scene, out var result) || !result.Activated);
            bout.Receive(id, peer.Gifts.Login, peer.Room.Visit, owner, active, packet, now);
        }
    }

    private void CombatEncounter(string scene) {
        if (_bouts.TryGetValue(scene, out var bout)) bout.Encounter(CombatTime);
    }

    private void CombatLeave(ServerPlayerData player, string scene) {
        _travel.Remove(player);
        if (string.IsNullOrEmpty(scene) || !_bouts.TryGetValue(scene, out var bout)) return;
        bout.Leave(player.Id, CombatTime);
        if (bout.Empty) _bouts.Remove(scene);
    }
}
