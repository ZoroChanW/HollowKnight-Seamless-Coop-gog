using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker.Actions;
using Modding;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

// Occupied-scene materialization sources. Native objects can be destroyed by Die.
// Capture the authored object before HKMP creates a corpse, replica or dynamic child.
internal sealed class OrdinarySpawns {
    private sealed class Source {
        internal GameObject Template;
        internal Transform Parent;
        internal string Name;
        internal PersistentBoolData NativeKey;
    }
    private GameObject _storage;
    private readonly Dictionary<ushort, Source> _sources = new();
    private readonly Dictionary<GameObject, ushort> _originals = new();
    private readonly HashSet<string> _ambiguousKeys = new();

    // Activate Infected selects the direct children of each population on
    // the next frame, after scene capture and before most role assignments.
    internal static PlayMakerFSM InfectionSelector(GameObject enemy) {
        var parent = enemy.transform.parent;
        return parent ? PlayMakerFSM.FindFsmOnGameObject(parent.gameObject, "Activate Infected") : null;
    }

    // The clear branch can enable individual children (Activated) or
    // the whole group (Activate). Neither is a wave in the battle.
    internal static PlayMakerFSM CompletedSelector(GameObject enemy) {
        var parent = enemy.transform.parent;
        return parent && parent.name == "Completed" && parent.parent
            ? PlayMakerFSM.FindFsmOnGameObject(parent.parent.gameObject, "Battle Control") : null;
    }

    internal void Capture(Scene scene, OrdinaryArena arena) {
        if (Constants.GAME_VERSION != "1.5.12620" ||
            !OrdinarySpawnCatalog.Paths.TryGetValue(scene.name, out var paths)) return;
        var candidates = new Dictionary<ushort, GameObject>();
        foreach (var root in scene.GetRootGameObjects()) {
            foreach (var health in root.GetComponentsInChildren<HealthManager>(true)) {
                var original = health.gameObject;
                // The authored catalog also covers passive enemies. Selecting
                // player targets is independent of retaining their wounds.
                if (!original.activeInHierarchy && !InfectionSelector(original) && !CompletedSelector(original) ||
                    !EntityRegistry.TryGetEntry(original, out _) ||
                    arena?.Contains(health) == true) continue;
                var item = original.GetComponent<PersistentBoolItem>();
                if (item && !item.semiPersistent) continue;
                var path = original.name;
                for (var parent = original.transform.parent; parent; parent = parent.parent) path = parent.name + "/" + path;
                if (!paths.TryGetValue(path, out var fileId)) {
                    // Identical hierarchy names in the pinned file are disambiguated by authored local pose.
                    var pos = original.transform.localPosition;
                    var qualified = System.FormattableString.Invariant($"{path}@{Mathf.RoundToInt(pos.x * 1000)},{Mathf.RoundToInt(pos.y * 1000)},{Mathf.RoundToInt(pos.z * 1000)}");
                    if (!paths.TryGetValue(qualified, out fileId)) continue;
                }
                var id = (ushort)(OrdinarySpawnCatalog.Authored | fileId);
                candidates[id] = candidates.ContainsKey(id) ? null : original;
            }
        }
        // One-time defenders removed by the cleared branch are encounter
        // property. A distinct post-clear enemy keeps its own native identity.
        foreach (var root in scene.GetRootGameObjects()) {
            var battle = root.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Battle Control");
            var cleared = battle?.Fsm.GetState("Activate");
            if (cleared == null) continue;
            foreach (var destroy in cleared.Actions.OfType<DestroyObject>()) {
                var target = destroy.gameObject;
                var name = battle.FsmStates.SelectMany(state => state.Actions).OfType<FindGameObject>()
                    .FirstOrDefault(action => action.store.Name == target.Name)?.objectName.Value;
                foreach (var pair in candidates.Where(p => p.Value && (target.Value
                             ? p.Value == target.Value : p.Value.name == name)).ToArray())
                    candidates.Remove(pair.Key);
            }
        }
        foreach (var pair in candidates) {
            var original = pair.Value;
            if (!original) continue;
            if (!_storage) {
                _storage = new GameObject("HKMP ordinary spawn templates");
                _storage.SetActive(false);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_storage, scene);
            }
            var item = original.GetComponent<PersistentBoolItem>();
            if (item) ReflectionHelper.CallMethod(item, "SetMyID");
            var template = Object.Instantiate(original, _storage.transform, false);
            _sources.Add(pair.Key, new Source { Template = template, Parent = original.transform.parent, Name = original.name, NativeKey = item ? item.persistentBoolData : null });
            _originals.Add(original, pair.Key);
        }
        foreach (var group in _sources.Values.Where(s => s.NativeKey != null).GroupBy(s => s.NativeKey.id)) {
            if (group.Count() > 1) _ambiguousKeys.Add(group.Key);
        }
    }

    // A single short-name death cannot select between distinct authored
    // lives. Only the room baseline knows which one to suppress or wound.
    internal bool AmbiguousDeath(PersistentBoolItem item) =>
        _ambiguousKeys.Count > 0 && item.semiPersistent && _storage && item.gameObject.scene == _storage.scene &&
        _ambiguousKeys.Contains(item.GetId()) && item.TryGetComponent<HealthManager>(out _) &&
        SceneData.instance.FindMyState(item.persistentBoolData)?.activated == true;

    internal bool IsTemplate(GameObject obj) => _storage && obj.transform.IsChildOf(_storage.transform);
    internal ushort? Binding(GameObject obj) => _originals.TryGetValue(obj, out var id) ? id : null;
    internal int FullHp(ushort id) => _sources[id].Template.GetComponent<HealthManager>().hp;
    internal bool Has(ushort id) => _sources.ContainsKey(id);
    internal void ClearNativeDeath(ushort id) {
        var native = _sources[id].NativeKey;
        if (native == null) return;
        var saved = SceneData.instance.FindMyState(native);
        if (saved != null && saved.semiPersistent) saved.activated = false;
    }

    internal GameObject Materialize(ushort id) {
        var source = _sources[id];
        var original = Object.Instantiate(source.Template, _storage.transform, false);
        original.name = source.Name;
        original.transform.SetParent(source.Parent, false);
        Logger.Info($"[T18] materialize scene={original.scene.name} id={id} object={original.GetInstanceID()} hp={original.GetComponent<HealthManager>().hp}");
        return original;
    }
    internal void Clear() {
        _ambiguousKeys.Clear();
        _originals.Clear();
        _sources.Clear();
        if (_storage) Object.Destroy(_storage);
        _storage = null;
    }
}
