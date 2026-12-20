using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Animation.Effects;

/// <summary>
/// Animation effect class when the trail from the Defenders Crest charm ends.
/// </summary>
internal class DungTrailEnd : AnimationEffect {
    /// <inheritdoc/>
    public override void Play(GameObject playerObject, bool[] effectInfo) => HideParticle(playerObject);

    internal static void HideParticle(GameObject playerObject) {
        var playerEffects = playerObject.FindGameObjectInChildren("Effects");

        // Try to find and destroy the dung particle if it exists 
        var particle = playerEffects.FindGameObjectInChildren("Dung Particle");
        if (particle) {
            particle.transform.SetParent(null, true);
            Object.Destroy(particle);
        }
    }

    /// <inheritdoc/>
    public override bool[] GetEffectInfo() {
        return null;
    }
}
