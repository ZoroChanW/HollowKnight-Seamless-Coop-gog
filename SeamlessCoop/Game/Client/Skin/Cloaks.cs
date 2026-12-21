// Adapted from HKMultiplayerMOD KnightColors.cs f982e76b (MIT, Yesid Robayo).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hkmp.Game.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hkmp.Game.Client.Skin;

internal static class CloakColors {
    public static readonly (string Id, Color32 Base)[] All = {
        ("red", new Color32(0xC0, 0x28, 0x2D, 255)),
        ("orange", new Color32(0xE0, 0x70, 0x20, 255)),
        ("yellow", new Color32(0xE0, 0xC0, 0x20, 255)),
        ("lime", new Color32(0x8C, 0xC8, 0x32, 255)),
        ("green", new Color32(0x2E, 0x9E, 0x44, 255)),
        ("teal", new Color32(0x1F, 0xA1, 0x92, 255)),
        ("cyan", new Color32(0x30, 0xB8, 0xD8, 255)),
        ("blue", new Color32(0x2F, 0x5F, 0xD0, 255)),
        ("purple", new Color32(0x7A, 0x3F, 0xC8, 255)),
        ("magenta", new Color32(0xC0, 0x3A, 0xB0, 255)),
        ("pink", new Color32(0xE8, 0x6F, 0xA8, 255)),
        ("brown", new Color32(0x8A, 0x5A, 0x32, 255)),
        ("white", new Color32(0xE8, 0xE8, 0xE8, 255)),
        ("gray", new Color32(0x80, 0x80, 0x80, 255)),
        ("black", new Color32(0x2A, 0x2A, 0x2A, 255))
    };

    public const int MinShade = -2;
    public const int MaxShade = 2;

    public static int IndexOf(string id) {
        for (var i = 0; i < All.Length; i++) {
            if (All[i].Id == id) {
                return i;
            }
        }

        return -1;
    }

    public static Color32 Shaded(Color32 color, int shade) {
        Color c = color;
        c = Mathf.Clamp(shade, MinShade, MaxShade) switch {
            -2 => c * 0.45f,
            -1 => c * 0.7f,
            1 => Color.Lerp(c, Color.white, 0.3f),
            2 => Color.Lerp(c, Color.white, 0.55f),
            _ => c
        };
        c.a = 1f;
        return c;
    }
}

internal static class KnightRecolor {
    private const float CloakBaseLuminance = 0.321f;

    public static Color32[] Apply(Color32[] source, Color32 cloak) {
        var result = new Color32[source.Length];
        for (var i = 0; i < source.Length; i++) {
            var p = source[i];
            result[i] = p.a == 0 ? p : Recolor(p, cloak);
        }

        return result;
    }

    private static Color32 Recolor(Color32 p, Color32 cloak) {
        int r = p.r, g = p.g, b = p.b;
        var max = System.Math.Max(r, System.Math.Max(g, b));
        var min = System.Math.Min(r, System.Math.Min(g, b));
        var weight = Mathf.Clamp01((b - r - 6) / 12f);
        if (weight <= 0f || b < g || max - min > 0x40 || max >= 0xC0) {
            return p;
        }

        var f = (0.299f * r + 0.587f * g + 0.114f * b) / 255f / CloakBaseLuminance;
        float tr, tg, tb;
        if (f <= 1f) {
            tr = cloak.r * f;
            tg = cloak.g * f;
            tb = cloak.b * f;
        } else {
            var lift = Mathf.Min(1f, (f - 1f) * 0.5f);
            tr = cloak.r + (255 - cloak.r) * lift;
            tg = cloak.g + (255 - cloak.g) * lift;
            tb = cloak.b + (255 - cloak.b) * lift;
        }

        return new Color32(Mix(r, tr, weight), Mix(g, tg, weight), Mix(b, tb, weight), p.a);
    }

    private static byte Mix(int original, float tinted, float weight) =>
        (byte) Mathf.Clamp(original + (tinted - original) * weight, 0f, 255f);
}

// Only body atlases are eligible. Never replace a shared material, attack
// texture, active skin override or a third-party property block.
internal sealed class Cloaks {
    private sealed class Entry {
        internal Texture2D Texture;
        internal Task<Color32[]> Job;
    }

    private readonly Dictionary<(Texture Source, byte Palette), Entry> _textures = new();
    private readonly Dictionary<Texture, Color32[]> _sources = new();
    private readonly HashSet<Texture> _reading = new();
    private readonly List<(Renderer Renderer, Texture Applied, MaterialPropertyBlock Original)> _drawn = new();
    private readonly Stack<MaterialPropertyBlock> _blocks = new();
    private IEnumerable<ClientPlayerData> _players;
    private Texture _pendingRead;
    private readonly Dictionary<ushort, byte> _worn = new();
    private readonly ModSettings _settings;
    private MaterialPropertyBlock _block;
    private float _cleanup;
    private int _generation;
    private static readonly int Main = Shader.PropertyToID("_MainTex");

    internal readonly Outfits Outfits;
    private MeshFilter _view;
    private ushort _subject;

    internal Cloaks(ModSettings settings) {
        _settings = settings;
        Outfits = new Outfits(settings);
    }

    internal void Observe(MeshFilter mesh, ushort id) {
        _view = mesh;
        _subject = id;
    }
    internal int ColorIndex => CloakColors.IndexOf(_settings.CloakColor);
    internal int Shade => Mathf.Clamp(_settings.CloakShade, CloakColors.MinShade, CloakColors.MaxShade);
    internal byte Local => ColorIndex == -1 ? (byte) 0 : (byte) (1 + ColorIndex * 5 + Shade + 2);

    // HKMultiplayerMOD SessionMenu.ChangeCloak, adapted to native left/right options.
    internal void SetColor(int index) =>
        _settings.CloakColor = index < 0 ? string.Empty : CloakColors.All[index].Id;

    internal void SetShade(int value) =>
        _settings.CloakShade = Mathf.Clamp(value, CloakColors.MinShade, CloakColors.MaxShade);

    internal Color Identity(ushort id) {
        if (!_worn.TryGetValue(id, out var code) || code == 0) return Color.white;
        return CloakColors.Shaded(CloakColors.All[(code - 1) / 5].Base, (code - 1) % 5 - 2);
    }

    internal void Receive(byte[] roster) {
        if (roster.Length % 3 != 0) return;
        _worn.Clear();
        for (var i = 0; i < roster.Length; i += 3) {
            if (roster[i + 2] is > 0 and <= 75)
                _worn[(ushort) (roster[i] | (roster[i + 1] << 8))] = roster[i + 2];
        }
    }

    private void ReadSource(Texture vanilla) {
        if (!_reading.Add(vanilla)) return;
        var generation = _generation;
        var target = RenderTexture.GetTemporary(vanilla.width, vanilla.height, 0, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.sRGB);
        Graphics.Blit(vanilla, target);
        AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32, request => {
            RenderTexture.ReleaseTemporary(target);
            if (_generation != generation) return;
            _reading.Remove(vanilla);
            _sources[vanilla] = request.hasError ? null : request.GetData<Color32>().ToArray();
        });
    }

    private readonly List<tk2dBaseSprite> _effects = new();

    // HKMultiplayerMOD Skins.ApplyToEffects / ApplyToEffectSprites (MIT).
    // HKMP spawns child effects after the avatar is created. Collect only
    // the active children of this owner. Never paint a detached pooled actor.
    private void PaintKnight(GameObject body, byte code, ushort? peer = null) {
        if (!body) return;
        var custom = Outfits.HasOutfit(peer);
        if (!custom && code == 0) return;
        Paint(body, code, peer);
        if (!custom) return;
        body.GetComponentsInChildren(_effects);
        foreach (var sprite in _effects) {
            if (!sprite || sprite.gameObject == body || !sprite.Collection) continue;
            var name = sprite.Collection.spriteCollectionName;
            if (Skins.CollectionFiles.ContainsKey(name)) Paint(sprite.gameObject, 0, peer, name);
        }
        _effects.Clear();
    }

    private void Paint(GameObject body, byte code, ushort? peer = null, string collection = null) {
        if (!body || !body.TryGetComponent<Renderer>(out var renderer) || !renderer.sharedMaterial) return;
        if (collection == null) {
            if (!body.TryGetComponent<tk2dBaseSprite>(out var sprite) || !sprite.Collection) return;
            collection = sprite.Collection.spriteCollectionName;
        }
        var skin = Outfits.Atlas(peer, collection);
        if (!skin && (code == 0 || collection is not ("Knight" or "Knight Dream Gate Cln"))) return;
        var source = renderer.sharedMaterial.mainTexture;
        if (!source || source.width > 4096 || source.height > 4096) return;
        renderer.GetPropertyBlock(_block);
        var current = _block.GetTexture(Main);
        if (current && current != source) return;
        if (skin) {
            if (skin != current) Apply(renderer, skin);
            return;
        }
        if (!_textures.TryGetValue((source, code), out var entry)) {
            if (!_sources.TryGetValue(source, out var pixels)) {
                if (_sources.Count < 2 && !_reading.Contains(source) && SystemInfo.supportsAsyncGPUReadback)
                    _pendingRead = source;
                return;
            }
            if (pixels == null || _textures.Count >= 12) return;
            var color = CloakColors.Shaded(CloakColors.All[(code - 1) / 5].Base, (code - 1) % 5 - 2);
            _textures[(source, code)] = new Entry { Job = Task.Run(() => KnightRecolor.Apply(pixels, color)) };
            return;
        }
        if (!entry.Texture) return;
        if (current != entry.Texture) Apply(renderer, entry.Texture);
    }

    // A tk2d renderer can change collections on any animation frame. Borrow
    // its property block only for this draw, never pin the outgoing atlas.
    private void Apply(Renderer renderer, Texture texture) {
        MaterialPropertyBlock original = null;
        if (!_block.isEmpty) {
            original = _blocks.Count == 0 ? new MaterialPropertyBlock() : _blocks.Pop();
            renderer.GetPropertyBlock(original);
        }
        _drawn.Add((renderer, texture, original));
        _block.SetTexture(Main, texture);
        renderer.SetPropertyBlock(_block);
    }

    internal void Restore() {
        foreach (var (renderer, applied, original) in _drawn) {
            if (renderer) {
                renderer.GetPropertyBlock(_block);
                if (_block.GetTexture(Main) == applied) renderer.SetPropertyBlock(original);
            }
            if (original != null) {
                original.Clear();
                _blocks.Push(original);
            }
        }
        _drawn.Clear();
    }

    internal void Update(IEnumerable<ClientPlayerData> players) {
        _players = players;
        _block ??= new MaterialPropertyBlock();
        if (_pendingRead) ReadSource(_pendingRead);
        _pendingRead = null;
        if (Time.unscaledTime >= _cleanup) {
            _cleanup = Time.unscaledTime + 1;
            foreach (var key in _textures.Keys.ToArray()) {
                var entry = _textures[key];
                // Keep worn palettes warm while their owner is in a different form.
                if (entry.Job != null || key.Source && entry.Texture &&
                    (key.Palette == Local || _worn.ContainsValue(key.Palette))) continue;
                if (entry.Texture) Object.Destroy(entry.Texture);
                _textures.Remove(key);
            }
            if (Local == 0 && _worn.Count == 0) _sources.Clear();
        }
        foreach (var pair in _textures) {
            var entry = pair.Value;
            if (entry.Job is not { IsCompleted: true } job) continue;
            entry.Job = null;
            var source = pair.Key.Source;
            if (job.IsFaulted || !source) continue;
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false) {
                name = "Seamless cloak", filterMode = source.filterMode, wrapMode = source.wrapMode
            };
            texture.SetPixels32(job.Result);
            texture.Apply(false, true);
            entry.Texture = texture;
            break;
        }
    }

    internal void Draw() {
        if (_players == null) return;
        if (_drawn.Count != 0) Restore();
        if (HeroController.instance) PaintKnight(HeroController.instance.gameObject, Local);
        foreach (var player in _players)
            if (player.IsInLocalScene && player.SkinId == 0)
                PaintKnight(player.PlayerObject, _worn.TryGetValue(player.Id, out var color) ? color : (byte) 0, player.Id);
        if (_view && _view.gameObject.activeInHierarchy)
            Paint(_view.gameObject, _worn.TryGetValue(_subject, out var shade) ? shade : (byte) 0, _subject, "Knight");
    }

    internal void Reset() {
        _generation++;
        Restore();
        _players = null;
        _pendingRead = null;
        foreach (var entry in _textures.Values) if (entry.Texture) Object.Destroy(entry.Texture);
        _textures.Clear();
        _sources.Clear();
        _reading.Clear();
        _worn.Clear();
        _effects.Clear();
        _view = null;
        Outfits.Reset();
    }
}
