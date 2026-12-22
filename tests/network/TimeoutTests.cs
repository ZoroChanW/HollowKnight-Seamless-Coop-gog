using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using Hkmp.Animation;
using Hkmp.Game.Client.Save;
using Hkmp.Game.Settings;
using Hkmp.Networking;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Hkmp.Networking.Packet.Update;
using Hkmp.Networking.Server;
using Hkmp.Networking.Transport;
using Hkmp.Util;

// Real session, framing, packet processing and timers. Only the Steam API, game login
// policy and the timing of Unity's main-thread update are controlled by this fixture.
public static class TimeoutTests {
    private sealed class Peer : ISteamPlatform {
        private readonly Peer[] _lobby;
        private readonly ConcurrentQueue<(ulong sender, byte[] data)> _messages = new();
        public ulong LocalId { get; }
        public ulong Owner => 1;
        public ulong Lobby => 42;
        public bool Online => true;
        public bool InLobby(ulong id) => id > 0 && id <= (ulong)_lobby.Length;
        public event Action<ulong, ulong> JoinRequested;
        public void CreateLobby(bool friends, Action<ulong> done) => done(Lobby);
        public void JoinLobby(ulong lobby, Action<LobbyJoinResult> done) => done(LobbyJoinResult.Ok);
        public void LeaveLobby() { }
        public void OpenInviteDialog() { }
        public void Dispose() { }

        public void Send(ulong peer, byte[] data, int offset, int length, bool reliable) =>
            _lobby[peer - 1]._messages.Enqueue((LocalId, data.AsSpan(offset, length).ToArray()));

        public int Receive(byte[] buffer, out ulong from) {
            from = 0;
            if (!_messages.TryDequeue(out var message)) return -1;
            from = message.sender;
            message.data.CopyTo(buffer, 0);
            return message.data.Length;
        }

        internal readonly SteamSession Session;
        internal readonly NetClient Client = new(new PacketManager());
        internal ushort ServerId;
        internal int TimerExpirations;
        internal int Timeouts;

        internal Peer(Peer[] lobby, ulong id) {
            _lobby = lobby;
            LocalId = id;
            Session = new SteamSession(this);
            Client.TimeoutEvent += () => Timeouts++;
        }

        internal void Open() {
            if (LocalId != Owner) {
                JoinRequested(Lobby, Owner);
                Session.Confirm(Lobby, ok => Check(ok, "join lobby"));
            }
            Client.Connect("", 0, "peer" + LocalId, "test" + LocalId, [], null, Session.Client);
        }
    }

    // Hold one batch exactly as ThreadUtil.Update would, so reception and reconnection
    // can happen between posting a callback and executing it. No Unity objects are created.
    private static Action[] TakeCallbacks() {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var queue = (List<Action>) typeof(ThreadUtil).GetField("ActionsToRun", flags).GetValue(null);
        lock (typeof(ThreadUtil).GetField("Lock", flags).GetValue(null)) {
            var batch = queue.ToArray();
            queue.Clear();
            return batch;
        }
    }

    private static void Check(bool ok, string scenario) {
        if (!ok) throw new InvalidOperationException("FAIL " + scenario);
    }

    public static void Run() {
        var peers = new Peer[6];
        for (var i = 0; i < peers.Length; i++) peers[i] = new Peer(peers, (ulong)i + 1);
        var (host, brief, slow, resumed, offline, reconnect) =
            (peers[0], peers[1], peers[2], peers[3], peers[4], peers[5]);
        var packets = new PacketManager();
        var server = new NetServer(packets) { SteamOnly = true };
        server.ConnectionRequestEvent += (record, request, reply) => {
            Check(AdmissionProfile.Mismatch(request.Admission) == null, "matching profile");
            peers[record.Steam.SteamId - 1].ServerId = record.Id;
            reply.ConnectionResult = ServerConnectionResult.Accepted;
            reply.FullSynchronisation = true;
            reply.AddonOrder = [];
            reply.ServerSettingsUpdate = new ServerSettingsUpdate { ServerSettings = new ServerSettings() };
            reply.CurrentSave = new CurrentSave();
            reply.PlayerInfo = [];
            reply.Population = new SessionPopulation { Revision = 1, Count = peers.Length };
        };

        // Exercise the network inputs of the approach and the pickup, not the Unity FSM.
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        var pickedUp = new ConcurrentDictionary<ushort, bool>();
        var approached = new ConcurrentDictionary<ushort, bool>();
        packets.RegisterServerUpdatePacketHandler<PlayerUpdate>(ServerUpdatePacketId.PlayerUpdate, (id, update) => {
            if (update.UpdateTypes.Contains(PlayerUpdateType.Position) && update.Position.X > 100)
                approached[id] = true;
        });
        packets.RegisterServerUpdatePacketHandler<SaveUpdate>(ServerUpdatePacketId.SaveUpdate, (id, update) => {
            if (update.SaveDataIndex == fields["hasShadowDash"] && update.Value is [1]) pickedUp[id] = true;
        });

        void PumpUntil(Func<bool> ready, string scenario, Peer paused = null) {
            var elapsed = Stopwatch.StartNew();
            while (!ready()) {
                Check(elapsed.ElapsedMilliseconds < 5000, scenario);
                foreach (var peer in peers) if (peer != paused) peer.Session.Update();
                foreach (var action in TakeCallbacks()) action();
                Thread.Sleep(10);
            }
        }

        try {
            host.Session.Host(true, ok => Check(ok, "host lobby"));
            server.AttachSteam(host.Session.Server);
            server.Start(0);
            foreach (var peer in peers) peer.Open();
            PumpUntil(() => peers.All(p => p.Client.IsConnected), "host + five guests");
            foreach (var peer in peers) {
                // Registered after admission, so NetClient has already queued its main-thread
                // callback by the time the test sees the timer expiration.
                peer.Client.UpdateManager.TimeoutEvent += () => Interlocked.Increment(ref peer.TimerExpirations);
            }

            foreach (var guest in peers.Skip(1))
                guest.Client.UpdateManager.UpdatePlayerPosition(new Hkmp.Math.Vector2(102.13f, 18.73f));
            var pickup = resumed.Client.UpdateManager;
            pickup.UpdatePlayerAnimation(AnimationClip.DashEnd);
            pickup.SetSaveUpdate(fields["respawnScene"], EncodeUtil.EncodeSaveDataValue("Abyss_10"));
            pickup.SetSaveUpdate(fields["respawnMarkerName"], EncodeUtil.EncodeSaveDataValue("Death Respawn Marker"));
            pickup.SetSaveUpdate(fields["hasShadowDash"], [1]);
            PumpUntil(() => approached.Count == 5 && pickedUp.ContainsKey(resumed.ServerId), "pickup and approach");
            Check(pickedUp.Count == 1 && peers.All(p => p.Timeouts == 0), "isolated pickup");
            Console.WriteLine("PASS six peers, approach and Shade Cloak packets");

            // Pause only inbound polling. The real background send timers stay live.
            var clock = Stopwatch.StartNew();
            while (Volatile.Read(ref resumed.TimerExpirations) == 0 ||
                   Volatile.Read(ref offline.TimerExpirations) == 0 ||
                   Volatile.Read(ref reconnect.TimerExpirations) == 0) {
                var ms = clock.ElapsedMilliseconds;
                Check(ms < 35000, "session timeout deadline");
                host.Session.Update();
                if (ms >= 5000) brief.Session.Update();
                if (ms >= 28000) slow.Session.Update();
                Thread.Sleep(10);
            }
            var pending = TakeCallbacks();
            Check(clock.ElapsedMilliseconds >= 29000, "full sync must use the 30 second timer");
            Check(new[] { host, brief, slow }.All(p => p.TimerExpirations == 0 &&
                p.Client.UpdateManager.SilenceMs < 1000), "host and 5s/28s pauses");
            Console.WriteLine("PASS host and guests recovering after 5s and 28s");

            resumed.Session.Update();
            Check(pickup.SilenceMs < 1000, "valid update before timeout dispatch");
            reconnect.Client.Disconnect();
            server.OnClientDisconnect(reconnect.ServerId);
            reconnect.Session.Close();
            reconnect.Open();
            // Leave the offline guest silent while the other guest rejoins.
            PumpUntil(() => reconnect.Client.IsConnected, "reconnect", offline);
            foreach (var action in pending) action();
            Check(offline.Timeouts == 1, "continuous silence must timeout exactly once");
            Check(reconnect.Timeouts == 0 && reconnect.Client.IsConnected, "old connection callback");
            Console.WriteLine("PASS genuine timeout and old connection callback");
            Check(resumed.Timeouts == 0, $"stale timeout after recovery (silence {pickup.SilenceMs} ms)");
            Check(peers.Where(p => p != offline).All(p => p.Client.IsConnected && p.Timeouts == 0),
                "unaffected peers");
            Console.WriteLine("PASS recovered connection and unaffected peers");
        } finally {
            foreach (var peer in peers) peer.Client.Disconnect();
            server.Stop();
            foreach (var peer in peers) peer.Session.Dispose();
        }
    }
}
