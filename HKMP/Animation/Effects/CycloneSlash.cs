using Hkmp.Util;
using Hkmp.Game.Client.Entity;
using Hkmp.Networking.Packet.Data;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace Hkmp.Animation.Effects;

/// <summary>
/// Animation effect class for the Cyclone Slash ability.
/// </summary>
internal class CycloneSlash : AnimationEffect {
    /// <inheritdoc/>
    public override void Play(GameObject playerObject, bool[] effectInfo) => PlayGranted(playerObject, null);

    internal void PlayGranted(GameObject playerObject, OwnedArea grant) {
        // Cancel the nail art charge animation if it exists
        AnimationManager.NailArtEnd.Play(playerObject);

        // Obtain the Nail Arts FSM from the Hero Controller
        var nailArts = HeroController.instance.gameObject.LocateMyFSM("Nail Arts");

        // Obtain the AudioSource from the AudioPlayerOneShotSingle action in the nail arts FSM
        var audioAction = nailArts.GetFirstAction<AudioPlayerOneShotSingle>("Play Audio");
        var audioPlayerObj = audioAction.audioPlayer.Value;
        var audioPlayer = audioPlayerObj.Spawn(playerObject.transform);
        var audioSource = audioPlayer.GetComponent<AudioSource>();

        // Get the audio clip of the Cyclone Slash
        var cycloneClip = (AudioClip) audioAction.audioClip.Value;
        audioSource.PlayOneShot(cycloneClip);

        // Get the attacks gameObject from the player object
        var localPlayerAttacks = HeroController.instance.gameObject.FindGameObjectInChildren("Attacks");
        var playerAttacks = playerObject.FindGameObjectInChildren("Attacks");

        // Get the prefab for the Cyclone Slash and instantiate it relative to the remote player object
        var cycloneObj = localPlayerAttacks.FindGameObjectInChildren("Cyclone Slash");
        var cycloneSlash = RemoteAttackProfile.Clone(cycloneObj, playerAttacks.transform, grant);
        cycloneSlash.layer = 17;

        var hitLComponent = cycloneSlash.FindGameObjectInChildren("Hit L");
        ChangeAttackDirection(hitLComponent, 0f);

        var hitRComponent = cycloneSlash.FindGameObjectInChildren("Hit R");
        ChangeAttackDirection(hitRComponent, 180f);

        cycloneSlash.SetActive(true);

        // Set a name, so we can reference it later when we need to destroy it
        cycloneSlash.name = "Cyclone Slash";

        // Set the state of the Cyclone Slash Control Collider to init, to reset it
        // in case the local player was already performing it
        cycloneSlash.LocateMyFSM("Control Collider").SetState("Init");

        // As a failsafe, destroy the cyclone slash after 4 seconds
        Object.Destroy(cycloneSlash, 4.0f);
    }

    /// <inheritdoc/>
    public override bool[] GetEffectInfo() {
        return null;
    }
}

// Observe the native damage window, including cancellation before the end animation.
internal sealed class NativeNailArtLifetime : MonoBehaviour {
    private static PlayMakerFSM _control;
    private static Transform _great;
    private bool _open;

    internal static void Observe(HeroController hero) {
        // Control Collider enables both sides together. The parent stays active for the end animation.
        var slash = hero.transform.Find("Attacks/Cyclone Slash");
        _control = slash.gameObject.LocateMyFSM("Control Collider");
        var side = slash.Find("Hits/Hit R").gameObject;
        if (!side.GetComponent<NativeNailArtLifetime>()) side.AddComponent<NativeNailArtLifetime>();
        _great = hero.transform.Find("Attacks/Great Slash");
        if (!_great.GetComponent<NativeNailArtLifetime>()) _great.gameObject.AddComponent<NativeNailArtLifetime>();
    }

    private void OnEnable() {
        // Init briefly enables both sides before Activate, without a physics hit window.
        if (_control && transform.IsChildOf(_control.transform) && _control.ActiveStateName == "Activate") Begin();
    }

    internal static void SetPolygon(On.HutongGames.PlayMaker.Actions.SetPolygonCollider.orig_OnEnter orig, SetPolygonCollider action) {
        orig(action);
        if (!_great || action.Owner.transform != _great || action.Fsm.Name != "Control Collider") return;
        var window = _great.GetComponent<NativeNailArtLifetime>();
        if (action.active.Value) window.Begin();
        else window.OnDisable();
    }

    internal static bool InFury {
        get {
            var data = PlayerData.instance;
            // Fury / Check HP excludes Joni while there are blue masks.
            return data.GetInt(nameof(PlayerData.health)) == 1 && data.GetBool(nameof(PlayerData.equippedCharm_6)) &&
                   !(data.GetBool(nameof(PlayerData.equippedCharm_27)) && data.GetInt(nameof(PlayerData.healthBlue)) > 0);
        }
    }

    private void Begin() {
        if (!_open) {
            _open = true;
            var fury = InFury;
            OwnedContacts.EmitCharm(transform == _great ? AreaKind.GreatStart : AreaKind.CycloneStart, transform.position, fury);
        }
    }

    private void OnDisable() {
        if (!_open) return;
        _open = false;
        OwnedContacts.EmitCharm(transform == _great ? AreaKind.GreatEnd : AreaKind.CycloneEnd, transform.position);
    }
}
