// Adapted from HKMultiplayerMOD 999e9563 Session (MIT), copyright 2026 Yesid Robayo.
// See docs/licenses/HKMultiplayerMOD.txt. No separate digest wire or repair messages.
using System;
using System.Collections.Generic;

namespace Hkmp.Game.Client.Save;

internal readonly struct DigestEntry {
    public readonly string Key;
    public readonly int Value;

    public DigestEntry(string key, int value) {
        Key = key;
        Value = value;
    }
}

internal sealed class StateDigest {
    public const int BucketCount = 32;

    public const int MaxDetailEntries = 64;

    public readonly ulong[] Sums = new ulong[BucketCount];

    public ulong Total;

    public int Count;

    public void Clear() {
        Array.Clear(Sums, 0, Sums.Length);
        Total = 0;
        Count = 0;
    }

    public void Add(string key, int value) {
        unchecked {
            var keyHash = KeyHash(key);
            var hash = EntryHash(keyHash, value);
            Sums[(int) (keyHash % BucketCount)] += hash;
            Total += hash;
            Count++;
        }
    }

    public void CopyFrom(StateDigest other) {
        Array.Copy(other.Sums, Sums, BucketCount);
        Total = other.Total;
        Count = other.Count;
    }

    public void DifferentBuckets(StateDigest other, List<int> into) {
        into.Clear();
        for (var i = 0; i < BucketCount; i++) {
            if (Sums[i] != other.Sums[i]) {
                into.Add(i);
            }
        }
    }

    private static ulong Fmix(ulong x) {
        unchecked {
            x ^= x >> 33;
            x *= 0xff51afd7ed558ccdUL;
            x ^= x >> 33;
            x *= 0xc4ceb9fe1a85ec53UL;
            x ^= x >> 33;
            return x;
        }
    }

    public static ulong KeyHash(string key) {
        unchecked {
            var hash = 14695981039346656037UL;
            foreach (var c in key ?? string.Empty) {
                hash = (hash ^ c) * 1099511628211UL;
            }

            return Fmix(hash);
        }
    }

    public static ulong EntryHash(ulong keyHash, int value) {
        unchecked {
            return Fmix(keyHash ^ (0x9E3779B97F4A7C15UL * (uint) value + 0x632BE59BD9B4E019UL));
        }
    }

    public static int BucketOf(string key) => (int) (KeyHash(key) % BucketCount);

    public static void EntriesOfBucket(List<DigestEntry> all, int bucket, List<DigestEntry> into) {
        into.Clear();
        foreach (var entry in all) {
            if (BucketOf(entry.Key) == bucket) {
                into.Add(entry);
            }
        }

        into.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
    }
}
