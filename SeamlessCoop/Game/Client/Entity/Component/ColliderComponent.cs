using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Game.Client.Entity.Component; 

/// <inheritdoc />
/// This component manages the <see cref="Collider2D"/> unity component of an entity.
internal class ColliderComponent : EntityComponent {
    /// <summary>
    /// Host-client pair for the box collider of the entity.
    /// </summary>
    private readonly HostClientPair<Collider2D> _collider;

    private readonly bool _child;
    private readonly Rigidbody2D _body;
    private (RigidbodyType2D Type, bool Simulated, bool Trigger)? _motion;
    private bool? _lastEnabled;
    internal SpawnJarComponent Jar { get; set; }

    public ColliderComponent(
        NetClient netClient, 
        ushort entityId, 
        HostClientPair<GameObject> gameObject,
        HostClientPair<Collider2D> collider,
        bool child,
        Rigidbody2D body
    ) : base(netClient, entityId, gameObject) {
        _child = child;
        _body = body;
        _collider = collider;

        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdateCollider;
    }

    /// <summary>
    /// Callback for checking the collider each update.
    /// </summary>
    private void OnUpdateCollider() {
        if (IsControlled) {
            return;
        }

        if (_collider.Host == null) {
            return;
        }

        var newEnabled = _child ? _collider.Host.gameObject.activeSelf : _collider.Host.enabled;
        var motion = _body ? (_body.bodyType, _body.simulated, _collider.Host.isTrigger) : default;
        if (_lastEnabled == newEnabled && (!_body || _motion == motion)) return;
        _lastEnabled = newEnabled;

        var data = new EntityNetworkData { Type = EntityComponentType.Collider };
        data.Packet.Write(newEnabled);
        if (_body) {
            // Keep v25's enabled byte first. Older peers ignore the length-delimited tail.
            _motion = motion;
            data.Packet.Write((byte) motion.bodyType);
            data.Packet.Write(motion.simulated);
            data.Packet.Write(motion.isTrigger);
        }
        SendData(data);
    }

    // Adapted from HKMultiplayerMOD EnemySync (f982e76b, MIT). Only the
    // simulation body resumes physics. The visible replica remains interpolated.
    internal bool HasMotion => _body && _collider.Host && _motion.HasValue;

    internal void RestoreBody() {
        if (!HasMotion) return;
        var motion = _motion.Value;
        _body.bodyType = motion.Type;
        _body.simulated = motion.Simulated;
        _collider.Host.isTrigger = motion.Trigger;
        if (motion is { Type: RigidbodyType2D.Dynamic, Simulated: true } && _body.gameObject.activeInHierarchy)
            _body.WakeUp();
    }

    /// <inheritdoc />
    public override void InitializeHost() {
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled || data.Packet.Remaining is not (1 or 4)) return;

        var enabled = data.Packet.ReadBool();
        if (_body && data.Packet.Remaining == 3) {
            var kind = data.Packet.ReadByte();
            if (kind > (byte) RigidbodyType2D.Static) return;
            _motion = ((RigidbodyType2D) kind, data.Packet.ReadBool(), data.Packet.ReadBool());
        } else {
            _motion = null;
        }
        if (_child) {
            _collider.Host.gameObject.SetActive(enabled);
            _collider.Client.gameObject.SetActive(enabled);
            return;
        }
        if (_collider.Host != null) {
            _collider.Host.enabled = enabled;
        }

        if (_collider.Client != null) {
            _collider.Client.enabled = enabled;
            Jar?.PresentFall(enabled, alreadyInSceneUpdate);
        }
    }

    /// <inheritdoc />
    public override void Destroy() {
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdateCollider;
    }
}
