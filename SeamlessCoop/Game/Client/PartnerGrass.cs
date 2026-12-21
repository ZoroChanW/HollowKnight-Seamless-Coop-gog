// Adapted from HKMultiplayerMOD Game/Players/PartnerGrass.cs at f982e76b.
// Copyright (c) 2026 Yesid Robayo. MIT, see docs/licenses/HKMultiplayerMOD.txt.
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Hkmp.Game.Client;

// Bend vegetation and cloth at the interpolated body. The disabled trigger never enters physics.
internal sealed class PartnerGrass {
    private const float CheckInterval = 0.05f;

    private const float ScanDelay = 0.5f;

    private const float MoveThreshold = 0.05f;

    private const int MaxHits = 32;

    private sealed class Walker {
        public HashSet<Collider2D> Inside = new();
        public HashSet<Collider2D> Next = new();
        public float LastX;
        public float NextCheck;
    }

    private static readonly MethodInfo SpriteGrassEnter =
        typeof(GrassSpriteBehaviour).GetMethod("OnTriggerEnter2D", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly Dictionary<Collider2D, Component> _grass = new();

    private readonly Dictionary<ushort, Walker> _walkers = new();
    private readonly Collider2D[] _hits = new Collider2D[MaxHits];
    private readonly object[] _enterArgs = new object[1];
    private ContactFilter2D _filter;
    private string _scene = string.Empty;
    private float _scanAt = -1f;

    private BoxCollider2D _probe;

    private Vector2 _size = new(0.5f, 1.3f);
    private Vector2 _offset;

    public void SetScene(string scene) {
        if (_scene == scene) {
            return;
        }

        _scene = scene;
        _grass.Clear();
        _scanAt = scene.Length > 0 ? Time.unscaledTime + ScanDelay : -1f;
        foreach (var walker in _walkers.Values) {
            walker.Inside.Clear();
            walker.Next.Clear();
        }
    }

    public void Touch(ref PartnerScan budget, ushort playerId, Vector3 position) {
        var now = Time.unscaledTime;
        if (_scanAt >= 0f && now >= _scanAt && budget.HasTime) {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            Scan();
            budget.Finish(start);
        }

        if (_grass.Count == 0) {
            return;
        }

        if (!_walkers.TryGetValue(playerId, out var walker)) {
            walker = _walkers[playerId] = new Walker { LastX = position.x };
        }

        if (now < walker.NextCheck) {
            return;
        }

        walker.NextCheck = now + CheckInterval;
        var moving = Mathf.Abs(position.x - walker.LastX) >= MoveThreshold;
        walker.LastX = position.x;
        var count = Physics2D.OverlapBox((Vector2) position + _offset, _size, 0f, _filter, _hits);
        var next = walker.Next;
        next.Clear();
        for (var i = 0; i < count; i++) {
            var hit = _hits[i];
            _hits[i] = null;
            if (hit == null || !_grass.TryGetValue(hit, out var grass) || grass == null) {
                continue;
            }

            next.Add(hit);
            if (!walker.Inside.Contains(hit)) {
                Push(grass, position, entering: true);
            } else if (moving) {
                Push(grass, position, entering: false);
            }
        }

        walker.Next = walker.Inside;
        walker.Inside = next;
    }

    public void Forget(ushort playerId) => _walkers.Remove(playerId);

    public void Destroy() {
        if (_probe != null) {
            Object.Destroy(_probe.gameObject);
            _probe = null;
        }

        _grass.Clear();
        _walkers.Clear();
    }

    private void Push(Component grass, Vector3 position, bool entering) {
        if (_probe == null) {
            var probe = new GameObject("Teammate grass contact");
            Object.DontDestroyOnLoad(probe);
            _probe = probe.AddComponent<BoxCollider2D>();
            _probe.isTrigger = true;
            _probe.enabled = false;
        }

        _probe.transform.position = position;
        switch (grass) {
            case GrassBehaviour behaviour:
                behaviour.WindReact(_probe);
                break;
            case GrassSpriteBehaviour sprite when entering && SpriteGrassEnter != null:
                _enterArgs[0] = _probe;
                SpriteGrassEnter.Invoke(sprite, _enterArgs);
                _enterArgs[0] = null;
                break;
            case Grass rag when entering:
                rag.Push(isAllGrass: false);
                break;
        }
    }

    private void Scan() {
        _scanAt = -1f;
        _grass.Clear();
        var hero = HeroController.instance;
        var box = hero != null ? hero.GetComponent<BoxCollider2D>() : null;
        if (box != null) {
            _size = box.size;
            _offset = box.offset;
        }

        var layers = 0;
        layers |= Add(Object.FindObjectsByType<GrassBehaviour>(FindObjectsSortMode.None));
        layers |= Add(Object.FindObjectsByType<GrassSpriteBehaviour>(FindObjectsSortMode.None));
        layers |= Add(Object.FindObjectsByType<Grass>(FindObjectsSortMode.None));
        _filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = layers };
    }

    private int Add<T>(T[] found) where T : Component {
        var layers = 0;
        foreach (var grass in found) {
            if (grass.gameObject.scene.name != _scene) continue;
            foreach (var collider in grass.GetComponentsInChildren<Collider2D>()) {
                if (!collider.isTrigger || _grass.ContainsKey(collider)) {
                    continue;
                }

                _grass[collider] = grass;
                layers |= 1 << collider.gameObject.layer;
            }
        }

        return layers;
    }
}
