using Hkmp.Api.Client;
using UnityEngine;

namespace Hkmp.Game.Client;

/// <inheritdoc />
internal class ClientPlayerData : IClientPlayer {
    /// <inheritdoc />
    public ushort Id { get; }

    /// <inheritdoc />
    public string Username { get; }

    /// <inheritdoc />
    public bool IsInLocalScene { get; set; }

    internal uint RoomVisit { get; set; }
    internal uint VictoryVisit;
    internal bool IsDead { get; set; }
    internal uint LastNailActivation { get; set; }
    internal uint LastGreatSlashActivation { get; set; }
    internal GameObject GreatSlashEffect { get; set; }
    internal uint LastCycloneActivation { get; set; }
    internal uint LastTrailActivation { get; set; }

    /// <inheritdoc />
    public GameObject PlayerContainer { get; set; }

    /// <inheritdoc />
    public GameObject PlayerObject { get; set; }

    internal Collider2D LiveBody => IsInLocalScene && !IsDead && PlayerObject && PlayerObject.activeInHierarchy &&
        PlayerObject.TryGetComponent(out Collider2D body) && body.enabled ? body : null;

    /// <inheritdoc />
    public Team Team { get; set; }

    /// <inheritdoc />
    public byte SkinId { get; set; }

    public ClientPlayerData(
        ushort id,
        string username
    ) {
        Id = id;
        Username = username;
    }
}
