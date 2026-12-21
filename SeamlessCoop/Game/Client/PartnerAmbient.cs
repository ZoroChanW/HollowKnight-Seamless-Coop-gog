// Adapted from HKMultiplayerMOD Game/Players/PartnerAmbient.cs at f982e76b.
// Copyright (c) 2026 Yesid Robayo. MIT, see docs/licenses/HKMultiplayerMOD.txt.
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Bounds = UnityEngine.Bounds;

namespace Hkmp.Game.Client;

// Ambient-only reactions from local interpolated positions. No AI authority or hero movement.
internal sealed class PartnerAmbient {
    private const float ScanDelay = 0.5f;
    private const float CheckInterval = 0.1f;
    private const string PigeonFsm = "Pigeon";
    private const string PigeonIdle = "Idle";
    private const string PigeonFly = "PIGEON FLY";
    private const string RubbleFsm = "rubble_push";
    private const string RubbleWait = "Wait";
    private const string RubbleHit = "HIT";

    private sealed class Pigeon {
        public PlayMakerFSM Fsm;
        public CircleCollider2D Range;
    }

    private sealed class Rubble {
        public PlayMakerFSM Fsm;
        public Collider2D Box;
    }

    private sealed class Shroom {
        public BounceShroom Control;
        public Collider2D[] Boxes;
    }

    private sealed class Scuttler {
        public ScuttlerControl Control;
        public Collider2D Alert;
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly MethodInfo BounceSmallMethod = typeof(BounceShroom).GetMethod("BounceSmall", Private);
    private static readonly MethodInfo LandMethod = typeof(ScuttlerControl).GetMethod("Land", Private);
    private static readonly FieldInfo LandedField = typeof(ScuttlerControl).GetField("landed", Private);
    private static readonly FieldInfo AliveField = typeof(ScuttlerControl).GetField("alive", Private);
    private static readonly FieldInfo HeroField = typeof(ScuttlerControl).GetField("hero", Private);

    private const float ShroomMargin = 0.3f;

    private readonly List<Shroom> _shrooms = new();
    private readonly List<Scuttler> _scuttlers = new();

    private readonly List<Rubble> _spawners = new();

    private const string SpawnerName = "Scuttler Spawn";
    private const string SpawnerDetect = "Detect";
    private const string SpawnerEnter = "ENTER";

    private readonly Dictionary<ushort, HashSet<Shroom>> _onShroom = new();

    private readonly Dictionary<ushort, Transform> _avatars = new();

    private readonly List<Pigeon> _pigeons = new();
    private readonly List<Rubble> _rubble = new();

    private readonly Dictionary<ushort, HashSet<Rubble>> _touching = new();

    private readonly Dictionary<ushort, float> _nextCheck = new();

    private readonly Dictionary<ushort, Vector3> _lastPosition = new();

    private const float MaxSweep = 4f;
    private string _scene = string.Empty;
    private float _scanAt = -1f;
    private Vector2 _size = new(0.5f, 1.3f);
    private Vector2 _offset;

    public void SetScene(string scene) {
        if (_scene == scene) {
            return;
        }

        _scene = scene;
        _pigeons.Clear();
        _rubble.Clear();
        _shrooms.Clear();
        _scuttlers.Clear();
        _spawners.Clear();
        _touching.Clear();
        _onShroom.Clear();
        _lastPosition.Clear();
        _nextCheck.Clear();
        _avatars.Clear();
        _scanAt = scene.Length > 0 ? Time.unscaledTime + ScanDelay : -1f;
    }

    public void Touch(ref PartnerScan budget, ushort playerId, Vector3 position, Transform avatar) {
        var now = Time.unscaledTime;
        if (_scanAt >= 0f && now >= _scanAt && budget.HasTime) {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            Scan(budget.Fsms);
            budget.Finish(start);
        }

        _avatars[playerId] = avatar;
        if (_pigeons.Count == 0 && _rubble.Count == 0 && _shrooms.Count == 0 && _scuttlers.Count == 0 && _spawners.Count == 0 ||
            _nextCheck.TryGetValue(playerId, out var next) && now < next) {
            return;
        }

        _nextCheck[playerId] = now + CheckInterval;
        var box = new Bounds((Vector2) position + _offset, _size);
        if (_lastPosition.TryGetValue(playerId, out var last) && ((Vector2) (position - last)).sqrMagnitude < MaxSweep * MaxSweep) {
            box.Encapsulate(new Bounds((Vector2) last + _offset, _size));
        }

        _lastPosition[playerId] = position;
        foreach (var pigeon in _pigeons) {
            if (pigeon.Fsm == null || pigeon.Range == null || !pigeon.Fsm.isActiveAndEnabled ||
                pigeon.Fsm.ActiveStateName != PigeonIdle) {
                continue;
            }

            var center = (Vector2) pigeon.Range.transform.TransformPoint(pigeon.Range.offset);
            var radius = pigeon.Range.radius * Mathf.Abs(pigeon.Range.transform.lossyScale.x);
            if (((Vector2) box.ClosestPoint(center) - center).sqrMagnitude <= radius * radius) {
                pigeon.Fsm.SendEvent(PigeonFly);
            }
        }

        if (!_touching.TryGetValue(playerId, out var touching)) {
            touching = _touching[playerId] = new HashSet<Rubble>();
        }

        foreach (var rubble in _rubble) {
            if (rubble.Fsm == null || rubble.Box == null || !rubble.Box.enabled || !rubble.Box.gameObject.activeInHierarchy) {
                continue;
            }

            var inside = Bounds2D.Overlaps(rubble.Box.bounds, box);
            if (inside && touching.Add(rubble)) {
                if (rubble.Fsm.ActiveStateName == RubbleWait) {
                    rubble.Fsm.SendEvent(RubbleHit);
                }
            } else if (!inside) {
                touching.Remove(rubble);
            }
        }

        TouchShrooms(playerId, box);
        TouchSpawners(box);
        TouchScuttlers(box);
    }

    private void TouchShrooms(ushort playerId, Bounds box) {
        if (_shrooms.Count == 0 || BounceSmallMethod == null) {
            return;
        }

        if (!_onShroom.TryGetValue(playerId, out var on)) {
            on = _onShroom[playerId] = new HashSet<Shroom>();
        }

        foreach (var shroom in _shrooms) {
            if (shroom.Control == null || !shroom.Control.isActiveAndEnabled) {
                continue;
            }

            var inside = false;
            foreach (var collider in shroom.Boxes) {
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy) {
                    continue;
                }

                var bounds = collider.bounds;
                bounds.Expand(ShroomMargin);
                if (Bounds2D.Overlaps(bounds, box)) {
                    inside = true;
                    break;
                }
            }

            if (inside && on.Add(shroom)) {
                BounceSmallMethod.Invoke(shroom.Control, null);
            } else if (!inside) {
                on.Remove(shroom);
            }
        }
    }

    private void TouchSpawners(Bounds box) {
        foreach (var spawner in _spawners) {
            if (spawner.Fsm == null || !spawner.Fsm.isActiveAndEnabled || spawner.Fsm.ActiveStateName != SpawnerDetect ||
                spawner.Box == null || !spawner.Box.enabled || !Bounds2D.Overlaps(spawner.Box.bounds, box)) {
                continue;
            }

            spawner.Fsm.SendEvent(SpawnerEnter);
            foreach (var control in spawner.Fsm.GetComponentsInChildren<ScuttlerControl>(true)) {
                if (!_scuttlers.Exists(known => known.Control == control)) {
                    _scuttlers.Add(new Scuttler { Control = control });
                }
            }
        }
    }

    private void TouchScuttlers(Bounds box) {
        if (_scuttlers.Count == 0 || LandedField == null || AliveField == null) {
            return;
        }

        foreach (var scuttler in _scuttlers) {
            var control = scuttler.Control;
            if (control == null || !control.isActiveAndEnabled || !(bool) AliveField.GetValue(control)) {
                continue;
            }

            if (control.startIdle && !(bool) LandedField.GetValue(control) && scuttler.Alert != null &&
                scuttler.Alert.enabled && Bounds2D.Overlaps(scuttler.Alert.bounds, box) && LandMethod != null) {
                LandedField.SetValue(control, true);
                control.StartCoroutine((IEnumerator) LandMethod.Invoke(control, null));
            }

            if (HeroField != null && Nearest(control.transform.position) is { } nearest) {
                HeroField.SetValue(control, nearest);
            }
        }
    }

    private Transform Nearest(Vector3 point) {
        var hero = HeroController.instance;
        var best = hero != null ? hero.transform : null;
        var bestDistance = best != null ? ((Vector2) (best.position - point)).sqrMagnitude : float.MaxValue;
        foreach (var avatar in _avatars.Values) {
            if (avatar == null || !avatar.gameObject.activeInHierarchy) {
                continue;
            }

            var distance = ((Vector2) (avatar.position - point)).sqrMagnitude;
            if (distance < bestDistance) {
                best = avatar;
                bestDistance = distance;
            }
        }

        return best;
    }

    public void Forget(ushort playerId) {
        _touching.Remove(playerId);
        _onShroom.Remove(playerId);
        if (_avatars.TryGetValue(playerId, out var gone)) {
            _avatars.Remove(playerId);
            foreach (var scuttler in _scuttlers) {
                if (scuttler.Control != null && HeroField != null && HeroController.instance != null &&
                    ReferenceEquals(HeroField.GetValue(scuttler.Control), gone)) {
                    HeroField.SetValue(scuttler.Control, HeroController.instance.transform);
                }
            }
        }

        _lastPosition.Remove(playerId);
        _nextCheck.Remove(playerId);
    }

    private void Scan(PlayMakerFSM[] fsms) {
        _scanAt = -1f;
        _pigeons.Clear();
        _rubble.Clear();
        _shrooms.Clear();
        _scuttlers.Clear();
        _spawners.Clear();
        var hero = HeroController.instance;
        var heroBox = hero != null ? hero.GetComponent<BoxCollider2D>() : null;
        if (heroBox != null) {
            _size = heroBox.size;
            _offset = heroBox.offset;
        }

        foreach (var fsm in fsms) {
            if (fsm.gameObject.scene.name != _scene) continue;
            switch (fsm.FsmName) {
                case PigeonFsm:
                    var range = fsm.transform.Find("Hero Range")?.GetComponent<CircleCollider2D>();
                    if (range != null) {
                        _pigeons.Add(new Pigeon { Fsm = fsm, Range = range });
                    }

                    break;
                case RubbleFsm:
                    var collider = fsm.GetComponent<Collider2D>();
                    if (collider != null) {
                        _rubble.Add(new Rubble { Fsm = fsm, Box = collider });
                    }

                    break;
                default:
                    if (fsm.Fsm.GetState(SpawnerDetect) != null &&
                        fsm.name.StartsWith(SpawnerName, System.StringComparison.Ordinal) && fsm.GetComponent<Collider2D>() is { } spawnBox) {
                        _spawners.Add(new Rubble { Fsm = fsm, Box = spawnBox });
                    }

                    break;
            }
        }

        foreach (var shroom in Object.FindObjectsByType<BounceShroom>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            var boxes = shroom.GetComponentsInChildren<Collider2D>(true);
            if (shroom.gameObject.scene.name == _scene && shroom.active && boxes.Length > 0) {
                _shrooms.Add(new Shroom { Control = shroom, Boxes = boxes });
            }
        }

        foreach (var control in Object.FindObjectsByType<ScuttlerControl>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (control.gameObject.scene.name != _scene) continue;
            _scuttlers.Add(new Scuttler {
                Control = control, Alert = control.heroAlert != null ? control.heroAlert.GetComponent<Collider2D>() : null
            });
        }
    }
}

// HKMultiplayerMOD ScanBudget (7c50dd8 and c0ebe1c, MIT). Bound to one
// UpdateSurroundings call. No cross-frame references, no gameplay scans.
internal struct PartnerScan {
    private long _spent;
    private PlayMakerFSM[] _fsms;
    internal bool HasTime => _spent < System.Diagnostics.Stopwatch.Frequency * 3L / 1000;
    internal void Finish(long start) => _spent += System.Diagnostics.Stopwatch.GetTimestamp() - start;
    internal PlayMakerFSM[] Fsms => _fsms ??= Object.FindObjectsByType<PlayMakerFSM>(
        FindObjectsInactive.Include, FindObjectsSortMode.None);
}
