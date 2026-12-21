// Adapted from HKMultiplayerMOD 999e9563 Session (MIT), copyright 2026 Yesid Robayo.
// See docs/licenses/HKMultiplayerMOD.txt. No separate digest wire or repair messages.
using System;
using System.Collections.Generic;

namespace Hkmp.Game.Client.Save;

internal sealed class DesyncTracker {
    public const float RequestBackoff = 30f;

    private sealed class PlayerState {
        public string Scene = string.Empty;
        public readonly bool[] Suspect = new bool[StateDigest.BucketCount];
        public readonly float[] LastRequest = new float[StateDigest.BucketCount];

        public PlayerState() {
            ResetRequests();
        }

        public void ResetRequests() {
            for (var i = 0; i < LastRequest.Length; i++) {
                LastRequest[i] = float.NegativeInfinity;
            }
        }
    }

    private readonly Dictionary<ushort, PlayerState> _players = new();
    private readonly List<int> _different = new();

    public void Compare(ushort player, string scene, StateDigest host, StateDigest guest, bool force, float now,
        List<int> request) {
        request.Clear();
        if (!_players.TryGetValue(player, out var state)) {
            state = new PlayerState();
            _players[player] = state;
        }

        if (state.Scene != scene) {
            state.Scene = scene;
            Array.Clear(state.Suspect, 0, state.Suspect.Length);
            state.ResetRequests();
        }

        host.DifferentBuckets(guest, _different);
        var next = new bool[StateDigest.BucketCount];
        foreach (var bucket in _different) {
            next[bucket] = true;
            if (request.Count >= 8) {
                continue;
            }

            var confirmed = force || state.Suspect[bucket];
            if (confirmed && (force || now - state.LastRequest[bucket] >= RequestBackoff)) {
                request.Add(bucket);
                state.LastRequest[bucket] = now;
            }
        }

        for (var i = 0; i < StateDigest.BucketCount; i++) {
            state.Suspect[i] = next[i];
            if (!next[i]) {
                state.LastRequest[i] = float.NegativeInfinity;
            }
        }
    }

    public void Forget(ushort player) => _players.Remove(player);

    public void Clear() => _players.Clear();
}

internal sealed class DesyncWarnLimiter {
    public const int MaxPerMinute = 6;

    public const float RepeatAfter = 600f;

    private const int MaxRemembered = 512;

    private readonly Dictionary<string, float> _last = new();
    private readonly Queue<float> _recent = new();

    public bool Allow(string scene, string key, float now) {
        while (_recent.Count > 0 && now - _recent.Peek() >= 60f) {
            _recent.Dequeue();
        }

        if (_recent.Count >= MaxPerMinute) {
            return false;
        }

        var id = scene + "\n" + key;
        if (_last.TryGetValue(id, out var before) && now - before < RepeatAfter) {
            return false;
        }

        if (_last.Count >= MaxRemembered) {
            _last.Clear();
        }

        _last[id] = now;
        _recent.Enqueue(now);
        return true;
    }

    public void Clear() {
        _last.Clear();
        _recent.Clear();
    }
}

internal readonly struct DesyncDifference {
    public readonly string Key;
    public readonly int? Host;
    public readonly int? Guest;

    public DesyncDifference(string key, int? host, int? guest) {
        Key = key;
        Host = host;
        Guest = guest;
    }
}

internal static class DesyncDiff {
    public static List<DesyncDifference> Compare(List<DigestEntry> host, List<DigestEntry> guest, bool truncated) {
        var result = new List<DesyncDifference>();
        var guestByKey = new Dictionary<string, int>(guest.Count);
        foreach (var entry in guest) {
            guestByKey[entry.Key] = entry.Value;
        }

        var limit = truncated && guest.Count > 0 ? guest[guest.Count - 1].Key : null;
        var hostKeys = new HashSet<string>();
        foreach (var entry in host) {
            if (limit != null && string.CompareOrdinal(entry.Key, limit) > 0) {
                continue;
            }

            hostKeys.Add(entry.Key);
            if (!guestByKey.TryGetValue(entry.Key, out var theirs)) {
                result.Add(new DesyncDifference(entry.Key, entry.Value, null));
            } else if (theirs != entry.Value) {
                result.Add(new DesyncDifference(entry.Key, entry.Value, theirs));
            }
        }

        foreach (var entry in guest) {
            if (!hostKeys.Contains(entry.Key)) {
                result.Add(new DesyncDifference(entry.Key, null, entry.Value));
            }
        }

        return result;
    }
}
