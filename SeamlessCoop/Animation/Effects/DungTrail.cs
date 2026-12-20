using Hkmp.Util;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace Hkmp.Animation.Effects;

/// <summary>
/// Animation effect class for the trail of the Defenders Crest charm.
/// </summary>
internal class DungTrail : AnimationEffect {
    /// <inheritdoc/>
    public override void Play(GameObject playerObject, bool[] effectInfo) {
        var charmEffects = HeroController.instance.gameObject.FindGameObjectInChildren("Charm Effects");
        if (charmEffects == null) {
            return;
        }

        var dungObject = charmEffects.FindGameObjectInChildren("Dung");
        if (dungObject == null) {
            return;
        }

        var dungControlFsm = dungObject.LocateMyFSM("Control");

        var trail = SpawnCloud(dungControlFsm, playerObject.transform.position);
        Game.Client.Entity.OwnedDamageSource.Inherit(trail, playerObject);
        ShowParticle(dungControlFsm, playerObject);
    }

    private static void ShowParticle(PlayMakerFSM dungControlFsm, GameObject playerObject) {
        // Check whether we have already created a dung particle, and if so, we don't need to create another
        var playerEffects = playerObject.FindGameObjectInChildren("Effects");
        if (playerEffects.FindGameObjectInChildren("Dung Particle") != null) {
            return;
        }

        var setParticleEmissionAction = dungControlFsm.GetFirstAction<SetParticleEmission>("Emit Pause");
        var dungParticleEffect = Object.Instantiate(
            setParticleEmissionAction.gameObject.GameObject.Value,
            playerEffects.transform
        );
        dungParticleEffect.name = "Dung Particle";

#pragma warning disable 0618
        dungParticleEffect.GetComponent<ParticleSystem>().enableEmission = true;
#pragma warning restore 0618
    }

    internal static void Apply(Networking.Packet.Data.OwnedArea area, Game.Client.ClientPlayerData player) {
        var dung = HeroController.instance.transform.Find("Charm Effects/Dung").gameObject;
        var fsm = dung.LocateMyFSM("Control");
        var emitting = area.Kind == Networking.Packet.Data.AreaKind.DungTrail;
        if (emitting) {
            var cloud = SpawnCloud(fsm, new Vector3(area.X, area.Y));
            Game.Client.Entity.OwnedDamageSource.Bind(cloud, area.Owner);
        }
        // Each native cloud finishes independently. Only the newest equip state controls the aura.
        if (player == null || area.Activation <= player.LastTrailActivation) return;
        player.LastTrailActivation = area.Activation;
        if (!player.IsInLocalScene || !player.PlayerObject) return;
        if (emitting) ShowParticle(fsm, player.PlayerObject);
        else DungTrailEnd.HideParticle(player.PlayerObject);
    }

    private static GameObject SpawnCloud(PlayMakerFSM fsm, Vector3 position) =>
        fsm.GetFirstAction<SpawnObjectFromGlobalPoolOverTime>("Equipped").gameObject.Value.Spawn(position, Quaternion.identity);

    /// <inheritdoc/>
    public override bool[] GetEffectInfo() {
        return null;
    }
}
