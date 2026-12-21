using System.Collections.Generic;
using Modding;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

// Presentation only. Neither a native damage FSM nor an enemy hit responder
// can safely run on a Knight. Borrow their authored clips and renderers.
internal sealed class DuelEffects {
    private readonly List<(ushort Target, uint Pulse, Vector2 Offset)> _contacts = new();
    private GameObject _root;
    private AudioSource _strike, _hurt;
    private float _nextStrike, _nextHurt, _nextShake;

    internal void Contact(ushort target, uint pulse, Collider2D source, Collider2D body) {
        // A projectile can be far from its caster and already gone at
        // confirmation. Keep the impact relative to this avatar's hitbox.
        var center = (Vector2) body.bounds.center;
        var point = body.ClosestPoint(source.ClosestPoint(center));
        // Bound unacknowledged offers (invulnerability or an older host)
        // by the host's maximum number of outstanding checks.
        if (_contacts.Count == 160) _contacts.RemoveAt(0);
        _contacts.Add((target, pulse, point - center));
    }

    internal void ClearContacts() => _contacts.Clear();

    internal void LeaveRoom() {
        if (_root) Object.Destroy(_root);
        _root = null;
        _strike = _hurt = null;
        _nextStrike = _nextHurt = _nextShake = 0;
    }

    private Transform Root {
        get {
            if (!_root) _root = new GameObject("Duel Impacts");
            return _root.transform;
        }
    }

    internal void Landed(ClientPlayerData peer, uint pulse, byte kind, int direction) {
        for (var i = _contacts.Count - 1; i >= 0; --i) {
            var contact = _contacts[i];
            if (contact.Target != peer.Id || contact.Pulse != pulse) continue;
            _contacts.RemoveAt(i);
            var body = peer.LiveBody;
            if (!body) return;
            var point = body.bounds.center + (Vector3) contact.Offset;
            point.z -= .1f;
            if (body.TryGetComponent<SpriteFlash>(out var flash)) flash.flashFocusHeal();

            // The same stock enemy references are present even in an empty
            // room. Never create, activate or mutate a Shade to access them.
            var scene = global::GameManager.instance.sm;
            if (!scene || !scene.hollowShadeObject ||
                !scene.hollowShadeObject.TryGetComponent<HealthManager>(out var effects)) return;
            var art = kind is 2 or 3 or 4;
            var spell = kind >= 6;
            if (Time.unscaledTime >= _nextStrike) {
                var sound = ReflectionHelper.GetField<HealthManager, AudioEvent>(effects, "enemyDamageAudio");
                var source = ReflectionHelper.GetField<HealthManager, AudioSource>(effects, "audioPlayerPrefab");
                Sound(ref _strike, "Duel Strike", source, sound.Clip, point,
                    sound.Volume * (art ? 1f : .85f), art ? .84f : spell ? 1.14f : 1f);
                _nextStrike = Time.unscaledTime + .08f;
            }
            if (spell) {
                var fireball = ReflectionHelper.GetField<HealthManager, GameObject>(effects, "fireballHitPrefab");
                if (fireball) Picture(fireball.GetComponentInChildren<SpriteRenderer>(true), point, direction, .8f);
                return;
            }
            var nail = ReflectionHelper.GetField<HealthManager, GameObject>(effects, "strikeNailPrefab");
            if (!nail || !nail.TryGetComponent<tk2dSpriteAnimator>(out var original)) return;
            var angle = kind == 5 ? (contact.Offset.y > 0 ? -90f : 90f) : direction * 12f;
            Nail(original, "Sword", point, angle, art ? 1.25f : 1f, 1);
            Nail(original, art ? "Slash Impact 2" : "Slash Impact 1", point, angle, art ? 1.5f : 1f, direction);
            return;
        }
    }

    internal void Hurt(byte kind, int direction) {
        var hero = HeroController.UnsafeInstance;
        if (!hero || !hero.TryGetComponent<Collider2D>(out var body)) return;
        var point = body.bounds.center;
        point.z -= .1f;
        var now = Time.unscaledTime;
        if (now >= _nextHurt && hero.TryGetComponent<HeroAudioController>(out var audio) && audio.takeHit) {
            Sound(ref _hurt, "Duel Hurt", audio.takeHit, audio.takeHit.clip, point, audio.takeHit.volume * .8f, 1f);
            _nextHurt = now + .12f;
        }
        if (now >= _nextShake && GameCameras.instance && GameCameras.instance.cameraShakeFSM) {
            GameCameras.instance.cameraShakeFSM.SendEvent("EnemyKillShake");
            _nextShake = now + .32f;
        }
        if (body.TryGetComponent<SpriteFlash>(out var flash)) flash.flashFocusHeal();
        var damage = hero.transform.Find("Effects/Damage Effect");
        if (!damage) return;
        var crack = damage.Find("Hit Crack");
        if (crack) Picture(crack.GetComponent<SpriteRenderer>(), point, direction, kind is 2 or 3 ? .9f : .72f);
        var particles = damage.Find(direction > 0 ? "Hit Pt 1" : "Hit Pt 2");
        if (!particles || !particles.TryGetComponent<ParticleSystem>(out var source)) return;
        var burst = Object.Instantiate(source, point, particles.localRotation, Root);
        burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = burst.main;
        main.startLifetime = .18f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 16f);
        burst.Emit(9);
        Object.Destroy(burst.gameObject, .25f);
    }

    // One voice per role. Coalesce simultaneous sounds but always render
    // each recipient's hit. Never stop or retune a real PvE audio source.
    private void Sound(ref AudioSource voice, string name, AudioSource source, AudioClip clip,
        Vector3 point, float volume, float pitch) {
        if (!source || !clip) return;
        if (!voice) {
            voice = new GameObject(name).AddComponent<AudioSource>();
            voice.transform.SetParent(Root, false);
            voice.outputAudioMixerGroup = source.outputAudioMixerGroup;
        }
        voice.transform.position = point;
        voice.volume = volume;
        voice.pitch = pitch;
        voice.clip = clip;
        voice.Play();
    }

    private GameObject Visual(string name, Vector3 point, float angle, int direction, float scale) {
        var effect = new GameObject(name);
        effect.transform.SetParent(Root, false);
        effect.transform.position = point;
        effect.transform.rotation = Quaternion.Euler(0, 0, angle);
        effect.transform.localScale = new Vector3(direction * scale, scale, 1f);
        Object.Destroy(effect, .25f);
        return effect;
    }

    // Don't clone the Strike FSM, recycler, vibration or animation events.
    private void Nail(tk2dSpriteAnimator original, string name, Vector3 point, float angle, float scale, int direction) {
        var clip = original.GetClipByName(name);
        if (clip?.frames is not { Length: > 0 }) return;
        var effect = Visual(name, point, angle, direction, scale);
        var frame = clip.frames[0];
        tk2dSprite.AddComponent(effect, frame.spriteCollection, frame.spriteId);
        var animator = effect.AddComponent<tk2dSpriteAnimator>();
        animator.Library = original.Library;
        animator.Play(clip);
    }

    private void Picture(SpriteRenderer source, Vector3 point, int direction, float scale) {
        if (!source || !source.TryGetComponent<Animator>(out var animation)) return;
        var effect = Visual(source.name, point, direction * 12f, direction, scale * source.transform.localScale.y);
        var sprite = effect.AddComponent<SpriteRenderer>();
        sprite.sprite = source.sprite;
        sprite.sharedMaterial = source.sharedMaterial;
        sprite.sortingLayerID = source.sortingLayerID;
        sprite.sortingOrder = source.sortingOrder;
        effect.AddComponent<Animator>().runtimeAnimatorController = animation.runtimeAnimatorController;
    }
}
