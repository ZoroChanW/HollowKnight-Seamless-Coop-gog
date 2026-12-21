// Adapted from HKMultiplayerMOD f982e76b (MIT, Yesid Robayo). See THIRD_PARTY.md.
// SharedMapMarkers with local map visibility and finite, personal pin inventory.
using System.Collections.Generic;
using System.IO;
using Hkmp.Networking.Packet.Data;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class PartnerTools {
    private const float CheckInterval = 1f;

    private const int MaxPerColor = 32;

    private const float MaxCoordinate = 1000f;

    private static readonly string[] Lists = { "placedMarkers_r", "placedMarkers_b", "placedMarkers_y", "placedMarkers_w" };
    private readonly Dictionary<ClientPlayerData, List<Vector3>[]> _partners = new();

    private readonly List<GameObject> _copies = new();
    private readonly List<Vector3>[] _sent = { new(), new(), new(), new() };

    private GameMap _map;
    private bool _dirty;
    private float _check;

    private void CheckPins(PlayerData pd, float now, bool resend) {
        if (_dirty && _map && now >= _drawAt) ShowPins(_map);
        if (now < _check && !resend) return;
        _check = now + CheckInterval;
        var changed = resend;
        for (var i = 0; i < Lists.Length; i++) {
            var list = pd.GetVariable<List<Vector3>>(Lists[i]);
            if (list == null || Same(list, _sent[i])) {
                continue;
            }

            _sent[i].Clear();
            _sent[i].AddRange(list);
            changed = true;
        }

        if (!changed) return;
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        foreach (var list in _sent) {
            var count = Mathf.Min(MaxPerColor, list.Count);
            writer.Write((byte) count);
            for (var i = 0; i < count; i++) {
                writer.Write(list[i].x);
                writer.Write(list[i].y);
                writer.Write(list[i].z);
            }
        }
        if (bytes.Length <= 1024) Send(ObservationId.Pins, bytes.ToArray());
    }

    private static bool Same(List<Vector3> a, List<Vector3> b) {
        if (a.Count != b.Count) {
            return false;
        }

        for (var i = 0; i < a.Count; i++) {
            if (a[i] != b[i]) {
                return false;
            }
        }

        return true;
    }
    private void OnMarkers(ClientPlayerData peer, BinaryReader reader) {
        var lists = new List<Vector3>[Lists.Length];
        for (var c = 0; c < Lists.Length; c++) {
            var count = Mathf.Min(reader.ReadByte(), (byte) MaxPerColor);
            lists[c] = new List<Vector3>(count);
            for (var i = 0; i < count; i++) {
                var point = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                if (Valid(point.x) && Valid(point.y) && Valid(point.z)) {
                    lists[c].Add(point);
                }
            }
        }

        if (_partners.TryGetValue(peer, out var previous) && Same(previous[0], lists[0]) &&
            Same(previous[1], lists[1]) && Same(previous[2], lists[2]) && Same(previous[3], lists[3])) return;
        _partners[peer] = lists;
        _dirty = true;
    }

    internal void ClosePins() {
        _map = null;
        DestroyCopies();
    }

    private static bool Valid(float value) => !float.IsNaN(value) && Mathf.Abs(value) <= MaxCoordinate;
    internal void OpenPins(GameMap map) {
        // SetupMapMarkers runs before the room sprites become visible.
        _map = map;
        _dirty = true;
        _drawAt = Time.unscaledTime + .2f;
    }

    private float _drawAt;

    private void ShowPins(GameMap map) {
        DestroyCopies();
        _dirty = false;
        if (!map || !PlayerData.instance.hasMap) return;
        var templates = new[] { map.mapMarkersRed, map.mapMarkersBlue, map.mapMarkersYellow, map.mapMarkersWhite };
        foreach (var lists in _partners.Values) {
            for (var c = 0; c < Lists.Length; c++) {
                var template = templates[c] != null && templates[c].Length > 0 ? templates[c][0] : null;
                if (!template || !template.TryGetComponent<SpriteRenderer>(out var sprite)) {
                    continue;
                }

                foreach (var point in lists[c]) {
                    var world = template.transform.parent.TransformPoint(point);
                    if (!MapManager.Visible(map, world)) continue;
                    // As in HKMultiplayerMOD RemoteAvatar, borrow only the art.
                    // The native Collider child registers InvMarker with the
                    // owner's edit cursor and outlives the copy in its selection.
                    var copy = new GameObject("Partner pin") { layer = template.layer };
                    copy.transform.SetParent(template.transform.parent, false);
                    copy.transform.localPosition = point;
                    copy.transform.localScale = template.transform.localScale;
                    var pin = copy.AddComponent<SpriteRenderer>();
                    pin.sprite = sprite.sprite;
                    pin.sharedMaterial = sprite.sharedMaterial;
                    pin.color = sprite.color;
                    pin.sortingLayerID = sprite.sortingLayerID;
                    pin.sortingOrder = sprite.sortingOrder;
                    _copies.Add(copy);
                }
            }
        }
    }

    private void DestroyCopies() {
        foreach (var copy in _copies) {
            if (copy != null) {
                Object.Destroy(copy);
            }
        }

        _copies.Clear();
    }
}
