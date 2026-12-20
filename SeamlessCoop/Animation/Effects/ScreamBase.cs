using System.Collections;
using Hkmp.Util;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace Hkmp.Animation.Effects;

/// <summary>
/// Abstract base class for the animation effect of screams (Howling Wraiths and Abyss Shriek).
/// </summary>
internal abstract class ScreamBase : AnimationEffect {
    /// <inheritdoc/>
    public abstract override void Play(GameObject playerObject, bool[] effectInfo);

    /// <summary>
    /// Plays the animation for the given player object.
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player.</param>
    /// <param name="screamClipName">The name of the scream audio clip.</param>
    /// <param name="screamObjectName">The name of the scream object.</param>
    /// <returns>An enumerator for the coroutine.</returns>
    protected IEnumerator Play(GameObject playerObject, string screamClipName, string screamObjectName) {
        var spellControl = HeroController.instance.spellControl;

        var audioObject = AudioUtil.GetAudioSourceObject(playerObject);
        var audioSource = audioObject.GetComponent<AudioSource>();

        // Get the correct scream audio clip based on the given parameter
        var screamClip = (AudioClip) spellControl.GetFirstAction<AudioPlay>(screamClipName).oneShotClip.Value;
        // And play it
        audioSource.PlayOneShot(screamClip);

        // Destroy the audio object after the clip is done
        Object.Destroy(audioObject, screamClip.length);

        var localPlayerSpells = spellControl.gameObject;
        var playerSpells = playerObject.FindGameObjectInChildren("Spells");

        // Get the correct scream heads object and spawn it relative to the remote player
        var scrHeadsObject = localPlayerSpells.FindGameObjectInChildren(screamObjectName);
        var screamHeads = RemoteAttackProfile.Clone(
            scrHeadsObject,
            playerSpells.transform, RemoteAttackProfile.Playing
        );
        // A stationary remote avatar does not wake the spell through Knight physics.
        // Keep native trigger-stay callbacks running until the prefab ends the cast.
        screamHeads.GetComponent<Rigidbody2D>().sleepMode = RigidbodySleepMode2D.NeverSleep;
        screamHeads.SetActive(true);
        screamHeads.layer = 9;

        // We don't want to deactivate this when the local player is being hit 
        Object.Destroy(screamHeads.LocateMyFSM("Deactivate on Hit"));

        // Wait for the duration of the scream animation
        var duration = playerObject.GetComponent<tk2dSpriteAnimator>().GetClipByName("Scream 2 Get").Duration;
        yield return new WaitForSeconds(duration);

        // Then destroy the leftover objects
        Object.Destroy(screamHeads);
    }

    /// <inheritdoc/>
    public override bool[] GetEffectInfo() {
        return null;
    }
}
