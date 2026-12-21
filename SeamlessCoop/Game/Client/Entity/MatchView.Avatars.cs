using System.Collections.Generic;
using Hkmp.Ui;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class MatchView {
    // Adapted from HKMultiplayerMOD FriendlyDuel.UpdateTargets, EnsureTarget
    // and DestroyTarget(s), a0dfef8, MIT. Scope the view to the actual HKMP
    // avatar, never attach an enemy collider or change Team / global PvP.
    private enum Role { Opponent, Bystander, Eliminated, Teammate }
    private static readonly Dictionary<ClientPlayerData, Avatar> Avatars = new();
    private readonly List<ClientPlayerData> _scratch = new();

    internal void UpdateAvatars(IEnumerable<ClientPlayerData> peers, HashSet<ushort> alive = null,
        HashSet<ushort> fallen = null, bool playing = false) {
        var client = ObservationClient.Instance;
        var fade = client?.Partners.Settings.TeammateTransparency ?? 0;
        var watch = SessionMenu.Spectator;
        if (fade != 0 && (client.RemoteView || watch?.Watching != null || watch?.ShowingSpectatorControls == true))
            fade = 0;
        if (alive == null && fade == 0 && Avatars.Count == 0) return;
        _scratch.Clear();
        _scratch.AddRange(Avatars.Keys);
        foreach (var peer in peers) {
            if (!peer.IsInLocalScene || !peer.PlayerObject || !peer.PlayerContainer || peer.IsDead) continue;
            // A match owns visibility while playing. Never stack two fades.
            var role = fallen?.Contains(peer.Id) == true ? Role.Eliminated :
                !playing ? Role.Teammate : alive.Contains(peer.Id) ? Role.Opponent : Role.Bystander;
            if (role == Role.Teammate && fade == 0) continue;
            _scratch.Remove(peer);
            if (!Avatars.TryGetValue(peer, out var view) || view.Body != peer.PlayerObject || view.Role != role) {
                Forget(peer);
                Avatars[peer] = view = new Avatar(peer, role);
            }
            view.Apply(role == Role.Bystander ? .35f : 1f - fade / 100f);
        }
        foreach (var peer in _scratch) Forget(peer);
    }

    internal static void Forget(ClientPlayerData peer) {
        if (Avatars.TryGetValue(peer, out var view)) {
            view.Restore();
            Avatars.Remove(peer);
        }
    }

    private void ClearAvatars() {
        foreach (var view in Avatars.Values) view.Restore();
        Avatars.Clear();
        _scratch.Clear();
    }

    private sealed class Avatar {
        // TextMesh stores 8-bit channels. Compare the same value it returns on readback.
        private static readonly Color Red = new Color32(255, 66, 59, 255);
        internal readonly GameObject Body;
        internal readonly Role Role;
        private readonly List<Renderer> _hidden;
        private readonly Collider2D _body;
        private readonly tk2dSprite _sprite;
        private readonly TextMesh _name;
        private readonly MeshRenderer _label;
        private readonly GameObject _crossed;
        private readonly bool _visible;
        private Color _color;
        private float _alpha, _dimmed = -1f, _factor;

        internal Avatar(ClientPlayerData peer, Role role) {
            Body = peer.PlayerObject;
            Role = role;
            if (role == Role.Eliminated) {
                _hidden = new List<Renderer>();
                HideMeshes(peer.PlayerContainer, _hidden);
                if (Body.TryGetComponent<Collider2D>(out var body) && body.enabled) {
                    _body = body;
                    body.enabled = false;
                }
            } else if (role is Role.Bystander or Role.Teammate) {
                _sprite = Body.GetComponent<tk2dSprite>();
            } else {
                var label = peer.PlayerContainer.transform.Find(PlayerManager.UsernameObjectName);
                if (!label) return;
                _name = label.GetComponent<TextMesh>();
                _label = label.GetComponent<MeshRenderer>();
                _color = _name.color;
                _visible = label.gameObject.activeSelf;
                if (!_visible) label.gameObject.SetActive(true);
                _crossed = CrossedNails();
            }
        }

        // As with PartnerPins, borrow the native sprite only. Instantiating
        // the inventory object would also create an item collider and scripts.
        private GameObject CrossedNails() {
            var source = GameCameras.instance.hudCamera.transform.Find("Inventory/Inv/Inv_Items/Nail");
            if (!source || !source.TryGetComponent<InvNailSprite>(out var nail) || !nail.level1) return null;
            var bounds = _label.localBounds;
            var height = bounds.size.y;
            var mark = new GameObject("Crossed Nails");
            mark.transform.SetParent(_name.transform, false);
            mark.transform.localPosition = new Vector3(bounds.min.x - .75f * height, bounds.center.y, 0f);
            mark.transform.localScale = Vector3.one * (1.4f * height / nail.level1.bounds.size.y);
            for (var side = -1; side <= 1; side += 2) {
                var copy = new GameObject("Nail") { layer = _name.gameObject.layer };
                copy.transform.SetParent(mark.transform, false);
                copy.transform.localRotation = Quaternion.Euler(0f, 0f, side * 45f);
                var blade = copy.AddComponent<SpriteRenderer>();
                blade.sprite = nail.level1;
                blade.color = Color.Lerp(Red, Color.white, .4f);
                blade.sortingLayerID = _label.sortingLayerID;
                blade.sortingOrder = _label.sortingOrder;
            }
            return mark;
        }

        internal void Apply(float factor) {
            if (_crossed) {
                var show = _label.enabled && !_label.forceRenderingOff;
                if (show != _crossed.activeSelf) _crossed.SetActive(show);
            }
            if (_name && _name.color != Red) {
                _color = _name.color;
                _name.color = Red;
            }
            if (!_sprite) return;
            // Adjust only vertex alpha. Leave skin, cloak and flash materials intact.
            // Rebase on external writes but never multiply our previous output.
            var color = _sprite.color;
            if (color.a != _dimmed) _alpha = color.a;
            else if (factor == _factor) return;
            _factor = factor;
            color.a = _alpha * factor;
            _sprite.color = color;
            _dimmed = _sprite.color.a;
        }

        internal void Restore() {
            if (_hidden != null) ShowMeshes(_hidden);
            if (_body) _body.enabled = true;
            if (_name) {
                if (_crossed) {
                    _crossed.SetActive(false);
                    Object.Destroy(_crossed);
                }
                if (_name.color == Red) _name.color = _color;
                if (!_visible) _name.gameObject.SetActive(false);
            }
            if (_sprite && _sprite.color.a == _dimmed) {
                var color = _sprite.color;
                color.a = _alpha;
                _sprite.color = color;
            }
        }
    }
}
