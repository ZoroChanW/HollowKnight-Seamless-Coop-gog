using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Game.Client.Entity;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityScenes = UnityEngine.SceneManagement.SceneManager;

namespace Hkmp.Game.Client.Save;

internal sealed class FixedLoot {
    private readonly Dictionary<ushort, byte> _collected = new();
    private readonly Dictionary<ushort, byte> _pending = new();
    private readonly Dictionary<ushort, byte> _legacy = new();
    private readonly Dictionary<ushort, int> _shown = new();
    private readonly Dictionary<ushort, HashSet<Transform>> _strikers = new();
    private readonly Dictionary<GeoControl, ushort> _coins = new();
    private List<GeoControl> _fling;
    private GeoControl _contact;
    private int _scene;
    private bool _restored;
    private float _retry;

    internal bool Enabled { get; private set; }

    internal void Admit(ushort index, byte state) => _legacy[index] = state;

    internal void Load(bool enabled, Dictionary<ushort, byte[]> save) {
        Enabled = enabled;
        _collected.Clear();
        _pending.Clear();
        _legacy.Clear();
        _shown.Clear();
        _coins.Clear();
        _retry = 0;
        _restored = false;
        if (!enabled) return;
        foreach (var entry in save) {
            if (entry.Value.Length != 1) continue;
            if (FixedLootCatalog.Receipts.ContainsKey(entry.Key)) _collected[entry.Key] = entry.Value[0];
            if (FixedLootCatalog.Legacy.Contains(entry.Key)) _legacy[entry.Key] = entry.Value[0];
        }
    }

    internal void Register() {
        if (!Enabled) return;
        DropSeeds.Register();
        On.HutongGames.PlayMaker.Fsm.ProcessEvent += RockContact;
        On.HutongGames.PlayMaker.Actions.FlingObjectsFromGlobalPool.OnEnter += NativeFling;
        On.ObjectPool.Spawn_GameObject_Transform_Vector3_Quaternion += SpawnCoin;
        On.GeoControl.OnDisable += CoinDisabled;
        On.GeoControl.OnTriggerEnter2D += Contact;
        On.HeroController.AddGeo += Credit;
    }

    internal void Unregister() {
        DropSeeds.Unregister();
        On.HutongGames.PlayMaker.Fsm.ProcessEvent -= RockContact;
        On.HutongGames.PlayMaker.Actions.FlingObjectsFromGlobalPool.OnEnter -= NativeFling;
        On.ObjectPool.Spawn_GameObject_Transform_Vector3_Quaternion -= SpawnCoin;
        On.GeoControl.OnDisable -= CoinDisabled;
        On.GeoControl.OnTriggerEnter2D -= Contact;
        On.HeroController.AddGeo -= Credit;
        Enabled = false;
        _strikers.Clear();
        _coins.Clear();
    }

    internal Dictionary<ushort, byte> WalletReceipts() {
        _retry = Time.realtimeSinceStartup + 0.5f;
        return _pending.Count == 0 ? null : new Dictionary<ushort, byte>(_pending);
    }

    internal bool NeedsWalletRetry => _pending.Count != 0 && Time.realtimeSinceStartup >= _retry;

    internal void Acknowledge(ushort key, byte value) {
        _collected[key] = System.Math.Max(value, _collected.GetValueOrDefault(key));
        if (_pending.TryGetValue(key, out var pending) && pending <= value) _pending.Remove(key);
    }

    private void EnterScene() {
        var scene = UnityScenes.GetActiveScene().handle;
        if (_scene == scene) return;
        _scene = scene;
        _shown.Clear();
        _strikers.Clear();
        foreach (var coin in _coins.Keys.ToArray())
            if (coin && coin.gameObject.activeInHierarchy) coin.gameObject.Recycle();
        _coins.Clear();
        _restored = false;
    }

    internal static int Denomination(GameObject prefab) => prefab ? prefab.name switch {
        "Geo Small" => 0, "Geo Med" => 1, "Geo Large" => 2, _ => -1
    } : -1;

    private static bool Source(HutongGames.PlayMaker.Fsm fsm, out FixedLootSource source) {
        source = null;
        if (!fsm.GameObject || fsm.GameObject.scene != UnityScenes.GetActiveScene()) return false;
        var key = new PersistentItemKey { Id = fsm.GameObject.name,
            SceneName = global::GameManager.GetBaseSceneName(fsm.GameObject.scene.name) };
        return FixedLootCatalog.ByObject.TryGetValue(key, out source) &&
            fsm.Name == (source.IsRock ? "Geo Rock" : "Chest Control");
    }

    // O9: HKMP already plays each admitted swing. The native rock ignores the second
    // Knight during its jitter, while one slash can send TAKE DAMAGE more than once.
    // Reopen only that Knight's contact through the original Check If Nail transition.
    private void RockContact(On.HutongGames.PlayMaker.Fsm.orig_ProcessEvent orig, HutongGames.PlayMaker.Fsm fsm,
        FsmEvent evt, FsmEventData data) {
        if (evt?.Name == "TAKE DAMAGE" && fsm.Name == "Geo Rock" &&
            data?.SentByFsm is { Name: "damages_enemy" } sender && sender.GameObject &&
            sender.GameObject.transform.parent is { name: "Attacks" } attacks && Source(fsm, out var source)) {
            EnterScene();
            if (fsm.ActiveStateName is "Idle" or "Gleam") {
                if (!_strikers.TryGetValue(source.WorldIndex, out var group))
                    _strikers[source.WorldIndex] = group = new HashSet<Transform>();
                group.Clear();
                group.Add(attacks);
            } else if (fsm.ActiveStateName is "Hit Right" or "Hit Left" or "Hit Down" or "Return Left" &&
                       fsm.Variables.GetFsmInt("Hits").Value > 0 &&
                       _strikers.TryGetValue(source.WorldIndex, out var prior) && prior.Add(attacks)) {
                fsm.SetState("Idle");
            }
        }
        orig(fsm, evt, data);
    }

    private int Limit(FixedLootSource source, int state, int denomination, string action) =>
        source.Limit(state, _legacy.TryGetValue(source.LegacyIndex, out var prior) ? prior : source.InitialState,
            denomination, action == "Hit");

    private int Shown(ushort key) => _shown.TryGetValue(key, out var shown) ? shown : _collected.GetValueOrDefault(key);

    // The same scoped pool activation capture used by OwnedSpellEmissions. A
    // pooled object is bound only for this native emission, and never across recycle.
    private void NativeFling(On.HutongGames.PlayMaker.Actions.FlingObjectsFromGlobalPool.orig_OnEnter orig,
        FlingObjectsFromGlobalPool action) {
        var prefab = action.gameObject?.Value;
        var denomination = Denomination(prefab);
        var chips = prefab && prefab.name == "Particle Rock Small" && action.Fsm.Name == "Geo Rock";
        if (denomination < 0 && !chips) {
            orig(action);
            return;
        }
        if (!Source(action.Fsm, out var source) || !chips && action.State.Name is not ("Hit" or "Destroy" or "Spawn Items")) {
            orig(action);
            return;
        }
        if (chips) {
            SeedNative(orig, action, source, action.Fsm.Variables.GetFsmInt("Hits").Value);
            return;
        }
        EnterScene();
        var state = !source.IsRock ? 1 : action.State.Name == "Destroy" ? 0 : action.Fsm.Variables.GetFsmInt("Hits").Value - 1;
        var limit = Limit(source, state, denomination, action.State.Name);
        var batch = new List<GeoControl>();
        var previous = _fling;
        _fling = batch;
        try { SeedNative(orig, action, source, state); }
        finally { _fling = previous; }
        var key = (ushort)(source.FirstReceipt + denomination);
        foreach (var coin in batch) {
            if (Shown(key) < limit) Bind(coin, key);
            else coin.gameObject.Recycle();
        }
    }

    private static void SeedNative(On.HutongGames.PlayMaker.Actions.FlingObjectsFromGlobalPool.orig_OnEnter orig,
        FlingObjectsFromGlobalPool action, FixedLootSource source, int release) =>
        DropSeeds.SeededAction(source.FirstReceipt, action, release, () => orig(action));

    private void Bind(GeoControl coin, ushort key) {
        _shown[key] = Shown(key) + 1;
        _coins[coin] = key;
    }

    private GameObject SpawnCoin(On.ObjectPool.orig_Spawn_GameObject_Transform_Vector3_Quaternion orig,
        GameObject prefab, Transform parent, Vector3 position, Quaternion rotation) {
        var instance = DropSeeds.Spawn(orig, prefab, parent, position, rotation);
        if (_fling != null && instance && instance.activeInHierarchy && instance.TryGetComponent<GeoControl>(out var coin))
            _fling.Add(coin);
        return instance;
    }

    private void CoinDisabled(On.GeoControl.orig_OnDisable orig, GeoControl coin) {
        orig(coin);
        _coins.Remove(coin);
    }

    private void Contact(On.GeoControl.orig_OnTriggerEnter2D orig, GeoControl coin, Collider2D other) {
        var previous = _contact;
        _contact = coin;
        try { orig(coin, other); }
        finally { _contact = previous; }
    }

    private void Credit(On.HeroController.orig_AddGeo orig, HeroController hero, int amount) {
        if (_contact && _coins.TryGetValue(_contact, out var key)) {
            _coins.Remove(_contact);
            var count = checked((byte)(_collected.GetValueOrDefault(key) + 1));
            _collected[key] = _pending[key] = count;
            _retry = 0;
        }
        orig(hero, amount);
    }

    internal void RestoreRoom() {
        if (!Enabled) return;
        EnterScene();
        if (_restored || !HeroController.instance || !HeroController.instance.acceptingInput) return;
        _restored = true;
        foreach (var fsm in UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)) {
            if (fsm.FsmName is not ("Geo Rock" or "Chest Control") || !Source(fsm.Fsm, out var source)) continue;
            if (source.IsRock) {
                var hits = SceneData.instance.FindMyState(new GeoRockData { id = source.Id, sceneName = source.Scene })?.hitsLeft ?? source.Hits;
                if (!source.HasRelease(hits)) continue;
                // Replay the authored batches in order, skipping already claimed denominations.
                for (var left = source.Hits - 1; left >= hits; left--) RestoreFlings(fsm, source, "Hit", left);
                if (hits == 0) RestoreFlings(fsm, source, "Destroy", 0);
            } else if (fsm.ActiveStateName == "Activated") {
                RestoreFlings(fsm, source, "Spawn Items", 1);
            }
        }
    }

    private void RestoreFlings(PlayMakerFSM fsm, FixedLootSource source, string state, int release) {
        // Reuse the authored prefab, offset, forces and density. Only uncollected
        // denominations are instantiated and the source FSM remains in its native load state.
        foreach (var fling in fsm.Fsm.GetState(state).Actions.OfType<FlingObjectsFromGlobalPool>()) {
            var denomination = Denomination(fling.gameObject?.Value);
            if (denomination < 0 || !fling.Enabled) continue;
            var key = (ushort)(source.FirstReceipt + denomination);
            var missing = Limit(source, release, denomination, state) - Shown(key);
            if (missing <= 0) continue;
            var config = new FlingUtils.Config { Prefab = fling.gameObject.Value, AmountMin = missing, AmountMax = missing,
                SpeedMin = fling.speedMin.Value, SpeedMax = fling.speedMax.Value, AngleMin = fling.angleMin.Value,
                AngleMax = fling.angleMax.Value, OriginVariationX = fling.originVariationX.Value, OriginVariationY = fling.originVariationY.Value };
            var spawnAt = fling.spawnPoint.Value ? fling.spawnPoint.Value.transform : fsm.transform;
            var offset = fling.position.IsNone ? Vector3.zero : fling.position.Value;
            DropSeeds.SeededAction(source.FirstReceipt, fling, release, () => {
                foreach (var coin in FlingUtils.SpawnAndFling(config, spawnAt, offset)) Bind(coin.GetComponent<GeoControl>(), key);
            });
        }
    }
}
