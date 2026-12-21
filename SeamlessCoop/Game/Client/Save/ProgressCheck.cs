using System.Collections.Generic;
using Hkmp.Game.Client.Entity;
using Hkmp.Game.Settings;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Ui;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Save;

// HKMultiplayerMOD 999e9563 DesyncCheck.Stable (MIT). Compare the host's
// delivered irreversible outcomes with their native projection. Never repair.
internal sealed class ProgressCheck {
    private readonly HashSet<string> _committed = new();
    private readonly DesyncTracker _tracker = new();
    private readonly DesyncWarnLimiter _limit = new();
    private readonly StateDigest _expected = new();
    private readonly StateDigest _actual = new();
    private readonly List<int> _different = new();
    private string _scene;
    private float _stableAt;
    private float _next;
    private NetClient _net;
    private EntityManager _entities;
    private RoomStamp _room;
    private uint _query;
    private byte _pendingReady;
    private readonly HashSet<ushort> _suspects = new();
    private readonly List<ushort> _missing = new();
    internal RoomFrame View { get; private set; }
    internal ServerSettings Settings { get; private set; }
    internal NetClient Client => _net;
    internal int? Population => _net?.UpdateManager.Population?.Count;
    internal bool Supported => _net != null;

    internal void Bind(NetClient net, EntityManager entities, ServerSettings settings) {
        _net = net;
        _entities = entities;
        Settings = settings;
    }

    internal void Query(byte change = 0) {
        if (!Supported || !_net.IsConnected || _room.Lease == 0 || _net.UpdateManager.Room != _room) return;
        // Poll and click share one reliable index. Keep the desired value until the host echoes it.
        if (change != 0) _pendingReady = change;
        _net.UpdateManager.SetSaveUpdate(RoomFrame.Index, RoomFrame.Request(_room, ++_query, _pendingReady));
    }

    internal void Receive(byte[] bytes) {
        if (!Supported || RoomFrame.Read(bytes) is not { } view ||
            view.Room != _room || view.Room != _net.UpdateManager.Room ||
            view.Membership != _net.UpdateManager.Population?.Revision ||
            view.Sequence > _query || view.Sequence <= (View?.Sequence ?? 0)) return;
        View = view;
        if (_pendingReady == (view.Ready[view.Self] ? 1 : 2)) _pendingReady = 0;
        for (var i = 0; i < RoomFrame.Flags.Length; i++) {
            if ((view.Committed & (1 << i)) != 0) Remember(RoomFrame.Flags[i]);
        }
        var now = Time.unscaledTime;
        if (_scene == null || now < _stableAt || global::GameManager.instance.IsInSceneTransition) return;
        var previous = new HashSet<ushort>(_suspects);
        _suspects.Clear();
        _missing.Clear();
        foreach (var id in view.Alive) {
            if (_entities.HasLiveActor(id)) continue;
            _suspects.Add(id);
            if (!previous.Contains(id)) continue;
            _missing.Add(id);
            if (_limit.Allow(_scene, "actor/" + id, now))
                UiManager.InternalChatBox.AddMessage(UiManager.Label("missingActor", id));
        }
    }

    private void Remember(string key) {
        if (_committed.Add(key)) _expected.Add(key, 1);
    }


    internal void Observe(ushort index, byte[] value) {
        if (value is [1] && SaveDataMapping.Instance.PlayerDataIndices.TryGetValue(index, out var key) &&
            System.Array.IndexOf(RoomFrame.Flags, key) >= 0) Remember(key);
    }

    internal void Clear() {
        View = null;
        _net = null;
        _entities = null;
        Settings = null;
        _query = 0;
        _pendingReady = 0;
        _room = default;
        _suspects.Clear();
        _missing.Clear();
        _committed.Clear();
        _expected.Clear();
        _scene = null;
        _limit.Clear();
        _tracker.Clear();
    }

    // Read the same bounded sample as /desync. The chat canvas is hidden
    // while paused, so present counts here and leave raw IDs to the command.
    internal string Summary() {
        if (View == null || _scene == null || Time.unscaledTime < _stableAt ||
            _room != _net.UpdateManager.Room || global::GameManager.instance.IsInSceneTransition)
            return UiManager.Label("progressWaiting");

        var absent = 0;
        foreach (var key in _committed)
            if (!PlayerData.instance.GetBoolInternal(key)) absent++;
        return UiManager.Label("progressSummary", _committed.Count, absent, _missing.Count);
    }

    internal void Sample(bool admitted, bool details) {
        var gm = global::GameManager.instance;
        var now = Time.unscaledTime;
        var scene = admitted && gm.HasFinishedEnteringScene && !gm.IsInSceneTransition ? UnityEngine.SceneManagement.SceneManager.GetActiveScene().name : null;
        var room = admitted && Supported ? _net.UpdateManager.Room : default;
        if (View != null && View.Membership != _net.UpdateManager.Population?.Revision) View = null;
        if (_scene != scene || room != _room) {
            View = null;
            _room = room;
            _suspects.Clear();
            _missing.Clear();
            _scene = scene;
            _tracker.Clear();
            _stableAt = _next = now + 5f;
        }
        if (string.IsNullOrEmpty(scene) || now < _stableAt) {
            if (details) UiManager.InternalChatBox.AddMessage(UiManager.Label("progressWaiting"));
            return;
        }
        if (!details && now < _next) return;
        Query();
        if (details) {
            UiManager.InternalChatBox.AddMessage(UiManager.Label("progressCheck", _committed.Count));
            foreach (var id in _missing)
                UiManager.InternalChatBox.AddMessage(UiManager.Label("missingActor", id));
            foreach (var key in _committed) {
                if (!PlayerData.instance.GetBoolInternal(key))
                    UiManager.InternalChatBox.AddMessage(UiManager.Label("progressMissing", key));
            }
            return;
        }

        _next = now + 2f;
        _actual.Clear();
        foreach (var key in _committed) _actual.Add(key, PlayerData.instance.GetBoolInternal(key) ? 1 : 0);
        _tracker.Compare(0, scene, _expected, _actual, false, now, _different);
        if (_different.Count == 0) return;
        foreach (var key in _committed) {
            if (_different.Contains(StateDigest.BucketOf(key)) && !PlayerData.instance.GetBoolInternal(key) &&
                _limit.Allow(scene, key, now)) {
                Logger.Warn($"[ProgressCheck] missing {key} in {scene}");
                UiManager.InternalChatBox.AddMessage(UiManager.Label("progressMissing", key));
            }
        }
    }
}
