// Adapted from HKMultiplayerMOD PartnerTravel.OnRequest / HostCheck / OnAnswer / Deliver
// (09e8ae3, MIT, Yesid Robayo). Bind both ends to physical visits under the room lock.
using System;
using System.Collections.Generic;
using System.IO;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    protected bool AllowPartnerTravel;
    private uint _travelRevision;
    private readonly Dictionary<ServerPlayerData, Trip> _travel = new();

    private sealed class Trip {
        internal uint Last, Pending, Check, Visit;
        internal ServerPlayerData Target;
        internal long Deadline;
        internal bool Joined;
    }

    private bool TravelReady(ServerPlayerData peer) =>
        !peer.PendingAdmission && peer.MatchOffered && peer.Room.Visit != 0 &&
        OrdinaryArenaScenes.TravelRoom(peer.CurrentScene) &&
        !_arenaLives.ContainsKey(peer.CurrentScene) &&
        _bouts.TryGetValue(peer.CurrentScene, out var room) &&
        room.TravelReady(peer.Id, peer.Gifts.Login, peer.Room.Visit);

    private void OnTravel(byte addon, ServerPlayerData peer, bool owner, Observation packet, long now) {
        if (!Combat.Open(packet, peer.Gifts.Login, peer.Room.Visit, out var reader, out var op, out var key)) return;
        using (reader) {
            void Send(ServerPlayerData to, Move command, uint token, Action<BinaryWriter> payload) =>
                _netServer.GetUpdateManagerForClient(to.Id)?.SetAddonDataAsCollection(addon, (byte) ObservationId.Combat,
                    Observation.Count, Combat.Packet(command, to.Gifts.Login, to.Room.Visit, ++_combatSerial, token, payload));
            void Settings(ServerPlayerData to) =>
                Send(to, Move.TravelSetting, _travelRevision, w => w.Write(AllowPartnerTravel));
            void Deliver(ServerPlayerData to, uint request, ushort scene = ushort.MaxValue, float x = 0, float y = 0) =>
                Send(to, Move.TravelResult, request, w => { w.Write(scene); w.Write(x); w.Write(y); });

            if (!_travel.TryGetValue(peer, out var trip)) _travel[peer] = trip = new Trip();
            if (op == Move.TravelHello) {
                trip.Joined = true;
                Settings(peer);
                return;
            }
            if (!trip.Joined) return;
            if (op == Move.TravelToggle) {
                if (!owner || key != _travelRevision || reader.ReadBoolean() == AllowPartnerTravel) return;
                AllowPartnerTravel = !AllowPartnerTravel;
                _travelRevision++;
                foreach (var (member, state) in _travel) {
                    state.Target = null;
                    if (state.Joined) Settings(member);
                }
                OnWorldChanged();
                return;
            }
            if (op == Move.TravelAsk) {
                if (packet.Sequence <= trip.Last) return;
                trip.Last = packet.Sequence;
                trip.Target = null;
                var id = reader.ReadUInt16();
                if (!AllowPartnerTravel || key != _travelRevision || id == peer.Id ||
                    !_playerData.TryGetValue(id, out var target) || target.Room.Visit != reader.ReadUInt32() ||
                    !_travel.TryGetValue(target, out var other) || !other.Joined ||
                    !TravelReady(peer) || !TravelReady(target)) {
                    Deliver(peer, packet.Sequence);
                    return;
                }
                trip.Target = target;
                trip.Visit = target.Room.Visit;
                trip.Pending = packet.Sequence;
                trip.Check = ++_combatSerial;
                trip.Deadline = now + 6000;
                Send(target, Move.TravelQuery, trip.Check, w => w.Write(peer.Id));
                return;
            }
            if (op != Move.TravelAnswer || !_playerData.TryGetValue(reader.ReadUInt16(), out var requester) ||
                !_travel.TryGetValue(requester, out var pending) || pending.Target != peer ||
                pending.Check != key || pending.Visit != peer.Room.Visit) return;
            pending.Target = null;
            var x = reader.ReadSingle();
            var y = reader.ReadSingle();
            // Only a verified peer can report ground. The room is never supplied by a client.
            if (AllowPartnerTravel && now <= pending.Deadline && TravelReady(requester) && TravelReady(peer) &&
                System.Math.Abs(peer.Position.X - x) <= .35f && System.Math.Abs(peer.Position.Y - y) <= .5f &&
                EncodeUtil.TryGetStringIndex(peer.CurrentScene, out var scene))
                Deliver(requester, pending.Pending, scene, x, y);
            else Deliver(requester, pending.Pending);
        }
    }
}
