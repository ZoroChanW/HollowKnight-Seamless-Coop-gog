using System.Collections.Generic;
using Hkmp.Game.Client.Entity.Component;
using Hkmp.Util;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity; 

/// <summary>
/// Static class that manages loading and storing of entity data. Such as names of game objects, names of FSMs and
/// corresponding types.
/// </summary>
internal static class EntityRegistry {
    /// <summary>
    /// The file path of the embedded resource file for the entity registry.
    /// </summary>
    private const string EntityRegistryFilePath = "Hkmp.Resource.entity-registry.json";
    
    /// <summary>
    /// List of all entity registry entries that are loaded from the embedded file.
    /// </summary>
    private static List<EntityRegistryEntry> Entries { get; }

    static EntityRegistry() {
        Entries = FileUtil.LoadObjectFromEmbeddedJson<List<EntityRegistryEntry>>(EntityRegistryFilePath);
        if (Entries == null) {
            Logger.Warn("Could not load entity registry");
        }
    }

    // Do not capture each registry entry in a predicate. Even a rejected
    // name would otherwise allocate a closure in the inner scene scan.
    private static bool HasFsm(GameObject candidate, string name) {
        foreach (var fsm in candidate.GetComponents<PlayMakerFSM>()) {
            if (fsm.Fsm.Name.Equals(name)) return true;
        }
        return false;
    }

    /// <summary>
    /// Try to get the corresponding entry from the given enumerable of entries and the given game object.
    /// </summary>
    /// <param name="gameObject">The game object to find the entry for.</param>
    /// <param name="foundEntry">The entry if it was found; otherwise null.</param>
    /// <returns>true if the entry was found; otherwise false.</returns>
    public static bool TryGetEntry(
        GameObject gameObject,
        out EntityRegistryEntry foundEntry
    ) {
        return TryGetEntry(Entries, gameObject, out foundEntry);
    }

    /// <summary>
    /// Try to get the corresponding entry from the given enumerable of entries and the given game object.
    /// </summary>
    /// <param name="entries">The enumerable of entries to check for.</param>
    /// <param name="gameObject">The game object to find the entry for.</param>
    /// <param name="foundEntry">The entry if it was found; otherwise null.</param>
    /// <returns>true if the entry was found; otherwise false.</returns>
    public static bool TryGetEntry(
        IEnumerable<EntityRegistryEntry> entries, 
        GameObject gameObject, 
        out EntityRegistryEntry foundEntry
    ) {
        // Unity marshals a new string on every Object.name access. Read it once
        // per candidate, not once per registry row during scene activation.
        var objectName = gameObject.name;
        var longestBaseName = 0;
        foundEntry = null;

        foreach (var entry in entries) {
            if (!objectName.Contains(entry.BaseObjectName)) {
                continue;
            }

            // Ordinary wave rooms use each Knight's native entry trigger and BG Control.
            // Registering the gate would replace it with the authority's visible, solid replica.
            if (entry.Type == EntityType.BattleGate && entry.FsmName == "BG Control" &&
                OrdinaryArenaScenes.HasLocalBattleGates(gameObject.scene.name)) {
                continue;
            }

            // If the entry has an FSM name defined and the child object does not have any FSM components
            // that match this name, we continue
            if (entry.FsmName != null && !HasFsm(gameObject, entry.FsmName)) {
                continue;
            }

            // If the entry has a parent name defined, we need to check if the parent of the game object matches it
            if (entry.ParentName != null) {
                var parent = gameObject.transform.parent;
                // No parent at all, so it trivially doesn't match the name
                if (!parent) {
                    continue;
                }

                if (!parent.gameObject.name.Contains(entry.ParentName)) {
                    continue;
                }
            }

            // Specifically check for entries that don't have a defined FSM whether they contain the
            // correct component(s)
            if (entry.Type == EntityType.DreamPlatform) {
                if (!gameObject.GetComponent<DreamPlatform>()) {
                    continue;
                }
            } else if (entry.Type == EntityType.Tiktik) {
                if (!gameObject.GetComponent<Climber>()) {
                    continue;
                }
            } else if (entry.Type == EntityType.VengeflySummon) {
                if (!gameObject.GetComponent<EnemySpawner>()) {
                    continue;
                }
            } else if (entry.Type == EntityType.CollectorJar) {
                if (!gameObject.GetComponent<SpawnJarControl>()) {
                    continue;
                }
            } else if (entry.Type == EntityType.Garpede) {
                if (!gameObject.GetComponent<BigCentipede>()) {
                    continue;
                }
            } else if (entry.Type == EntityType.ShadowCreeper) {
                if (!gameObject.GetComponent<Crawler>()) {
                    continue;
                }
            } else if (entry.Type == EntityType.GrimmFireball) {
                if (!gameObject.GetComponent<GrimmballControl>()) {
                    continue;
                }
            }

            var baseNameLength = entry.BaseObjectName.Length;
            if (baseNameLength > longestBaseName) {
                longestBaseName = baseNameLength;
                foundEntry = entry;
            }
        }

        if (longestBaseName == 0) {
            foundEntry = null;
            return false;
        }

        return true;
    }
}

/// <summary>
/// Class representing a single entry in the entity registry that contains the relevant data for an entity type.
/// </summary>
internal class EntityRegistryEntry {
    /// <summary>
    /// The base of the game object name of the entity.
    /// For example: "Zombie Leaper", which in-game can be represented as "Zombie Leaper (Clone) (1)"
    /// </summary>
    [JsonProperty("base_object_name")]
    public string BaseObjectName { get; set; }

    [JsonProperty("boss_target_decisions")]
    public string[] BossTargetDecisions { get; set; }

    [JsonProperty("ordinary_target")]
    public bool OrdinaryTarget { get; set; }

    [JsonProperty("detached_parts")]
    public string[] DetachedParts { get; set; }

    // Authored encounter actors whose native HealthManager has no battleScene reference.
    [JsonProperty("encounter_member")]
    public bool EncounterMember { get; set; }
    
    /// <summary>
    /// The type of the entity.
    /// </summary>
    [JsonConverter(typeof(StringEnumConverter))]
    [JsonProperty("type")]
    public EntityType Type { get; set; }
    
    /// <summary>
    /// The name of the FSM that this entity has. Can be empty if the entity does not have a FSM.
    /// </summary>
    [JsonProperty("fsm_name")]
    public string FsmName { get; set; }
    
    /// <summary>
    /// The name of the parent of this object. Can be empty if there is no parent or it is not relevant.
    /// </summary>
    [JsonProperty("parent_name")]
    public string ParentName { get; set; }

    /// <summary>
    /// Array of additional entity component that should be initialized for the entity.
    /// </summary>
    [JsonProperty("components")]
    public EntityComponentType[] ComponentTypes { get; set; }

    /// <summary>
    /// List of entries that are children of this entry.
    /// </summary>
    [JsonProperty("children")]
    public List<EntityRegistryEntry> Children { get; set; }
}
