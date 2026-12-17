using Hkmp.Util;
using Hkmp.Networking.Packet.Data;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace Hkmp.Animation.Effects;

/// <summary>
/// Animation effect class for the Great Slash ability.
/// </summary>
internal class GreatSlash : AnimationEffect {
    /// <inheritdoc/>
    public override void Play(GameObject playerObject, bool[] effectInfo) => PlayGranted(playerObject, null);

    internal GameObject PlayGranted(GameObject playerObject, OwnedArea grant) {
        // Cancel the nail art charge animation if it exists
        AnimationManager.NailArtEnd.Play(playerObject);

        // Obtain the Nail Arts FSM from the Hero Controller
        var nailArts = HeroController.instance.gameObject.LocateMyFSM("Nail Arts");

        // Get an audio source relative to the player
        var audioObject = AudioUtil.GetAudioSourceObject(playerObject);
        var audioSource = audioObject.GetComponent<AudioSource>();

        // Get the audio clip of the Great Slash
        var greatSlashClip = (AudioClip) nailArts.GetFirstAction<AudioPlay>("G Slash").oneShotClip.Value;
        audioSource.PlayOneShot(greatSlashClip);

        Object.Destroy(audioObject, greatSlashClip.length);

        // Get the attacks gameObject from the player object
        var localPlayerAttacks = HeroController.instance.gameObject.FindGameObjectInChildren("Attacks");
        var playerAttacks = playerObject.FindGameObjectInChildren("Attacks");

        // Get the prefab for the Great Slash and instantiate it relative to the remote player object
        var greatSlashObject = localPlayerAttacks.FindGameObjectInChildren("Great Slash");
        var greatSlash = RemoteAttackProfile.Clone(greatSlashObject, playerAttacks.transform, grant);
        greatSlash.layer = 17;
        
        // Check which direction the knight is facing for the damages_enemy FSM
        var facingRight = playerObject.transform.localScale.x > 0;
        ChangeAttackDirection(greatSlash, facingRight ? 180f : 0f);

        var control = greatSlash.LocateMyFSM("Control Collider");
        greatSlash.SetActive(true);

        // Set the newly instantiate collider to state Init, to reset it
        // in case the local player was already performing it
        control.SetState("Init");
        if (grant != null) {
            // The source has just opened the native polygon. A cloned, explicitly restarted
            // FSM can finish Check Start synchronously; resume at its authored opening tick.
            var openAt = control.GetFirstAction<IntCompare>("Check Start").integer2.Value;
            control.FsmVariables.GetFsmInt("Frame Count").Value = openAt;
            control.SetState("Enable");
        }

        // Get the animator, figure out the duration of the animation and destroy the object accordingly afterwards
        var greatSlashAnimator = greatSlash.GetComponent<tk2dSpriteAnimator>();
        var greatSlashAnimationDuration = greatSlashAnimator.DefaultClip.frames.Length / greatSlashAnimator.ClipFps;
        Object.Destroy(greatSlash, greatSlashAnimationDuration);
        return greatSlash;
    }

    /// <inheritdoc/>
    public override bool[] GetEffectInfo() {
        return null;
    }
}
