// Adapted from HKMultiplayerMOD Game/Players/PartnerWater.cs at f982e76b.
// Copyright (c) 2026 Yesid Robayo. MIT, see docs/licenses/HKMultiplayerMOD.txt.
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using Bounds = UnityEngine.Bounds;

namespace Hkmp.Game.Client;

// Play only the surface effects. Never run a second swim, acid or hero FSM.
internal sealed class PartnerWater {
    private const float AudibleDistance = 30f;
    private const string RegionFsm = "Surface Water Region";
    private const string EnterState = "Splash In Norm";
    private const string ExitState = "Splash Out effects";

    private const float ScanDelay = 0.5f;

    private const float CheckInterval = 0.05f;

    private sealed class Region {
        public PlayMakerFSM Fsm;
        public Collider2D Zone;
        public BoxCollider2D Acid;
        public FsmState Enter;
        public FsmState Exit;
    }

    private sealed class Swimmer {
        public readonly HashSet<Region> Inside = new();
        public float NextCheck;
        public bool Seen;
    }

    private readonly List<Region> _regions = new();
    private readonly Dictionary<ushort, Swimmer> _swimmers = new();
    private string _scene = string.Empty;
    private float _scanAt = -1f;
    private Vector2 _size = new(0.5f, 1.3f);
    private Vector2 _offset;

    public void SetScene(string scene) {
        if (_scene == scene) {
            return;
        }

        _scene = scene;
        _regions.Clear();
        _swimmers.Clear();
        _scanAt = scene.Length > 0 ? Time.unscaledTime + ScanDelay : -1f;
    }

    public void Touch(ref PartnerScan budget, ushort playerId, Vector3 position, GameObject avatar) {
        var now = Time.unscaledTime;
        if (_scanAt >= 0f && now >= _scanAt && budget.HasTime) {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            Scan(budget.Fsms);
            budget.Finish(start);
        }

        if (_regions.Count == 0) {
            return;
        }

        if (!_swimmers.TryGetValue(playerId, out var swimmer)) {
            swimmer = _swimmers[playerId] = new Swimmer();
        }

        if (now < swimmer.NextCheck) {
            return;
        }

        swimmer.NextCheck = now + CheckInterval;
        var box = new Bounds((Vector2) position + _offset, _size);
        foreach (var region in _regions) {
            if (region.Zone == null || region.Fsm == null) {
                continue;
            }

            // Acid Armour Check disables this collider on a viewer without
            // Isma's Tear. Use the authored box and the swimmer's real HKMP
            // animation. A partner falling into acid is not a swimmer.
            var wasInside = swimmer.Inside.Contains(region);
            var inside = region.Zone.gameObject.activeInHierarchy && (region.Acid
                ? Bounds2D.Overlaps(Entity.CombatArea.Extent(region.Acid), box) &&
                  (wasInside || AtSurface(avatar))
                : region.Zone.enabled && Bounds2D.Overlaps(region.Zone.bounds, box));
            if (inside == wasInside) {
                continue;
            }

            if (inside) {
                swimmer.Inside.Add(region);
            } else {
                swimmer.Inside.Remove(region);
            }

            if (swimmer.Seen) {
                Replay(inside ? region.Enter : region.Exit, position);
            }
        }

        swimmer.Seen = true;
    }

    private static bool AtSurface(GameObject avatar) =>
        avatar.GetComponent<tk2dSpriteAnimator>().CurrentClip?.name is
            "Surface In" or "Surface InToSwim" or "Surface InToIdle" or "Surface Swim" or "Surface Idle";

    public void Forget(ushort playerId) => _swimmers.Remove(playerId);

    private void Replay(FsmState state, Vector3 position) {
        if (state == null) {
            return;
        }

        GameObject last = null;
        foreach (var action in state.Actions) {
            if (!action.Enabled) {
                continue;
            }

            switch (action) {
                case FlingObjectsFromGlobalPool fling:
                    Fling(fling, position);
                    break;
                case SpawnObjectFromGlobalPool spawn:
                    if (spawn.gameObject.Value != null && spawn.spawnPoint.Value != null) {
                        var at = position + (spawn.position.IsNone ? Vector3.zero : spawn.position.Value);
                        var euler = spawn.rotation.IsNone ? Vector3.zero : spawn.rotation.Value;
                        last = spawn.gameObject.Value.Spawn(at, Quaternion.Euler(euler));
                    }

                    break;
                case SetScale scale when last != null:
                    var current = last.transform.localScale;
                    last.transform.localScale = new Vector3(scale.x.IsNone ? current.x : scale.x.Value,
                        scale.y.IsNone ? current.y : scale.y.Value, scale.z.IsNone ? current.z : scale.z.Value);
                    break;
                case Tk2dSpriteSetColor color when last != null:
                    var sprite = last.GetComponent<tk2dSprite>();
                    if (sprite != null && !color.color.IsNone) {
                        sprite.color = color.color.Value;
                    }

                    break;
                case AudioPlayerOneShotSingle sound:
                    PlaySound(sound, position);
                    break;
            }
        }
    }

    private static void Fling(FlingObjectsFromGlobalPool fling, Vector3 position) {
        var prefab = fling.gameObject.Value;
        if (prefab == null) {
            return;
        }

        var at = position + (fling.position.IsNone ? Vector3.zero : fling.position.Value);
        var count = Random.Range(fling.spawnMin.Value, fling.spawnMax.Value + 1);
        for (var i = 0; i < count; i++) {
            var drop = prefab.Spawn(at, Quaternion.identity);
            if (drop == null) {
                continue;
            }

            if (fling.originVariationX != null || fling.originVariationY != null) {
                var p = drop.transform.position;
                var dx = fling.originVariationX != null ? Random.Range(-fling.originVariationX.Value, fling.originVariationX.Value) : 0f;
                var dy = fling.originVariationY != null ? Random.Range(-fling.originVariationY.Value, fling.originVariationY.Value) : 0f;
                drop.transform.position = new Vector3(p.x + dx, p.y + dy, p.z);
            }

            var body = drop.GetComponent<Rigidbody2D>();
            if (body != null) {
                var speed = Random.Range(fling.speedMin.Value, fling.speedMax.Value);
                var angle = Random.Range(fling.angleMin.Value, fling.angleMax.Value) * Mathf.Deg2Rad;
                body.linearVelocity = new Vector2(speed * Mathf.Cos(angle), speed * Mathf.Sin(angle));
            }
        }
    }

    private static void PlaySound(AudioPlayerOneShotSingle sound, Vector3 position) {
        var hero = HeroController.instance;
        var clip = sound.audioClip.Value as AudioClip;
        if (sound.audioPlayer.Value == null || clip == null || hero == null ||
            (hero.transform.position - position).sqrMagnitude > AudibleDistance * AudibleDistance) {
            return;
        }

        var player = sound.audioPlayer.Value.Spawn(position, Quaternion.identity);
        var source = player != null ? player.GetComponent<AudioSource>() : null;
        if (source != null) {
            source.pitch = Random.Range(sound.pitchMin.Value, sound.pitchMax.Value);
            source.volume = sound.volume.Value;
            source.PlayOneShot(clip);
        }
    }

    private void Scan(PlayMakerFSM[] fsms) {
        _scanAt = -1f;
        _regions.Clear();
        var hero = HeroController.instance;
        var box = hero != null ? hero.GetComponent<BoxCollider2D>() : null;
        if (box != null) {
            _size = box.size;
            _offset = box.offset;
        }

        foreach (var fsm in fsms) {
            if (!fsm.gameObject.activeInHierarchy || fsm.FsmName != RegionFsm || fsm.gameObject.scene.name != _scene) {
                continue;
            }

            var zone = fsm.GetComponent<Collider2D>();
            var states = fsm.FsmStates;
            var enter = states.FirstOrDefault(s => s.Name == EnterState);
            var exit = states.FirstOrDefault(s => s.Name == ExitState);
            if (zone != null && (enter != null || exit != null)) {
                var acid = PlayMakerFSM.FindFsmOnGameObject(fsm.gameObject, "Acid Armour Check");
                _regions.Add(new Region {
                    Fsm = fsm, Zone = zone, Acid = acid ? zone as BoxCollider2D : null,
                    Enter = enter, Exit = exit
                });
            }
        }
    }
}
