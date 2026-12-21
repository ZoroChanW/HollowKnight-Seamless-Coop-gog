// Adapted from HKMultiplayerMOD Game/Scene/DropSeeds.cs and ScenePaths.cs
// (Yesid Robayo, MIT). Revisions and notice in THIRD_PARTY.md.
using System;
using Hkmp.Game.Client.Entity.Component;
using Hkmp.Game.Client.Save;
using HutongGames.PlayMaker.Actions;
using Modding;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Seed the native launch only. Death, damage, Essence and pickup retain their own rolls.
/// A snapshot or authored release identifies the batch even after a change of authority.
/// </summary>
internal static class DropSeeds {
    private static bool _launching;

    internal static void Register() {
        On.FlingUtils.SpawnAndFling += Fling;
        On.Breakable.Break += Break;
    }

    internal static void Unregister() {
        On.FlingUtils.SpawnAndFling -= Fling;
        On.Breakable.Break -= Break;
    }

    internal static Hkmp.Math.Vector2 Origin(HealthManager enemy) {
        // Crawlids and Tiktiks drop Geo without participating in player targeting.
        if (ReflectionHelper.GetField<HealthManager, int>(enemy, "smallGeoDrops") <= 0 &&
            ReflectionHelper.GetField<HealthManager, int>(enemy, "mediumGeoDrops") <= 0 &&
            ReflectionHelper.GetField<HealthManager, int>(enemy, "largeGeoDrops") <= 0) return null;
        var point = enemy.transform.TransformPoint(ReflectionHelper.GetField<HealthManager, Vector3>(enemy, "effectOrigin"));
        return new Hkmp.Math.Vector2(point.x, point.y);
    }

    private static GameObject[] Fling(On.FlingUtils.orig_SpawnAndFling orig, FlingUtils.Config config,
        Transform point, Vector3 offset) {
        var denomination = FixedLoot.Denomination(config.Prefab);
        if (denomination < 0 || !point || !point.TryGetComponent<HealthManager>(out var health) ||
            HealthManagerComponent.DropKey(health, out var origin) is not { } key) return orig(config, point, offset);
        if (origin != null) {
            // FlingUtils takes a world-space origin when its transform is null.
            offset = new Vector3(origin.X, origin.Y, point.TransformPoint(offset).z);
            point = null;
        }
        return SeededFling(orig, config, point, offset, key, denomination);
    }

    private static GameObject[] SeededFling(On.FlingUtils.orig_SpawnAndFling orig, FlingUtils.Config config,
        Transform point, Vector3 offset, uint key, int denomination) {
        GameObject[] spawned = null;
        Seeded(key, denomination, () => spawned = orig(config, point, offset));
        return spawned;
    }

    // The FSM activates the coin before sampling its offsets. FlingUtils does it after.
    // Keep all activation draws (including Gathering Swarm's wait) out of both launch streams.
    internal static GameObject Spawn(On.ObjectPool.orig_Spawn_GameObject_Transform_Vector3_Quaternion orig,
        GameObject prefab, Transform parent, Vector3 position, Quaternion rotation) {
        if (!_launching || FixedLoot.Denomination(prefab) < 0) return orig(prefab, parent, position, rotation);
        var saved = Random.state;
        try { return orig(prefab, parent, position, rotation); }
        finally { Random.state = saved; }
    }

    private static void Break(On.Breakable.orig_Break orig, Breakable self, float min, float max, float impact) {
        // Only static debris. Other breakables select a spawn or forward gameplay events.
        if (self.gameObject.scene.buildIndex < 0 || self.GetType() != typeof(Breakable) ||
            self.flingObjectRegister is { Length: > 0 } || self.containingParticles is { Length: > 0 } ||
            ReflectionHelper.GetField<Breakable, GameObject>(self, "hitEventReciever") ||
            ReflectionHelper.GetField<Breakable, bool>(self, "forwardBreakEvent")) {
            orig(self, min, max, impact);
            return;
        }
        SeededBreak(orig, self, min, max, impact);
    }

    private static void SeededBreak(On.Breakable.orig_Break orig, Breakable self, float min, float max, float impact) {
        // Authored pose survives sibling destruction. Do not hash an instance ID or a live sibling index.
        var position = self.transform.position;
        var key = Fnv(self.name, (uint)self.gameObject.scene.buildIndex);
        key = Mix(key, (uint)Mathf.RoundToInt(position.x * 1000));
        key = Mix(key, (uint)Mathf.RoundToInt(position.y * 1000));
        Seeded(key, 0, () => orig(self, min, max, impact));
    }

    internal static uint EnemyKey(string scene, ushort id, uint epoch, uint revision) =>
        Mix(Mix(Mix(Fnv(scene), id), epoch), revision);

    internal static void SeededAction(ushort source, FlingObjectsFromGlobalPool action, int release, System.Action run) {
        var key = Fnv(action.State.Name, source);
        key = Mix(key, (uint)Array.IndexOf(action.State.Actions, action));
        Seeded(key, release, run);
    }

    private static uint Mix(uint key, uint value) => unchecked((key ^ value) * 16777619u);

    internal static uint Fnv(string text, uint hash = 2166136261u) {
        foreach (var c in text) hash = Mix(hash, c);
        return hash;
    }

    private static void Seeded(uint key, int count, System.Action run) {
        var saved = Random.state;
        var previous = _launching;
        Random.InitState(unchecked((int)(key * 31u + (uint)count)));
        _launching = true;
        try {
            run();
        } finally {
            _launching = previous;
            Random.state = saved;
        }
    }
}
