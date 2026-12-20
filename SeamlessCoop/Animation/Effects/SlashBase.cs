using System.Collections.Generic;
using Hkmp.Util;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hkmp.Animation.Effects;

/// <summary>
/// Abstract base class for the animation effect of nail slashes.
/// </summary>
internal abstract class SlashBase : AnimationEffect {
    /// <summary>
    /// Base X and Y scales for the various slash types.
    /// </summary>
    private static readonly Dictionary<SlashType, Vector2> _baseScales = new() {
        { SlashType.Normal, new Vector2(1.6011f, 1.6452f) },
        { SlashType.Alt, new Vector2(1.257f, 1.4224f) },
        { SlashType.Down, new Vector2(1.125f, 1.28f) },
        { SlashType.Up, new Vector2(1.15f, 1.4f) },
        { SlashType.Wall, new Vector2(1.62f, 1.6452f) }
    };
    
    // PlayerUpdate packs effect flags into bits. Legacy readers use the original six charm flags.
    private const int CharmFlags = 6;
    internal static bool[] WithSwing(bool[] charms, uint visit, uint activation) {
        var profile = new bool[CharmFlags + 64];
        charms.CopyTo(profile, 0);
        var stamp = ((ulong)visit << 32) | activation;
        for (var bit = 0; bit < 64; bit++) profile[CharmFlags + bit] = (stamp & (1UL << bit)) != 0;
        return profile;
    }

    internal static bool AcceptSwing(bool[] profile, Game.Client.ClientPlayerData player) {
        if (profile?.Length == CharmFlags) return !Game.Client.Entity.OwnedContacts.SharedCharmEffects;
        if (profile?.Length != CharmFlags + 64 || player == null || !player.IsInLocalScene) return false;
        ulong stamp = 0;
        for (var bit = 0; bit < 64; bit++) {
            if (profile[CharmFlags + bit]) stamp |= 1UL << bit;
        }
        var activation = (uint)stamp;
        if ((uint)(stamp >> 32) != player.RoomVisit || activation == 0 || activation <= player.LastNailActivation)
            return false;
        player.LastNailActivation = activation;
        return true;
    }

    /// <inheritdoc/>
    public abstract override void Play(GameObject playerObject, bool[] effectInfo);

    /// <inheritdoc/>
    public override bool[] GetEffectInfo() {
        var playerData = PlayerData.instance;

        // Mirror HeroController.Attack. Joni's unbroken beam is a native latch,
        // not a comparison against the Knight's hidden white mask.
        var hp = playerData.GetInt(nameof(PlayerData.health));
        var full = this is WallSlash ? hp == playerData.CurrentMaxHealth : hp >= playerData.CurrentMaxHealth;
        var elegy = playerData.GetBool(nameof(PlayerData.equippedCharm_35));
        var regular = playerData.GetBool(nameof(PlayerData.equippedCharm_27))
            ? elegy && Modding.ReflectionHelper.GetField<HeroController, bool>(HeroController.instance, "joniBeam")
            : full;
        var fury = NativeNailArtLifetime.InFury;
        return new[] {
            hp == 1,
            regular,
            fury,
            playerData.GetBool(nameof(PlayerData.equippedCharm_13)), // Mark of pride
            playerData.GetBool(nameof(PlayerData.equippedCharm_18)), // Long nail
            elegy && (regular || fury && playerData.GetInt(nameof(PlayerData.healthBlue)) < 1)
        };
    }

    /// <summary>
    /// Plays the slash animation for the given player.
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player.</param>
    /// <param name="effectInfo">A boolean array containing effect info.</param>
    /// <param name="prefab">The nail slash prefab object.</param>
    /// <param name="type">The type of nail slash.</param>
    protected void Play(GameObject playerObject, bool[] effectInfo, GameObject prefab, SlashType type) {
        // Read all needed information to do this effect from the packet
        var isOnOneHealth = effectInfo[0];
        var regularBeam = effectInfo[1];
        var hasFuryCharm = effectInfo[2];
        var hasMarkOfPrideCharm = effectInfo[3];
        var hasLongNailCharm = effectInfo[4];
        var hasGrubberflyElegyCharm = effectInfo[5];

        // Get the attacks gameObject from the player object
        var playerAttacks = playerObject.FindGameObjectInChildren("Attacks");

        // Instantiate the slash gameObject from the given prefab
        // and use the attack gameObject as transform reference
        var slash = Object.Instantiate(prefab, playerAttacks.transform);
        slash.layer = 17;
        
        float direction;
        if (type is SlashType.Wall or SlashType.Normal or SlashType.Alt) {
            // For wall, normal and alt slash, we need to check the direction the knight is facing
            var facingRight = playerObject.transform.localScale.x > 0;
            direction = facingRight ? 180f : 0f;
        } else if (type is SlashType.Up) {
            direction = 90f;
        } else {
            direction = 270f;
        }

        ChangeAttackDirection(slash, direction);

        // Set the base scale of the slash based on the slash type, this prevents remote nail slashes to occur
        // larger than they should be if they are based on the prefab from Long Nail/Mark of Pride/both slash
        var baseScale = _baseScales[type];
        slash.transform.localScale = new Vector3(
            baseScale.x,
            baseScale.y,
            0f
        );
        
        // Get the NailSlash component and destroy it, since we don't want to interfere with the local player
        var originalNailSlash = slash.GetComponent<NailSlash>();
        Object.Destroy(originalNailSlash);

        slash.SetActive(true);

        // Get the slash audio source and its clip
        var slashAudioSource = slash.GetComponent<AudioSource>();
        // Remove original audio source to prevent double audio
        Object.Destroy(slashAudioSource);
        var slashClip = slashAudioSource.clip;

        // Obtain the Nail Arts FSM from the Hero Controller
        var nailArts = HeroController.instance.gameObject.LocateMyFSM("Nail Arts");

        // Obtain the AudioSource from the AudioPlayerOneShotSingle action in the nail arts FSM
        var audioAction = nailArts.GetFirstAction<AudioPlayerOneShotSingle>("Play Audio");
        var audioPlayerObj = audioAction.audioPlayer.Value;
        var audioPlayer = audioPlayerObj.Spawn(playerObject.transform);
        var audioSource = audioPlayer.GetComponent<AudioSource>();

        // Play the slash clip with this newly spawned AudioSource
        audioSource.PlayOneShot(slashClip);

        // Store a boolean indicating whether the Fury of the fallen effect is active
        var fury = hasFuryCharm && isOnOneHealth;

        // NailSlash.StartSlash uses the same two charms on wall attacks.
        var factor = hasLongNailCharm ? (hasMarkOfPrideCharm ? 1.4f : 1.15f) : hasMarkOfPrideCharm ? 1.25f : 1f;
        var scale = slash.transform.localScale;
        slash.transform.localScale = new Vector3(scale.x * factor, scale.y * factor, scale.z);

        var slashAnimator = slash.GetComponent<tk2dSpriteAnimator>();
        // Figure out the name of the animation clip based on the slash type
        var clipName = "";
        // Down and Up prefixes
        if (type.Equals(SlashType.Down)) {
            clipName += "Down";
        }

        if (type.Equals(SlashType.Up)) {
            clipName += "Up";
        }

        // The body of the animation clip name
        clipName += "SlashEffect";

        // Alt suffix
        if (type.Equals(SlashType.Alt)) {
            clipName += "Alt";
        }

        // Prioritise fury and only play the Mark Of Pride animation clip if fury isn't active
        if (fury) {
            clipName += " F";
        } else if (hasMarkOfPrideCharm) {
            clipName += " M";
        }

        // Finally play the animation clip with the constructed name
        slashAnimator.PlayFromFrame(clipName, 0);

        slash.GetComponent<MeshRenderer>().enabled = true;

        // Enable both the polygon collider of the slash and of its child object
        var polygonCollider = slash.GetComponent<PolygonCollider2D>();
        polygonCollider.enabled = true;
        
        var clashTink = slash.transform.Find("Clash Tink").GetComponent<PolygonCollider2D>();
        clashTink.enabled = true;

        // After the animation is finished, we can destroy the slash object
        var animationDuration = slashAnimator.CurrentClip.Duration;
        Object.Destroy(slash, animationDuration);

        if (!hasGrubberflyElegyCharm || !regularBeam && !fury) return;

        GameObject elegyBeamPrefab;
        var furyVariant = !regularBeam && fury;
        if (type.Equals(SlashType.Down)) {
            elegyBeamPrefab = furyVariant
                ? HeroController.instance.grubberFlyBeamPrefabD_fury
                : HeroController.instance.grubberFlyBeamPrefabD;
        } else if (type.Equals(SlashType.Up)) {
            elegyBeamPrefab = furyVariant
                ? HeroController.instance.grubberFlyBeamPrefabU_fury
                : HeroController.instance.grubberFlyBeamPrefabU;
        } else {
            var facingLeft = playerObject.transform.localScale.x > 0;

            if (facingLeft != (type == SlashType.Wall)) {
                elegyBeamPrefab = furyVariant
                    ? HeroController.instance.grubberFlyBeamPrefabL_fury
                    : HeroController.instance.grubberFlyBeamPrefabL;
            } else {
                elegyBeamPrefab = furyVariant
                    ? HeroController.instance.grubberFlyBeamPrefabR_fury
                    : HeroController.instance.grubberFlyBeamPrefabR;
            }
        }

        // Instantiate the beam from the prefab with the playerObject position
        var elegyBeam = Object.Instantiate(
            elegyBeamPrefab,
            playerObject.transform.position,
            Quaternion.identity
        );

        elegyBeam.SetActive(true);
        elegyBeam.layer = 22;

        // Rotate the beam if it is an up or down slash
        var localScale = elegyBeam.transform.localScale;
        if (hasMarkOfPrideCharm) {
            localScale.y = Modding.ReflectionHelper.GetField<HeroController, float>(HeroController.instance, "MANTIS_CHARM_SCALE");
            elegyBeam.transform.localScale = localScale;
        }
        if (type.Equals(SlashType.Up) || type.Equals(SlashType.Down)) {
            elegyBeam.transform.localScale = new Vector3(
                playerObject.transform.localScale.x,
                localScale.y,
                localScale.z
            );
            var z = 90;
            if (type.Equals(SlashType.Down) && playerObject.transform.localScale.x < 0) {
                z = -90;
            }

            if (type.Equals(SlashType.Up) && playerObject.transform.localScale.x > 0) {
                z = -90;
            }

            elegyBeam.transform.rotation = Quaternion.Euler(
                0,
                0,
                z
            );
        }

        Object.Destroy(elegyBeam.LocateMyFSM("damages_enemy"));

        // We can destroy the elegy beam object after some time
        Object.Destroy(elegyBeam, 2.0f);
    }

    /// <summary>
    /// Enumeration of nail slash types.
    /// </summary>
    protected enum SlashType {
        Normal,
        Alt,
        Down,
        Up,
        Wall
    }
}
