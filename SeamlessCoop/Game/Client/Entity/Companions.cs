// Adapted from HKMultiplayerMOD f982e76b, Game/Players/Companions.cs
// and HeroEffectTemplates.Strip, Yesid Robayo, MIT (see THIRD_PARTY.md).
using System;
using System.Collections.Generic;
using System.IO;
using Hkmp.Networking.Packet.Data;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hkmp.Game.Client.Entity;

internal sealed class CompanionTemplates {
    public const int MaxParts = PartnerData.MaxParts;

    internal sealed class Kind {
        public GameObject Prefab;

        public GameObject Template;

        public string[] PartPaths;
    }

    public readonly List<Kind> Kinds = new();
    private readonly Dictionary<GameObject, int> _kindByPrefab = new();
    private readonly List<tk2dSpriteCollectionData> _collections = new();
    private readonly Dictionary<tk2dSpriteCollectionData, byte> _collectionIndex = new();
    private readonly Dictionary<string, byte> _collectionByName = new();

    private static readonly string[] SpawnerFsms = {
        "Hatchling Spawn", "Weaverling Control", "Spawn Grimmchild",
        OrbitShieldSpawner
    };

    public CompanionTemplates(HeroController hero, Transform holder) {
        var charmEffects = hero.transform.Find("Charm Effects");
        if (charmEffects != null) {
            foreach (var fsmName in SpawnerFsms) {
                AddSpawnsOf(FSMUtility.LocateFSM(charmEffects.gameObject, fsmName), holder, depth: 0);
            }
        }

    }

    private void AddSpawnsOf(PlayMakerFSM fsm, Transform holder, int depth) {
        if (fsm == null) {
            return;
        }

        foreach (var state in fsm.FsmStates) {
            foreach (var action in state.Actions) {
                var prefab = action is SpawnObjectFromGlobalPool spawn ? spawn.gameObject?.Value : null;
                if (prefab == null || _kindByPrefab.ContainsKey(prefab) || prefab.GetComponentInChildren<tk2dSprite>(true) == null) {
                    continue;
                }

                var copy = AddKind(prefab, holder);
                if (depth == 0) {
                    foreach (var child in copy.GetComponents<PlayMakerFSM>()) {
                        // Only deserialize the inactive copy. The authored pool
                        // prefab may never have initialized its action data.
                        child.Fsm.InitData();
                        AddSpawnsOf(child, holder, depth + 1);
                    }
                }
                Strip(copy, keepParticles: depth == 0 && fsm.FsmName == OrbitShieldSpawner);
            }
        }
    }

    private const string OrbitShieldSpawner = "Spawn Orbit Shield";

    private GameObject AddKind(GameObject prefab, Transform holder) {
        var sprites = prefab.GetComponentsInChildren<tk2dSprite>(true);
        var count = Mathf.Min(sprites.Length, MaxParts);
        var paths = new string[count];
        for (var i = 0; i < count; i++) {
            paths[i] = PathOf(sprites[i].transform, prefab.transform);
            AddCollection(sprites[i].Collection);
            var animator = sprites[i].GetComponent<tk2dSpriteAnimator>();
            if (animator != null && animator.Library != null) {
                foreach (var clip in animator.Library.clips) {
                    if (clip?.frames == null) {
                        continue;
                    }

                    foreach (var frame in clip.frames) {
                        AddCollection(frame?.spriteCollection);
                    }
                }
            }
        }

        var template = Object.Instantiate(prefab, holder, false);
        template.name = prefab.name;

        _kindByPrefab[prefab] = Kinds.Count;
        Kinds.Add(new Kind { Prefab = prefab, Template = template, PartPaths = paths });
        return template;
    }

    internal static void Strip(GameObject root, bool keepParticles) {
        foreach (var node in root.GetComponentsInChildren<Transform>(true)) {
            var components = node.GetComponents<UnityEngine.Component>();
            for (var pass = 0; pass < 2; pass++) {
                for (var i = components.Length - 1; i >= 0; i--) {
                    var component = components[i];
                    if (component == null || (component is MonoBehaviour) != (pass == 0) ||
                        component is Transform or MeshFilter or MeshRenderer or SpriteRenderer or tk2dBaseSprite ||
                        keepParticles && component is ParticleSystem or ParticleSystemRenderer) {
                        continue;
                    }

                    Object.DestroyImmediate(component);
                }
            }

            // Sin etiqueta de ataque: aunque ya no choca, nada debe tomarlo por un ataque del caballero
            node.gameObject.tag = "Untagged";
        }
    }

    private void AddCollection(tk2dSpriteCollectionData collection) {
        if (collection == null || _collectionIndex.ContainsKey(collection) || _collections.Count >= byte.MaxValue) {
            return;
        }

        var index = (byte) _collections.Count;
        _collections.Add(collection);
        _collectionIndex[collection] = index;
        _collectionByName[collection.spriteCollectionName ?? string.Empty] = index;
    }

    private static string PathOf(Transform node, Transform root) {
        var path = string.Empty;
        for (var t = node; t != null && t != root; t = t.parent) {
            path = path.Length == 0 ? t.name : t.name + "/" + path;
        }

        return path;
    }

    public bool TryGetKind(GameObject prefab, out int kind) => _kindByPrefab.TryGetValue(prefab, out kind);

    public byte IndexOf(tk2dSpriteCollectionData collection) {
        if (collection == null) {
            return byte.MaxValue;
        }

        if (_collectionIndex.TryGetValue(collection, out var index)) {
            return index;
        }

        if (!_collectionByName.TryGetValue(collection.spriteCollectionName ?? string.Empty, out index)) {
            index = byte.MaxValue;
        }

        _collectionIndex[collection] = index;
        return index;
    }

    public tk2dSpriteCollectionData Collection(byte index) => index < _collections.Count ? _collections[index] : null;
}

internal struct CompanionSample {
    public byte Slot;

    public byte Generation;

    public byte Kind;
    public Vector3 Position;
    public float Rotation;
    public Vector2 Scale;

    public byte Visible;

    public byte Collection0, Collection1, Collection2, Collection3, Collection4, Collection5;
    public ushort Sprite0, Sprite1, Sprite2, Sprite3, Sprite4, Sprite5;

    public void SetPart(int part, byte collection, ushort sprite) {
        switch (part) {
            case 0: Collection0 = collection; Sprite0 = sprite; break;
            case 1: Collection1 = collection; Sprite1 = sprite; break;
            case 2: Collection2 = collection; Sprite2 = sprite; break;
            case 3: Collection3 = collection; Sprite3 = sprite; break;
            case 4: Collection4 = collection; Sprite4 = sprite; break;
            case 5: Collection5 = collection; Sprite5 = sprite; break;
        }
    }

    public void GetPart(int part, out byte collection, out ushort sprite) {
        switch (part) {
            case 0: collection = Collection0; sprite = Sprite0; break;
            case 1: collection = Collection1; sprite = Sprite1; break;
            case 2: collection = Collection2; sprite = Sprite2; break;
            case 3: collection = Collection3; sprite = Sprite3; break;
            case 4: collection = Collection4; sprite = Sprite4; break;
            default: collection = Collection5; sprite = Sprite5; break;
        }
    }

    public void Write(BinaryWriter writer) {
        writer.Write(Slot);
        writer.Write(Generation);
        writer.Write(Kind);
        writer.Write(Position.x);
        writer.Write(Position.y);
        writer.Write(Position.z);
        writer.Write((short) Mathf.RoundToInt(Mathf.Repeat(Rotation, 360f) * 100f - 18000f));
        writer.Write((short) Mathf.Clamp(Mathf.RoundToInt(Scale.x * 1000f), short.MinValue, short.MaxValue));
        writer.Write((short) Mathf.Clamp(Mathf.RoundToInt(Scale.y * 1000f), short.MinValue, short.MaxValue));
        writer.Write(Visible);
        for (var part = 0; part < CompanionTemplates.MaxParts; part++) {
            if ((Visible & (1 << part)) == 0) {
                continue;
            }

            GetPart(part, out var collection, out var sprite);
            writer.Write(collection);
            writer.Write(sprite);
        }
    }

    public void Read(BinaryReader reader) {
        Slot = reader.ReadByte();
        Generation = reader.ReadByte();
        Kind = reader.ReadByte();
        Position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        Rotation = (reader.ReadInt16() + 18000f) / 100f;
        Scale = new Vector2(reader.ReadInt16() / 1000f, reader.ReadInt16() / 1000f);
        Visible = reader.ReadByte();
        for (var part = 0; part < CompanionTemplates.MaxParts; part++) {
            if ((Visible & (1 << part)) != 0) {
                SetPart(part, reader.ReadByte(), reader.ReadUInt16());
            }
        }
    }
}

internal sealed class LocalCompanions {
    public const int MaxSlots = PartnerData.MaxCompanions;

    internal const int TickRate = 60;
    internal const int SendEveryTicks = 3;

    private const int EmptyRepeats = 3;

    private readonly GameObject[] _objects = new GameObject[MaxSlots];
    private readonly byte[] _kinds = new byte[MaxSlots];
    private readonly byte[] _generations = new byte[MaxSlots];
    private readonly tk2dSprite[][] _parts = new tk2dSprite[MaxSlots][];
    private readonly MeshRenderer[][] _renderers = new MeshRenderer[MaxSlots][];
    private readonly List<GameObject> _found = new();
    private CompanionTemplates _templates;
    private uint _lastSendTick;
    private int _emptySent = EmptyRepeats;

    // Include pets already alive on room admission.
    public void SetTemplates(CompanionTemplates templates) {
        if (templates == _templates) {
            return;
        }

        _templates = templates;
        for (var i = 0; i < MaxSlots; i++) {
            _objects[i] = null;
        }

        if (templates == null) {
            return;
        }

        for (var kind = 0; kind < templates.Kinds.Count; kind++) {
            ObjectPool.GetSpawned(templates.Kinds[kind].Prefab, _found, false);
            foreach (var spawned in _found) {
                Track(kind, spawned);
            }
        }

        _found.Clear();
    }

    public void OnPoolSpawn(GameObject prefab, GameObject spawned) {
        if (_templates != null && spawned != null && _templates.TryGetKind(prefab, out var kind)) {
            Track(kind, spawned);
        }
    }

    private void Track(int kind, GameObject spawned) {
        var free = -1;
        for (var i = 0; i < MaxSlots; i++) {
            if (_objects[i] == spawned) {
                return;
            }

            if (free < 0 && (_objects[i] == null || !ObjectPool.IsSpawned(_objects[i]))) {
                free = i;
            }
        }

        if (free < 0) {
            return;
        }

        var paths = _templates.Kinds[kind].PartPaths;
        var parts = _parts[free];
        if (parts == null || parts.Length != paths.Length) {
            parts = _parts[free] = new tk2dSprite[paths.Length];
            _renderers[free] = new MeshRenderer[paths.Length];
        }

        for (var p = 0; p < paths.Length; p++) {
            var node = paths[p].Length == 0 ? spawned.transform : spawned.transform.Find(paths[p]);
            parts[p] = node != null ? node.GetComponent<tk2dSprite>() : null;
            _renderers[free][p] = node != null ? node.GetComponent<MeshRenderer>() : null;
        }

        _objects[free] = spawned;
        _kinds[free] = (byte) kind;
        _generations[free]++;
    }

    public void Send(Action<ObservationId, Observation> send, uint visit) {
        var tick = (uint) (Time.unscaledTimeAsDouble * TickRate);
        if (_templates == null || tick - _lastSendTick < SendEveryTicks) {
            return;
        }

        _lastSendTick = tick;
        var count = 0;
        for (var i = 0; i < MaxSlots; i++) {
            if (IsShown(i)) {
                count++;
            }
        }

        if (count == 0) {
            if (_emptySent >= EmptyRepeats) {
                return;
            }

            _emptySent++;
        } else {
            _emptySent = 0;
        }

        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write(tick);
        writer.Write((byte) count);
        var sample = new CompanionSample();
        for (var i = 0; i < MaxSlots; i++) {
            if (!IsShown(i)) {
                continue;
            }

            var transform = _objects[i].transform;
            var scale = transform.lossyScale;
            sample.Slot = (byte) i;
            sample.Generation = _generations[i];
            sample.Kind = _kinds[i];
            sample.Position = transform.position;
            sample.Rotation = transform.eulerAngles.z;
            sample.Scale = new Vector2(scale.x, scale.y);
            sample.Visible = 0;
            var parts = _parts[i];
            for (var p = 0; p < parts.Length; p++) {
                var sprite = parts[p];
                var renderer = _renderers[i][p];
                if (sprite == null || renderer == null || !renderer.enabled || !sprite.gameObject.activeInHierarchy) {
                    continue;
                }

                var collection = _templates.IndexOf(sprite.Collection);
                if (collection == byte.MaxValue) {
                    continue;
                }

                sample.Visible |= (byte) (1 << p);
                sample.SetPart(p, collection, (ushort) sprite.spriteId);
            }

            sample.Write(writer);
        }

        send(ObservationId.Companions, new Observation { Token = visit, Data = buffer.ToArray() });
    }

    private bool IsShown(int slot) {
        var spawned = _objects[slot];
        if (spawned == null) {
            return false;
        }

        if (!ObjectPool.IsSpawned(spawned)) {
            _objects[slot] = null;
            return false;
        }

        return spawned.activeInHierarchy;
    }
}

internal sealed class RemoteCompanions {
    private const double Timeout = 0.6;

    private sealed class Slot {
        public CompanionSample Previous;
        public uint PreviousTick;
        public CompanionSample Latest;
        public uint LatestTick;
        public bool HasPrevious;
        public bool Present;
        public GameObject[] Copies;
        public Transform[][] Parts;
        public tk2dSprite[][] Sprites;
        public MeshRenderer[][] Renderers;
        public int Shown = -1;
    }

    private readonly CompanionTemplates _templates;
    private readonly Transform _container;
    private readonly Slot[] _slots = new Slot[LocalCompanions.MaxSlots];
    private uint _latestTick;
    private double _lastMessage;
    private CompanionSample _incoming;

    public RemoteCompanions(CompanionTemplates templates) {
        _templates = templates;
        _container = new GameObject("Partner Companions").transform;
        for (var i = 0; i < _slots.Length; i++) {
            _slots[i] = new Slot { Copies = new GameObject[templates.Kinds.Count] };
            _slots[i].Parts = new Transform[templates.Kinds.Count][];
            _slots[i].Sprites = new tk2dSprite[templates.Kinds.Count][];
            _slots[i].Renderers = new MeshRenderer[templates.Kinds.Count][];
        }
    }

    public void Read(BinaryReader reader) {
        var tick = reader.ReadUInt32();
        if (_latestTick != 0 && tick <= _latestTick) return;
        _latestTick = tick;
        _lastMessage = Time.unscaledTimeAsDouble;
        foreach (var slot in _slots) {
            slot.Present = false;
        }

        var count = reader.ReadByte();
        for (var i = 0; i < count; i++) {
            _incoming.Read(reader);
            if (_incoming.Slot >= _slots.Length || _incoming.Kind >= _templates.Kinds.Count) {
                continue;
            }

            var slot = _slots[_incoming.Slot];
            slot.HasPrevious = slot.LatestTick != 0 && tick - slot.LatestTick < Timeout * LocalCompanions.TickRate &&
                               slot.Latest.Generation == _incoming.Generation &&
                               slot.Latest.Kind == _incoming.Kind;
            slot.Previous = slot.Latest;
            slot.PreviousTick = slot.LatestTick;
            slot.Latest = _incoming;
            slot.LatestTick = tick;
            slot.Present = true;
        }
    }

    public void Update() {
        // Peers have independent process clocks. Interpolate one sample
        // behind the most recent accepted tick on the sender's timeline.
        var age = Time.unscaledTimeAsDouble - _lastMessage;
        var stale = age > Timeout;
        var renderTick = _latestTick + age * LocalCompanions.TickRate - LocalCompanions.SendEveryTicks;
        foreach (var slot in _slots) {
            if (!slot.Present || stale) {
                Show(slot, -1);
                continue;
            }

            var latest = slot.Latest;
            Show(slot, latest.Kind);
            var copy = slot.Copies[latest.Kind];
            if (copy == null) {
                continue;
            }

            var position = latest.Position;
            var rotation = latest.Rotation;
            var scale = latest.Scale;
            var sample = latest;
            if (slot.HasPrevious && slot.LatestTick > slot.PreviousTick && renderTick < slot.LatestTick) {
                var t = (float) ((renderTick - slot.PreviousTick) / (slot.LatestTick - slot.PreviousTick));
                t = Mathf.Clamp01(t);
                position = Vector3.Lerp(slot.Previous.Position, latest.Position, t);
                rotation = Mathf.LerpAngle(slot.Previous.Rotation, latest.Rotation, t);
                scale = Vector2.Lerp(slot.Previous.Scale, latest.Scale, t);
                if (t < 0.5f) {
                    sample = slot.Previous;
                }
            }

            var transform = copy.transform;
            transform.position = position;
            transform.eulerAngles = new Vector3(0f, 0f, rotation);
            SetLossyScale(transform, scale);
            var sprites = slot.Sprites[latest.Kind];
            var renderers = slot.Renderers[latest.Kind];
            for (var p = 0; p < sprites.Length; p++) {
                var visible = (sample.Visible & (1 << p)) != 0;
                if (renderers[p] != null && renderers[p].enabled != visible) {
                    renderers[p].enabled = visible;
                }

                if (!visible || sprites[p] == null) {
                    continue;
                }

                sample.GetPart(p, out var collectionIndex, out var spriteId);
                var collection = _templates.Collection(collectionIndex);
                if (collection != null && spriteId < collection.spriteDefinitions.Length &&
                    (sprites[p].Collection != collection || sprites[p].spriteId != spriteId)) {
                    sprites[p].SetSprite(collection, spriteId);
                }
            }
        }
    }

    private static void SetLossyScale(Transform transform, Vector2 scale) {
        var parent = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(scale.x / NonZero(parent.x), scale.y / NonZero(parent.y), 1f);
    }

    private static float NonZero(float value) => Mathf.Abs(value) < 0.0001f ? 1f : value;

    private void Show(Slot slot, int kind) {
        if (slot.Shown == kind) {
            return;
        }

        if (slot.Shown >= 0 && slot.Copies[slot.Shown] != null) {
            slot.Copies[slot.Shown].SetActive(false);
        }

        slot.Shown = kind;
        if (kind < 0) {
            return;
        }

        var copy = slot.Copies[kind];
        if (copy == null) {
            var template = _templates.Kinds[kind];
            copy = slot.Copies[kind] = Object.Instantiate(template.Template, _container, false);
            copy.name = template.Template.name;
            var paths = template.PartPaths;
            slot.Parts[kind] = new Transform[paths.Length];
            slot.Sprites[kind] = new tk2dSprite[paths.Length];
            slot.Renderers[kind] = new MeshRenderer[paths.Length];
            for (var p = 0; p < paths.Length; p++) {
                var node = paths[p].Length == 0 ? copy.transform : copy.transform.Find(paths[p]);
                slot.Parts[kind][p] = node;
                slot.Sprites[kind][p] = node != null ? node.GetComponent<tk2dSprite>() : null;
                slot.Renderers[kind][p] = node != null ? node.GetComponent<MeshRenderer>() : null;
            }
        }

        copy.SetActive(true);
    }

    public void Hide() {
        _latestTick = 0;
        foreach (var slot in _slots) {
            slot.Present = false;
            slot.LatestTick = 0;
            Show(slot, -1);
        }
    }

    public void Destroy() {
        if (_container) Object.Destroy(_container.gameObject);
    }
}

internal sealed partial class PartnerTools {
    internal readonly LocalCompanions Pets = new();
    private readonly Dictionary<ClientPlayerData, RemoteCompanions> _companions = new();
    private HeroController _owner;
    private GameObject _holder;
    private CompanionTemplates _templates;

    private void ResetPets() {
        foreach (var view in _companions.Values) view.Destroy();
        _companions.Clear();
    }

    private void ReleasePets() {
        ResetPets();
        Pets.SetTemplates(null);
        if (_holder) Object.Destroy(_holder);
        _templates = null;
        _owner = null;
    }

    private void ReadPets(ClientPlayerData peer, BinaryReader reader) {
        if (_templates == null || peer.IsDead || !peer.PlayerObject) return;
        if (!_companions.TryGetValue(peer, out var view)) {
            _companions[peer] = view = new RemoteCompanions(_templates);
        }
        view.Read(reader);
    }

    private void UpdatePets(HeroController hero) {
        if (_templates != null && _owner != hero) ReleasePets();
        var together = false;
        foreach (var peer in _members.Values) {
            if (!peer.IsInLocalScene || !peer.PlayerObject) {
                if (_companions.Remove(peer, out var gone)) gone.Destroy();
                continue;
            }
            together = true;
            if (!_companions.TryGetValue(peer, out var view)) continue;
            if (peer.IsDead) view.Hide();
            else view.Update();
        }
        if (!together || hero.cState.dead) return;
        if (_templates == null) {
            // No live behaviours are allowed to awaken on a presentation copy.
            _owner = hero;
            _holder = new GameObject("Companion Templates");
            _holder.SetActive(false);
            Object.DontDestroyOnLoad(_holder);
            _templates = new CompanionTemplates(hero, _holder.transform);
            Pets.SetTemplates(_templates);
        }
        Pets.Send(_send, _visit);
    }
}
