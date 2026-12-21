using System.Collections.Generic;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Game.Client.Entity.Component; 

/// <inheritdoc />
/// This component manages the activation of the children of an entity.
internal class ChildrenActivationComponent : EntityComponent {
    private readonly List<GameObject> _hostChildren;
    private readonly List<GameObject> _clientChildren;

    private bool? _lastActive;
    
    public ChildrenActivationComponent(
        NetClient netClient, 
        ushort entityId, 
        HostClientPair<GameObject> gameObject,
        bool damageOnly
    ) : base(netClient, entityId, gameObject) {
        _hostChildren = gameObject.Host.GetChildren();
        _clientChildren = gameObject.Client.GetChildren();
        // HKMultiplayerMOD EnemySync.ApplyQueuedParts (bffda9d, MIT).
        // A one-time wake can precede the next simulator or joining client.
        // Keep the damage child on both copies, without waking its siblings.
        if (damageOnly) {
            _hostChildren.RemoveAll(child => !child.GetComponent<DamageHero>());
            _clientChildren.RemoveAll(child => !child.GetComponent<DamageHero>());
        }
        if (_hostChildren.Count == 0) return;

        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdate;
    }

    /// <summary>
    /// Report activation changes, including the initial authoritative value.
    /// </summary>
    private void OnUpdate() {
        if (IsControlled) {
            return;
        }

        if (GameObject.Host == null) {
            return;
        }

        var newActive = _hostChildren[0].activeSelf;
        if (newActive != _lastActive) {
            _lastActive = newActive;

            var data = new EntityNetworkData {
                Type = EntityComponentType.ChildrenActivation
            };
            data.Packet.Write(newActive);

            SendData(data);
        }
    }

    /// <inheritdoc />
    public override void InitializeHost() {
        _lastActive = null;
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled) {
            return;
        }

        var newActive = data.Packet.ReadBool();

        foreach (var child in _hostChildren) {
            child.SetActive(newActive);
        }
        foreach (var child in _clientChildren) {
            child.SetActive(newActive);
        }
    }

    /// <inheritdoc />
    public override void Destroy() {
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdate;
    }
}
