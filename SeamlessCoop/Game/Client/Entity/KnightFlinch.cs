using UnityEngine;

namespace Hkmp.Game.Client.Entity;

// FriendlyDuel.OnHit uses real TakeDamage. For a confirmed, nonlethal push
// borrow just the Knight's Recoil art. Never play Stun, cancel an attack,
// start invulnerability or change the animator's timeline and callbacks.
[DefaultExecutionOrder(1100)]
internal sealed class KnightFlinch : MonoBehaviour {
    private tk2dSpriteAnimator _animator;
    private tk2dSprite _sprite;
    private int _frame, _previous;
    private float _until;

    internal static bool SameVisit(bool[] bits, uint visit) {
        uint stamp = 0;
        for (var i = 0; i < 32; i++) if (bits[i]) stamp |= 1u << i;
        return stamp != 0 && stamp == visit;
    }

    private static bool Locomotion(tk2dSpriteAnimator animator) =>
        animator && animator.CurrentClip?.name is "Idle" or "Idle Wind" or "Idle Hurt" or
            "Run" or "Run To Idle" or "Walk" or "Turn" or "Land";

    internal static bool Show(GameObject body) {
        if (!body.TryGetComponent<tk2dSpriteAnimator>(out var animator) || !Locomotion(animator) ||
            !body.TryGetComponent<tk2dSprite>(out var sprite)) return false;
        var clip = animator.GetClipByName("Recoil");
        if (clip?.frames is not { Length: > 0 }) return false;
        var frame = clip.frames[0];
        // Use this avatar's collection (including CustomKnight). TK2D can
        // update colliders on sprite changes, so allow visual frames only.
        if (frame.spriteCollection != sprite.Collection || sprite.spriteId == frame.spriteId ||
            sprite.Collection.spriteDefinitions[frame.spriteId].colliderType >= tk2dSpriteDefinition.ColliderType.Box ||
            sprite.GetCurrentSpriteDef().colliderType >= tk2dSpriteDefinition.ColliderType.Box) return false;
        if (!body.TryGetComponent<KnightFlinch>(out var pose)) pose = body.AddComponent<KnightFlinch>();
        pose._animator = animator;
        pose._sprite = sprite;
        pose._frame = frame.spriteId;
        pose._previous = sprite.spriteId;
        pose._until = Time.time + .10f;
        pose.enabled = true;
        return true;
    }

    private void LateUpdate() {
        if (!_sprite || Time.time >= _until || !Locomotion(_animator)) {
            enabled = false;
            return;
        }
        // The real animation keeps advancing. Restore only the frame we
        // actually replaced and yield immediately to any new action.
        if (_sprite.spriteId == _frame) return;
        _previous = _sprite.spriteId;
        _sprite.SetSprite(_frame);
    }

    private void OnDisable() {
        // A real hit can take over with exactly the same sprite.
        if (_sprite && _sprite.spriteId == _frame && _animator && _animator.CurrentClip?.name != "Recoil")
            _sprite.SetSprite(_previous);
    }
}
