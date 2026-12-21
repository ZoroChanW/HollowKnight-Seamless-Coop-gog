using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the rotation of the entity.
internal class RotationComponent : EntityComponent {
    /// <summary>
    /// The last rotation of the entity.
    /// </summary>
    private Vector3 _lastRotation;

    // The orbit root rotates. The native children also change radius during
    // attacks. Move the real hitboxes and sprites together, including rage.
    private readonly (Transform Host, Transform Client)[] _parts;
    private readonly (Vector2 Offset, bool Active)[] _lastParts;

    public RotationComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        bool orbit = false
    ) : base(netClient, entityId, gameObject) {
        if (orbit) {
            var host = gameObject.Host.transform;
            var replica = gameObject.Client.transform;
            _parts = new[] {
                (host.Find("Shield"), replica.Find("Shield")),
                (host.Find("Shield 2"), replica.Find("Shield 2"))
            };
            _lastParts = new (Vector2, bool)[_parts.Length];
        }
        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdateRotation;
    }

    /// <summary>
    /// Callback method to check for rotation updates.
    /// </summary>
    private void OnUpdateRotation() {
        if (IsControlled) {
            return;
        }

        if (GameObject.Host == null) {
            return;
        }

        var transform = GameObject.Host.transform;

        var newRotation = transform.rotation.eulerAngles;
        var changed = newRotation != _lastRotation;
        if (_parts != null) {
            for (int i = 0; i < _parts.Length; i++) {
                var child = _parts[i].Host;
                if (!child) return;
                Vector2 offset = child.localPosition;
                var active = child.gameObject.activeSelf;
                changed |= _lastParts[i].Offset != offset || _lastParts[i].Active != active;
                _lastParts[i] = (offset, active);
            }
        }
        if (changed) {
            _lastRotation = newRotation;

            var data = new EntityNetworkData {
                Type = EntityComponentType.Rotation
            };
            data.Packet.Write(newRotation.z);
            if (_lastParts != null) {
                foreach (var (offset, active) in _lastParts) {
                    data.Packet.Write(offset.x);
                    data.Packet.Write(offset.y);
                    data.Packet.Write(active);
                }
            }

            SendData(data);
        }
    }

    /// <inheritdoc />
    public override void InitializeHost() {
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (data.Packet.Remaining != sizeof(float) + (_parts?.Length ?? 0) * (2 * sizeof(float) + 1)) return;
        var rotation = data.Packet.ReadFloat();
        if (!float.IsFinite(rotation)) return;
        if (_parts != null) {
            foreach (var (host, replica) in _parts) {
                var x = data.Packet.ReadFloat();
                var y = data.Packet.ReadFloat();
                var active = data.Packet.ReadBool();
                if (!float.IsFinite(x) || !float.IsFinite(y)) return;
                Apply(host);
                Apply(replica);

                void Apply(Transform child) {
                    if (!child) return;
                    child.localPosition = new Vector3(x, y, child.localPosition.z);
                    if (child.gameObject.activeSelf != active) child.gameObject.SetActive(active);
                }
            }
        }

        SetRotation(GameObject.Host);
        SetRotation(GameObject.Client);
        
        void SetRotation(GameObject obj) {
            // A transfer may include the last angle of a retired object.
            if (!obj) return;
            var transform = obj.transform;
            var eulerAngles = transform.eulerAngles;
            transform.eulerAngles = new Vector3(
                eulerAngles.x,
                eulerAngles.y,
                rotation
            );
        }
    }

    /// <inheritdoc />
    public override void Destroy() {
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdateRotation;
    }
}
