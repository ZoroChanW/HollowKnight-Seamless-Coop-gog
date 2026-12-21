using System;
using Hkmp.Game.Client.Entity.Action;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using Modding;
using MonoMod.Cil;
using MonoMod.RuntimeDetour.HookGen;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the SpawnJarControl behaviour of the entity.
internal class SpawnJarComponent : EntityComponent {
    /// <summary>
    /// The <see cref="SpawnJarControl"/> unity component of the entity.
    /// </summary>
    private readonly HostClientPair<SpawnJarControl> _spawnJar;

    /// <summary>
    /// Whether this is the first spawn for the jar.
    /// </summary>
    private bool _firstSpawn;

#if HK_UNITY6
    // RuntimeDetour 25 makes direct HookEndpointManager.Modify calls an error.
    // Retain the owned hook until this component is destroyed.
    private readonly MonoMod.RuntimeDetour.ILHook _behaviourHook;
#endif

    public SpawnJarComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        HostClientPair<SpawnJarControl> spawnJar
    ) : base(netClient, entityId, gameObject) {
        _spawnJar = spawnJar;
        spawnJar.Client.enabled = false;
        
        On.SpawnJarControl.OnEnable += SpawnJarControlOnEnable;

        // We can't simply hook the Behaviour method itself because it returns a state machine for the IEnumerator
        // Instead we get the state machine target with MonoMod and get the hook that way
#if HK_UNITY6
        _behaviourHook = new MonoMod.RuntimeDetour.ILHook(
#else
        HookEndpointManager.Modify(
#endif
            MonoMod.Utils.Extensions.GetStateMachineTarget(
                ReflectionHelper.GetMethodInfo(
                    typeof(SpawnJarControl),
                    "Behaviour"
                )
            ),
            SpawnJarControlOnBehaviour
        );

        _firstSpawn = true;
    }
    
    /// <summary>
    /// Hook on the OnEnable method of the SpawnJarControl to network that it should start on the client-side.
    /// </summary>
    private void SpawnJarControlOnEnable(On.SpawnJarControl.orig_OnEnable orig, SpawnJarControl self) {
        orig(self);
        
        if (self != _spawnJar.Host) {
            return;
        }
        
        if (_firstSpawn) {
            return;
        }
        
        var data = new EntityNetworkData {
            Type = EntityComponentType.SpawnJar
        };
        SendData(data);
        
        Logger.Debug("Sending SpawnJarComponent data OnEnable");
    }

    /// <summary>
    /// IL hook for modifying the Behaviour method to grab the game object that is spawned from the jar.
    /// </summary>
    /// <param name="il">The IL context for the method.</param>
    private void SpawnJarControlOnBehaviour(ILContext il) {
        try {
            // Create a cursor for this context
            var c = new ILCursor(il);

            // Goto the next call instruction Spawn twice, the first one is a the spawning of a nail strike
            c.GotoNext(i => i.MatchCall(typeof(ObjectPoolExtensions), "Spawn"));
            c.GotoNext(i => i.MatchCall(typeof(ObjectPoolExtensions), "Spawn"));

            // Move the cursor after the call instruction
            c.Index++;

            // Emit a delegate that pops the current game object off the stack (our spawned object) and uses it
            // before putting it back on the stack again
            c.EmitDelegate<Func<GameObject, GameObject>>(gameObject => {
                Logger.Debug($"SpawnJarControl spawned entity: {gameObject.name}");
                EntityFsmActions.CallEntitySpawnEvent(new EntitySpawnDetails {
                    Type = EntitySpawnType.SpawnJarComponent,
                    GameObject = gameObject
                });
                
                return gameObject;
            });
        } catch (Exception e) {
            Logger.Error($"Could not change SpawnJarControl#Behaviour IL:\n{e}");
        }
    }
    
    /// <inheritdoc />
    public override void InitializeHost() {
        var data = new EntityNetworkData {
            Type = EntityComponentType.SpawnJar
        };
        SendData(data);
        
        Logger.Debug("Sending SpawnJarComponent data InitializeHost");

        _firstSpawn = false;
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (IsControlled && !alreadyInSceneUpdate) _spawnJar.Client.readyDust.Play();
    }

    // The remote jar is already positioned by HKMP. Its replica has no
    // Rigidbody2D. The native fall switches collision and visibility together.
    // Follow that switch rather than simulating a second throw with a timer.
    internal void PresentFall(bool falling, bool bootstrap) {
        var jar = _spawnJar.Client;
        var sprite = jar.GetComponent<SpriteRenderer>();
        var breaking = sprite.enabled && !falling && !bootstrap;
        sprite.enabled = falling;
        if (falling) {
            jar.readyDust.Stop();
            jar.dustTrail.Play();
        } else {
            jar.dustTrail.Stop();
            if (!breaking) return;
            var position = jar.transform.position;
            position.y = jar.breakY;
            GameCameras.instance.cameraShakeFSM.SendEvent("EnemyKillShake");
            jar.ptBreakS.Play();
            jar.ptBreakL.Play();
            jar.strikeNailR.Spawn(position);
            jar.breakSound.SpawnAndPlayOneShot(jar.audioSourcePrefab, position);
        }
    }

    /// <inheritdoc />
    public override void Destroy() {
        On.SpawnJarControl.OnEnable -= SpawnJarControlOnEnable;

#if HK_UNITY6
        _behaviourHook.Dispose();
#else
        HookEndpointManager.Unmodify(
            MonoMod.Utils.Extensions.GetStateMachineTarget(
                ReflectionHelper.GetMethodInfo(
                    typeof(SpawnJarControl),
                    "Behaviour"
                )
            ),
            SpawnJarControlOnBehaviour
        );
#endif
    }
}
