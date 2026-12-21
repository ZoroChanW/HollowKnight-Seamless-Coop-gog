// Adapted from HKMultiplayerMOD f982e76b Game/Players/PlayerEffects.cs and RemoteEffects.cs.
// Copyright (c) 2026 Yesid Robayo. MIT, see docs/licenses/HKMultiplayerMOD.txt.
using GlobalEnums;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Animation;

internal partial class AnimationManager {
    // HKMP has dedicated wall-slide and hard-landing effects already. Keep
    // the remaining sounds on the same room path as the movement itself.
    private const byte SoundStop = 0x80;
    private int _loopsSent;

    private static AudioSource SourceOf(HeroAudioController audio, HeroSounds sound) {
        if (!audio) return null;
        return sound switch {
            HeroSounds.FOOTSTEPS_RUN => audio.footStepsRun,
            HeroSounds.FOOTSTEPS_WALK => audio.footStepsWalk,
            HeroSounds.JUMP => audio.jump,
            HeroSounds.BACKDASH => audio.backDash,
            HeroSounds.FALLING => audio.falling,
            _ => null
        };
    }

    private void OnHeroSound(On.HeroAudioController.orig_PlaySound orig, HeroAudioController audio,
        HeroSounds sound, bool vibration) {
        var source = _netClient.IsConnected && HeroController.instance &&
                     audio.gameObject == HeroController.instance.gameObject ? SourceOf(audio, sound) : null;
        var wasPlaying = source && source.isPlaying;
        orig(audio, sound, vibration);
        if (!source || !source.isPlaying || _stopSendingAnimationUntilSceneChange) return;

        // The game requests steps every frame but starts each finite clip
        // only once. Leave remote loop off even for a long fall, so an
        // unreliable stop cannot strand a playing source in the room.
        if (sound is HeroSounds.FOOTSTEPS_WALK or HeroSounds.FOOTSTEPS_RUN or HeroSounds.FALLING) {
            if (wasPlaying) return;
            _loopsSent |= 1 << (int) sound;
        }
        _netClient.UpdateManager.UpdatePlayerAnimation(AnimationClip.HeroSound, (byte) sound);
    }

    private void OnHeroSoundStop(On.HeroAudioController.orig_StopSound orig, HeroAudioController audio, HeroSounds sound) {
        orig(audio, sound);
        StopHeroSound(audio, sound);
    }

    private void OnHeroSoundsStop(On.HeroAudioController.orig_StopAllSounds orig, HeroAudioController audio) {
        orig(audio);
        StopHeroSound(audio, null);
    }

    private void StopHeroSound(HeroAudioController audio, HeroSounds? sound) {
        if (_loopsSent == 0 || !_netClient.IsConnected || !HeroController.instance ||
            audio.gameObject != HeroController.instance.gameObject) return;
        for (var i = 0; i <= (int) HeroSounds.FALLING; i++) {
            var bit = 1 << i;
            if ((_loopsSent & bit) == 0 || sound != null && (int) sound != i) continue;
            _loopsSent &= ~bit;
            _netClient.UpdateManager.UpdatePlayerAnimation(AnimationClip.HeroSound, i | SoundStop);
        }
    }

    // Each source lives under the avatar's Effects. PlayerManager recycles
    // the whole branch on exit and before assigning a new player to the slot.
    private static void PlayHeroSound(GameObject player, byte value) {
        var hero = HeroController.instance;
        if (!hero) return;
        var sound = (HeroSounds) (value & ~SoundStop);
        var native = SourceOf(hero.GetComponent<HeroAudioController>(), sound);
        if (!native || !native.clip) return;

        var effects = player.FindGameObjectInChildren("Effects");
        var name = "Partner " + native.name;
        var existing = effects.transform.Find(name);
        if ((value & SoundStop) != 0) {
            if (existing) existing.GetComponent<AudioSource>().Stop();
            return;
        }
        if ((hero.transform.position - player.transform.position).sqrMagnitude >
            EffectDistanceThreshold * EffectDistanceThreshold) return;
        AudioSource source;
        if (existing) {
            source = existing.GetComponent<AudioSource>();
        } else {
            var child = new GameObject(name);
            child.transform.SetParent(effects.transform, false);
            source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = native.outputAudioMixerGroup;
            source.spatialBlend = native.spatialBlend;
        }
        source.clip = native.clip;
        source.volume = native.volume;
        source.pitch = sound == HeroSounds.JUMP ? Random.Range(0.9f, 1.1f) : native.pitch;
        source.Play();
    }
}
