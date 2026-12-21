using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server;

// Key by the actual connection objects. Visits change during observation,
// while reconnects (including reused player ids) must invalidate both ends.
internal sealed class ObservationRelay : ServerAddon {
    protected override string Name => "Seamless.View";
    protected override string Version => "9";
    public override bool NeedsNetwork => true;

    private readonly Dictionary<(IServerPlayer, ObservationId), long> _lastTool = new();
    private readonly Dictionary<IServerPlayer, uint> _lastSignal = new();
    private readonly Dictionary<IServerPlayer, byte[]> _looks = new();
    private readonly Dictionary<IServerPlayer, byte> _colors = new();
    private readonly Dictionary<IServerPlayer, (IServerPlayer Peer, uint Token, long Until)> _subscriptions = new();

    public override void Initialize(IServerApi api) {
        var receive = api.NetServer.GetNetworkReceiver<ObservationId>(this,
            kind => kind == ObservationId.Combat ? new PacketDataCollection<Observation>() : new Observation());
        receive.RegisterPacketHandler<Observation>(ObservationId.Combat, (id, packet) => {
            if (Id.HasValue && ServerApi.ServerManager is ServerManager server) server.OnCombat(Id.Value, id, packet);
        });
        receive.RegisterPacketHandler<Observation>(ObservationId.Request, Request);
        receive.RegisterPacketHandler<Observation>(ObservationId.Frame, Forward);
        receive.RegisterPacketHandler<Observation>(ObservationId.Cloak, (id, packet) => {
            if (!Active(id, out var player) || packet.Data is not [<= 75]) return;
            lock (_subscriptions) {
                _colors[player] = packet.Data[0];
                BroadcastColors();
            }
        });
        receive.RegisterPacketHandler<Observation>(ObservationId.Outfit, (id, packet) => {
            if (!Active(id, out var player) || packet.Data.Length is not (0 or Observation.KeySize) ||
                packet.Data.Length > 0 && !ServerApi.ServerManager.ServerSettings.AllowSkins) return;
            lock (_subscriptions) {
                _looks[player] = packet.Data;
                Outfits();
            }
        });
        receive.RegisterPacketHandler<Observation>(ObservationId.Ask, (id, packet) => Route(id, packet, true));
        receive.RegisterPacketHandler<Observation>(ObservationId.Piece, (id, packet) => Route(id, packet, false));
        foreach (var kind in new[] { ObservationId.Vitals, ObservationId.Pins, ObservationId.Quick, ObservationId.Dialogue, ObservationId.Companions, ObservationId.Gate, ObservationId.Hazards })
            receive.RegisterPacketHandler<Observation>(kind, (id, packet) => RelayTool(id, kind, packet));
        api.ServerManager.PlayerDisconnectEvent += player => {
            lock (_subscriptions) {
                _subscriptions.Remove(player);
                foreach (var key in _lastTool.Keys.Where(k => k.Item1 == player).ToArray()) _lastTool.Remove(key);
                _lastSignal.Remove(player);
                if (_looks.Remove(player)) Outfits();
                if (_colors.Remove(player)) BroadcastColors();
                foreach (var key in _subscriptions.Where(s => s.Value.Peer == player).Select(s => s.Key).ToArray())
                    _subscriptions.Remove(key);
            }
        };
    }

    // HKMultiplayerMOD KnightColors.OnInfo/OnPlayerJoined (MIT). Stamp
    // sender ids here and send one coalescible table, never texture data.
    // Session data only. Stamp both visits here. A reused id or an old room
    // cannot attach a spatial cue to an unrelated actor in the new scene.
    private void RelayTool(ushort id, ObservationId kind, Observation packet) {
        if (!Active(id, out var player) || player is not ServerPlayerData from || from.Room.Visit != packet.Token ||
            !PartnerData.Valid(kind, packet.Data) || !Id.HasValue ||
            kind == ObservationId.Dialogue && packet.Data[0] == PartnerData.Stage &&
                from.CurrentScene != PartnerData.StageRoom(packet.Data[1]) ||
            ServerApi.NetServer is not Networking.Server.NetServer server) return;
        if (kind == ObservationId.Hazards) {
            if (!PartnerData.HazardSource(from.IsSceneHost, from.Room.Lease, packet.Data)) return;
            var rtt = server.GetUpdateManagerForClient(id)?.AverageRtt ?? 0;
            var age = System.BitConverter.ToUInt16(packet.Data, PartnerData.HazardHeader - 2);
            System.BitConverter.GetBytes((ushort) System.Math.Clamp(age + rtt, 0, ushort.MaxValue))
                .CopyTo(packet.Data, PartnerData.HazardHeader - 2);
        }
        lock (_subscriptions) {
            var now = Stopwatch.GetTimestamp();
            var limit = kind switch {
                ObservationId.Quick => .035,
                ObservationId.Pins => .5,
                ObservationId.Dialogue or ObservationId.Companions => .025,
                _ => .1
            };
            if (_lastTool.TryGetValue((player, kind), out var last) && now - last < Stopwatch.Frequency * limit) return;
            if (kind == ObservationId.Quick) {
                if (from.Room.Visit == 0 || packet.Sequence == 0 ||
                    _lastSignal.TryGetValue(player, out var previous) && unchecked((int) (packet.Sequence - previous)) <= 0)
                    return;
                _lastSignal[player] = packet.Sequence;
            }
            _lastTool[(player, kind)] = now;
            foreach (var peer in _colors.Keys) {
                if (peer == player || !Active(peer.Id, out var active) || active != peer || peer is not ServerPlayerData to)
                    continue;
                var same = from.CurrentScene == to.CurrentScene && !string.IsNullOrEmpty(from.CurrentScene);
                if (!same && kind is ObservationId.Dialogue or ObservationId.Companions or ObservationId.Hazards) continue;
                if (kind == ObservationId.Quick) {
                    if (to.Room.Visit == 0) continue;
                    // Authenticated sender, both visits and a short-lived event serial. No world coordinates.
                    var data = new byte[6];
                    data[0] = packet.Data[0];
                    data[1] = (byte) (same ? 1 : 0);
                    System.BitConverter.TryWriteBytes(new System.Span<byte>(data, 2, 4), packet.Sequence);
                    server.GetUpdateManagerForClient(peer.Id)?.SetAddonDataAsCollection(Id.Value, (byte) kind,
                        Observation.Count, new Observation {
                            Peer = id, Token = from.Room.Visit, Sequence = to.Room.Visit, Data = data, Spare = true
                        });
                    continue;
                }
                server.GetUpdateManagerForClient(peer.Id)?.SetAddonDataAsCollection(Id.Value, (byte) kind,
                    Observation.Count, new Observation {
                        Peer = id, Token = from.Room.Visit,
                        Sequence = kind == ObservationId.Vitals ? PartnerData.CharmForms(packet.Sequence) :
                            same ? to.Room.Visit : 0,
                        Data = packet.Data,
                        QueuedAt = kind == ObservationId.Hazards ? now : 0,
                        Reliable = kind is not (ObservationId.Companions or ObservationId.Hazards)
                    });
            }
        }
    }

    private void BroadcastColors() {
        var peers = _colors.Keys.Where(p => Active(p.Id, out var active) && active == p).ToArray();
        var table = new List<byte>();
        foreach (var p in peers) {
            if (_colors[p] == 0 || table.Count >= 252) continue;
            table.Add((byte) p.Id);
            table.Add((byte) (p.Id >> 8));
            table.Add(_colors[p]);
        }
        var roster = new Observation { Reliable = true, Data = table.ToArray() };
        foreach (var p in peers) Send(p.Id, ObservationId.Cloak, roster);
    }

    private void Outfits() {
        var table = new List<byte>();
        foreach (var pair in _looks) {
            if (pair.Value.Length == 0 || table.Count + 34 > 1024 ||
                !Active(pair.Key.Id, out var peer) || peer != pair.Key) continue;
            table.Add((byte) peer.Id);
            table.Add((byte) (peer.Id >> 8));
            table.AddRange(pair.Value);
        }
        var roster = new Observation { Reliable = true, Data = table.ToArray() };
        foreach (var peer in _looks.Keys)
            if (Active(peer.Id, out var current) && current == peer) Send(peer.Id, ObservationId.Outfit, roster);
    }

    // Authorize against the connected owner's current choice. Never accept
    // a path, a claimed source identity or an arbitrary cache retrieval.
    private void Route(ushort id, Observation part, bool ask) {
        var target = part.Peer;
        if (!ServerApi.ServerManager.ServerSettings.AllowSkins || id == target || !Active(id, out var from) || !Active(target, out var to) ||
            part.Data.Length < Observation.KeySize || part.Data.Length > Observation.KeySize + Observation.Chunk ||
            ask != (part.Data.Length == Observation.KeySize)) return;
        lock (_subscriptions) {
            if (!_looks.TryGetValue(ask ? to : from, out var hash) || hash.Length != Observation.KeySize) return;
            for (var i = 0; i < hash.Length; i++) if (part.Data[i] != hash[i]) return;
        }
        part.Peer = id;
        part.Spare = true;
        Send(target, ask ? ObservationId.Ask : ObservationId.Piece, part);
    }

    private bool Active(ushort id, out IServerPlayer player) =>
        ServerApi.ServerManager.TryGetPlayer(id, out player) &&
        player is ServerPlayerData { PendingAdmission: false, Room.Visit: > 0 };

    private void Request(ushort sender, Observation packet) {
        if (!Active(sender, out var viewer) || packet.Data.Length != 0) return;
        lock (_subscriptions) {
            if (packet.Token == 0 || sender == packet.Peer || !Active(packet.Peer, out var target)) {
                _subscriptions.Remove(viewer);
                return;
            }
            if (viewer.CurrentScene == target.CurrentScene || string.IsNullOrEmpty(target.CurrentScene)) return;
            _subscriptions[viewer] = (target, packet.Token, Stopwatch.GetTimestamp() + Stopwatch.Frequency * 2);
        }
        // Request one stream at the source even when several viewers subscribe.
        Send(packet.Peer, ObservationId.Request, new Observation { Token = 1 });
    }

    private void Forward(ushort sender, Observation frame) {
        if (!Active(sender, out var source) || frame.Data.Length is < 2 or > 239) return;
        var now = Stopwatch.GetTimestamp();
        lock (_subscriptions) {
            foreach (var entry in _subscriptions) {
                var sub = entry.Value;
                if (sub.Peer != source || sub.Until < now ||
                    !Active(entry.Key.Id, out var viewer) || viewer != entry.Key ||
                    viewer.CurrentScene == source.CurrentScene || string.IsNullOrEmpty(source.CurrentScene)) continue;
                Send(viewer.Id, ObservationId.Frame, new Observation {
                    Peer = sender, Token = sub.Token, Sequence = frame.Sequence, Data = frame.Data
                });
            }
        }
    }

    private void Send(ushort targetId, ObservationId id, Observation packet) {
        if (Id.HasValue && ServerApi.NetServer is Networking.Server.NetServer server)
            server.GetUpdateManagerForClient(targetId)?.SetAddonData(Id.Value, (byte) id, Observation.Count, packet);
    }
}
