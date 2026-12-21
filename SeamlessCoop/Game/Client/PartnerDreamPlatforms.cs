// Adapted from HKMultiplayerMOD f982e76b, Game/Players/PartnerDreamPlatforms.cs,
// Yesid Robayo, MIT. Only real, present room avatars hold a visual platform.
using System.Collections.Generic;
using UnityEngine;

namespace Hkmp.Game.Client;

internal sealed class PartnerDreamPlatforms {
    private const float ScanDelay = 0.5f;

    private const float CheckInterval = 0.05f;

    private readonly List<DreamPlatform> _platforms = new();

    private readonly HashSet<DreamPlatform> _held = new();

    internal readonly List<Vector3> Partners = new();
    private string _scene = string.Empty;
    private float _scanAt = -1f;
    private float _nextCheck;
    private Vector2 _size = new(0.5f, 1.3f);
    private Vector2 _offset;

    public void Attach() => On.DreamPlatform.Hide += Hide;

    private void Hide(On.DreamPlatform.orig_Hide orig, DreamPlatform platform) {
        if (_platforms.Contains(platform) && PartnerInside(platform, outer: true)) {
            _held.Add(platform);
            return;
        }
        orig(platform);
    }

    public void Detach() {
        On.DreamPlatform.Hide -= Hide;
        SetScene(string.Empty);
    }

    public void SetScene(string scene) {
        if (scene == _scene) {
            return;
        }

        Partners.Clear();
        foreach (var platform in _held) {
            if (platform && platform.isActiveAndEnabled && !HeroInside(HeroController.instance, platform)) platform.Hide();
        }
        _scene = scene;
        _platforms.Clear();
        _held.Clear();
        _scanAt = scene.Length > 0 ? Time.unscaledTime + ScanDelay : -1f;
    }

    public void Update(HeroController hero) {
        var now = Time.unscaledTime;
        if (_scanAt >= 0f && now >= _scanAt) {
            Scan(hero);
        }

        if (_platforms.Count == 0 || now < _nextCheck) {
            return;
        }

        _nextCheck = now + CheckInterval;
        for (var i = _platforms.Count - 1; i >= 0; i--) {
            var platform = _platforms[i];
            if (platform == null) {
                _platforms.RemoveAt(i);
                continue;
            }

            if (!platform.isActiveAndEnabled) {
                continue;
            }

            if (!IsVisible(platform)) {
                _held.Remove(platform);
                if (PartnerInside(platform, outer: false)) {
                    platform.Show();
                    _held.Add(platform);
                }

                continue;
            }

            if (_held.Contains(platform) && !PartnerInside(platform, outer: true) && !HeroInside(hero, platform)) {
                _held.Remove(platform);
                platform.Hide();
            }
        }
    }

    private static bool IsVisible(DreamPlatform platform) =>
        Modding.ReflectionHelper.GetField<DreamPlatform, bool>(platform, "visible");

    private bool PartnerInside(DreamPlatform platform, bool outer) {
        var zone = Zone(platform, outer);
        if (zone == null) {
            return false;
        }

        var bounds = zone.bounds;
        foreach (var position in Partners) {
            if (Bounds2D.Overlaps(bounds, new Bounds((Vector2) position + _offset, _size))) {
                return true;
            }
        }

        return false;
    }

    private static bool HeroInside(HeroController hero, DreamPlatform platform) {
        var zone = Zone(platform, outer: true);
        var box = hero != null ? hero.GetComponent<BoxCollider2D>() : null;
        return zone != null && box != null && Bounds2D.Overlaps(zone.bounds, box.bounds);
    }

    private static Collider2D Zone(DreamPlatform platform, bool outer) {
        var trigger = outer ? platform.outerCollider : platform.innerCollider;
        return trigger != null ? trigger.GetComponent<Collider2D>() : null;
    }

    private void Scan(HeroController hero) {
        _scanAt = -1f;
        _platforms.Clear();
        var box = hero != null ? hero.GetComponent<BoxCollider2D>() : null;
        if (box != null) {
            _size = box.size;
            _offset = box.offset;
        }

        foreach (var platform in Object.FindObjectsByType<DreamPlatform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (platform.gameObject.scene.name == _scene && !platform.showOnEnable && platform.innerCollider != null) {
                _platforms.Add(platform);
            }
        }

    }
}
