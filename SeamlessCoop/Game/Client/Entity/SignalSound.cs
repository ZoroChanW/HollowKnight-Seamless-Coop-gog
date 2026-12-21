using UnityEngine;
using Object = UnityEngine.Object;

namespace Hkmp.Game.Client.Entity;

// A very short original bell, chime, struck blade and sliding chirp. The
// hero supplies only the native SFX bus. Never steal a gameplay voice.
internal sealed class SignalSound {
    private const int Rate = 24000;
    private readonly AudioClip[] _clips = new AudioClip[4];
    private readonly AudioSource[] _voices = new AudioSource[4];
    private float _next;

    internal void Play(int kind) {
        var now = Time.unscaledTime;
        if (now < _next) return;
        var hero = HeroController.instance;
        if (!hero || !hero.TryGetComponent<HeroAudioController>(out var audio) || !audio.takeHit) return;
        for (var i = 0; i < _voices.Length; ++i) {
            var voice = _voices[i];
            if (!voice) {
                voice = _voices[i] = new GameObject("Signal sound").AddComponent<AudioSource>();
                voice.transform.SetParent(Ui.UiManager.UiGameObject.transform, false);
                voice.playOnAwake = false;
                voice.outputAudioMixerGroup = audio.takeHit.outputAudioMixerGroup;
                voice.priority = 210;
                voice.spatialBlend = 0;
                voice.volume = .24f;
            }
            if (voice.isPlaying) continue;
            if (!_clips[kind]) _clips[kind] = Tone(kind);
            voice.clip = _clips[kind];
            voice.Play();
            _next = now + .065f;
            return;
        }
    }

    private static AudioClip Tone(int kind) {
        const int length = Rate / 4;
        var samples = new float[length];
        for (var i = 0; i < length; i++) {
            var t = (float) i / Rate;
            samples[i] = kind switch {
                0 => Note(t, 659, 0, 22) + .8f * Note(t - .075f, 988, 0, 20),
                1 => .7f * Note(t, 523, 20, 15) + .65f * Note(t - .055f, 784, 30, 17),
                2 => Note(t, 1318, -4200, 34) + .8f * Note(t - .038f, 988, -1800, 25),
                _ => Note(t, 710, -3500, 27) + .81f * Note(t - .073f, 570, 4300, 15)
            };
            samples[i] *= Mathf.Clamp01((length - i) / 420f);
        }
        var clip = AudioClip.Create("Signal " + kind, length, 1, Rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float Note(float t, float pitch, float glide, float decay) {
        if (t <= 0) return 0;
        var phase = 2 * Mathf.PI * t * (pitch + .5f * glide * t);
        return Mathf.Min(1, t * 320) * Mathf.Exp(-decay * t) *
               (.7f * Mathf.Sin(phase) + .16f * Mathf.Sin(phase * 2.01f));
    }

    internal void Clear() {
        foreach (var voice in _voices)
            if (voice) Object.Destroy(voice.gameObject);
        foreach (var clip in _clips)
            if (clip) Object.Destroy(clip);
        _next = 0;
    }
}
