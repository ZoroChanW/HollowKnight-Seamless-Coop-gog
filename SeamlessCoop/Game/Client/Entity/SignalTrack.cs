using System.Collections.Generic;
using Hkmp.Ui;
using Hkmp.Ui.Component;
using Hkmp.Ui.Resources;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hkmp.Game.Client.Entity;

// One small pool per sender. Changing camera projections moves the existing
// images, including old fading generations, without starting any new effects.
internal sealed class SignalTrack {
    internal const int Capacity = 4;
    internal const float Lifetime = 1.34f;
    internal uint Serial, Visit;
    internal bool SameRoom;
    internal Vector2 Bearing;
    private readonly Icon[] _icons = new Icon[Capacity];
    private int _count;
    private bool _edge;
    private TextComponent _label;
    private Image _pointer;
    private string _name;
    internal bool Active => _count > 0;

    private sealed class Icon {
        internal Image Image;
        internal byte Kind;
        internal float Born, Retired;
        internal Vector2 Start;
    }

    internal static Image Image(string name, float size) {
        var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
            .GetComponent<Image>();
        image.transform.SetParent(UiManager.UiGameObject.transform, false);
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = Vector2.one * size;
        return image;
    }

    internal static void Place(Image image, Vector2 point, Vector2 scale, float angle, Color color) {
        var rect = image.rectTransform;
        rect.anchorMax = rect.anchorMin = new Vector2(point.x / 1920, point.y / 1080);
        rect.localScale = new Vector3(scale.x, scale.y, 1f);
        rect.localRotation = Quaternion.Euler(0, 0, angle);
        image.color = color;
        if (!image.gameObject.activeSelf) image.gameObject.SetActive(true);
    }

    internal void Pop(byte kind) {
        var now = Time.unscaledTime;
        if (_count == Capacity) DropOldest();
        if (_count > 0) {
            var prior = _icons[_count - 1];
            prior.Retired = now;
        }
        var icon = _icons[_count++] ??= new Icon { Image = Image("Signal", 88) };
        icon.Kind = kind;
        icon.Born = now;
        icon.Retired = 0;
        icon.Start = Vector2.zero;
        icon.Image.sprite = TextureManager.Signals[kind];
        icon.Image.transform.SetAsLastSibling();
    }

    private void DropOldest() {
        var icon = _icons[0];
        icon.Image.gameObject.SetActive(false);
        --_count;
        for (var i = 0; i < _count; ++i) _icons[i] = _icons[i + 1];
        _icons[_count] = icon;
    }

    internal void Expire() {
        while (_count > 0) DropOldest();
        Visit = 0;
    }

    internal void Dispose() {
        Expire();
        for (var i = 0; i < _icons.Length; ++i) {
            if (_icons[i]?.Image) Object.Destroy(_icons[i].Image.gameObject);
            _icons[i] = null;
        }
        _label?.Destroy();
        _label = null;
        if (_pointer) Object.Destroy(_pointer.gameObject);
        _pointer = null;
        _name = null;
        _edge = false;
    }

    private void Caption(bool show, string name, Vector2 at, Color tint) {
        if (!show) {
            _label?.SetActive(false);
            return;
        }
        if (_label == null) {
            _label = new TextComponent(new ComponentGroup(), at, new Vector2(196, 34), name, 23);
            _label.UsePlainText();
            _name = name;
        }
        if (_name != name) _label.SetText(_name = name);
        _label.SetColor(Color.Lerp(tint, Color.white, .32f));
        _label.SetPosition(at);
        _label.SetActive(true);
    }

    private static readonly Vector2 Center = new(960, 540);

    // Adapted from PartnerHud.PlaceArrow (HKMultiplayerMOD, MIT). Project
    // against the displayed camera. Use a narrow inset to avoid edge chatter.
    internal static Vector2 Edge(Vector2 direction) {
        var half = Center - new Vector2(123, 107);
        var scale = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(direction.x), .0001f),
                              half.y / Mathf.Max(Mathf.Abs(direction.y), .0001f));
        return Center + direction * scale;
    }

    private static Vector2 Separate(Vector2 at, bool wide, List<Rect> occupied) {
        if (!wide && at.x < 516 && at.y > 787) at.y = 784;
        var size = wide ? new Vector2(216, 124) : new Vector2(90, 84);
        var side = wide && (at.x < 200 || at.x > 1720);
        var step = side ? Vector2.up * size.y : Vector2.right * size.x;
        // Reserve the native health, Soul and currency area.
        for (var i = 0; i <= 12; ++i) {
            var next = at + step * ((i + 1) / 2 * (i % 2 == 0 ? 1 : -1));
            if (next.x < size.x * .5f || next.x > 1920 - size.x * .5f ||
                next.y < 70 || next.y > 1010 || next.x < 516 && next.y > 787) continue;
            var box = new Rect(next - size * .5f, size);
            var free = true;
            foreach (var other in occupied)
                if (other.Overlaps(box)) { free = false; break; }
            if (!free) continue;
            occupied.Add(box);
            return next;
        }
        return at;
    }

    private Rect _plate;

    internal static void MeasureName(Camera camera, Transform player, List<Rect> plates, SignalTrack track) {
        if (track != null) track._plate = default;
        var label = player.Find(PlayerManager.UsernameObjectName);
        if (!label || !label.gameObject.activeInHierarchy || !label.TryGetComponent<MeshRenderer>(out var mesh) ||
            !mesh.enabled || mesh.forceRenderingOff) return;
        var bounds = mesh.bounds;
        var min = camera.WorldToViewportPoint(bounds.min);
        var max = camera.WorldToViewportPoint(bounds.max);
        var plate = Rect.MinMaxRect(min.x * 1920, min.y * 1080, max.x * 1920, max.y * 1080);
        if (track != null) track._plate = plate;
        plates.Add(plate);
    }

    internal void Draw(bool show, Camera camera, Transform body, List<Rect> plates, string name,
        Color tint, bool persistent, List<Rect> occupied) {
        var now = Time.unscaledTime;
        while (_count > 0 && (now - _icons[0].Born >= Lifetime ||
               _icons[0].Retired > 0 && now - _icons[0].Retired >= .58f)) DropOldest();

        if (!show || !Active && !(persistent && body)) {
            Hide();
            return;
        }
        var direction = Vector2.zero;
        var nameInView = false;
        var at = new Vector2(1750, 795);
        if (body) {
            var world = body.position;
            var view = camera.WorldToViewportPoint(world);
            var point = new Vector2(view.x * 1920, view.y * 1080);
            var inset = _edge ? 12f : 0f;
            _edge = view.z < 0 || point.x < inset || point.x > 1920 - inset ||
                    point.y < inset || point.y > 1080 - inset;
            if (_edge) {
                direction = (point - Center).normalized;
                if (view.z < 0) direction = -direction;
                at = Edge(direction);
                var label = _plate.center;
                nameInView = plates != null && label.x is > 58 and < 1862 && label.y is > 9 and < 1071;
            } else {
                if (!Active) {
                    Hide();
                    return;
                }
                var top = camera.WorldToViewportPoint(world + Vector3.up * 1.08f).y * 1080;
                if (plates != null) {
                    top = Mathf.Max(top, _plate.yMax);
                    top += PartnerTools.PlaceLabel(plates, new Rect(point.x - 62, top, 124, 108), 3, reserve: false);
                }
                at = new Vector2(Mathf.Clamp(point.x, 52, 1868), Mathf.Clamp(top + 58, 74, 1014));
            }
        } else {
            direction = Bearing;
            _edge = direction.sqrMagnitude > 0;
            if (_edge) at = Edge(direction);
        }

        var caption = !body || _edge;
        at = Separate(at, caption, occupied);
        // A descending Knight's world name may still be on screen below us.
        Caption(caption && !nameInView, name, at + Vector2.down * (Active ? 46 : 13), tint);
        if (_edge) {
            if (!_pointer) {
                _pointer = Image("Partner direction", 32);
                _pointer.sprite = TextureManager.SignalTip;
            }
            var origin = Active ? at + Vector2.up * 12 : at + Vector2.up * 18;
            var tip = origin + direction * (Active ? 48 : 0);
            if (direction.y < -.4f && Active && !nameInView) tip = origin + new Vector2(50 * Mathf.Sign(direction.x), -13);
            Place(_pointer, tip, Vector2.one, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, tint);
        } else if (_pointer) _pointer.gameObject.SetActive(false);

        if (!Active) return;
        var anchor = at + (caption ? Vector2.up * 10 : Vector2.zero);
        for (var i = 0; i < _count; i++) Animate(_icons[i], _count - 1 - i, anchor, now, caption);
    }

    private void Hide() {
        if (_pointer) _pointer.gameObject.SetActive(false);
        _label?.SetActive(false);
        for (var i = 0; i < _count; ++i) _icons[i].Image.gameObject.SetActive(false);
    }

    private static void Animate(Icon icon, int depth, Vector2 at, float now, bool compact) {
        var age = now - icon.Born;
        var alpha = Mathf.Clamp01((Lifetime - age) / .28f);
        var pop = Mathf.Exp(-age * 11f);
        var wave = Mathf.Cos(age * 31f);
        var size = 1f - .62f * pop * wave;
        var squash = pop * Mathf.Sin(age * 36f) * .28f;
        var tilt = icon.Kind switch {
            0 => Mathf.Sin(age * 20f) * pop * 32f,
            1 => Mathf.Sin(age * 33f) * pop * 13f,
            2 => 28f * pop * wave,
            _ => -7f * Mathf.SmoothStep(0, 1, (age - .12f) * 6) + 17f * pop * wave
        };
        var dy = age * 8 - pop * wave * 16f;
        if (depth != 0) {
            var elapsed = now - icon.Retired;
            var t = Mathf.Clamp01(elapsed / .58f);
            var step = 1f - Mathf.Exp(-elapsed * 21);
            alpha *= (1 - t * t) * (1 - depth * .11f);
            size *= 1 - (.17f * depth + t * .17f) * step;
            var offset = new Vector2(depth % 2 == 0 ? 27 : -25, 43 + depth * 16 + elapsed * 90);
            if (at.y > 916 || at.y > 640 && at.x < 520) offset = new Vector2((at.x > 960 ? -1 : 1) * offset.y, offset.x);
            icon.Start = Vector2.Lerp(icon.Start, offset * step, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 42));
            at += icon.Start;
        }
        var scale = new Vector2(1 - squash, 1 + squash) * (size * (compact ? .8f : 1));
        Place(icon.Image, at + Vector2.up * dy, scale, tilt, new Color(1, 1, 1, alpha));
    }
}

internal sealed class SignalWheel {
    private readonly Image[] _icons = new Image[4];
    private static readonly Vector2[] Directions = { Vector2.up, Vector2.left, Vector2.right, Vector2.down };
    private int _last;
    private float _until;

    internal SignalWheel() {
        for (var i = 0; i < 4; i++) {
            _icons[i] = SignalTrack.Image("Signal selector", 56);
            _icons[i].sprite = TextureManager.Signals[i];
        }
    }

    internal void Highlight(int index) {
        _last = index;
        _until = Time.unscaledTime + .18f;
    }

    internal void Draw(bool active) {
        for (var i = 0; i < _icons.Length; ++i) {
            if (!active) {
                _icons[i].gameObject.SetActive(false);
                continue;
            }
            var chosen = i == _last && _until > Time.unscaledTime;
            SignalTrack.Place(_icons[i], new Vector2(1536, 208) + Directions[i] * 56,
                Vector2.one * (chosen ? 1.26f : 1), 0, new Color(1, 1, 1, chosen ? 1 : .83f));
        }
    }

    internal void Dispose() {
        foreach (var image in _icons) Object.Destroy(image.gameObject);
    }
}
