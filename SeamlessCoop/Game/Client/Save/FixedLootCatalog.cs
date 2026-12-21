using System.Collections.Generic;
using Hkmp.Util;
using Newtonsoft.Json;

namespace Hkmp.Game.Client.Save;

// An authored, permanent container marker and its native Geo denominations. Enemy
// drops, temporary sources and randomized amounts do not enter this catalogue.
internal sealed class FixedLootSource {
    [JsonProperty("scene")] public string Scene { get; set; }
    [JsonProperty("id")] public string Id { get; set; }
    [JsonProperty("hits")] public byte Hits { get; set; }
    [JsonProperty("perHit")] public byte[] PerHit { get; set; }
    [JsonProperty("final")] public byte[] Final { get; set; }

    internal PersistentItemKey Key => new() { Id = Id, SceneName = Scene };
    internal ushort WorldIndex { get; set; }
    internal ushort LegacyIndex { get; set; }
    internal ushort FirstReceipt { get; set; }
    internal bool IsRock => Hits != 0;

    internal int Released(int state, int denomination) => IsRock
        ? (Hits - System.Math.Clamp(state, 0, (int)Hits)) * PerHit[denomination] + (state == 0 ? Final[denomination] : 0)
        : state == 1 ? Final[denomination] : 0;

    internal int InitialState => IsRock ? Hits : 0;
    internal bool HasRelease(int state) => IsRock ? state < Hits : state == 1;

    internal int Entitlement(int state, int priorState, int denomination) =>
        System.Math.Max(0, Released(state, denomination) - Released(priorState, denomination));

    // The last Hit precedes Destroy. Only the latter may show the final bonus.
    internal int Limit(int state, int priorState, int denomination, bool hit) =>
        System.Math.Max(0, Entitlement(state, priorState, denomination) -
            (IsRock && state == 0 && hit ? Final[denomination] : 0));
}

internal static class FixedLootCatalog {
    internal static readonly FixedLootSource[] Sources = FileUtil.LoadObjectFromEmbeddedJson<FixedLootSource[]>("Hkmp.Resource.fixed-loot.json");
    internal static readonly Dictionary<PersistentItemKey, FixedLootSource> ByObject = new();
    internal static readonly Dictionary<ushort, (FixedLootSource Source, int Denomination)> Receipts = new();
    internal static readonly HashSet<ushort> Legacy = new();

    internal static void Register(SaveDataMapping save, ref ushort index) {
        foreach (var source in Sources) {
            ByObject[source.Key] = source;
            source.WorldIndex = source.IsRock ? save.GeoRockIndices[source.Key] : save.PersistentBoolIndices[source.Key];

            var legacyKey = new PersistentItemKey { SceneName = source.Scene, Id = "SeamlessFixedLootLegacy/" + source.Id };
            source.LegacyIndex = index++;
            save.PersistentIntIndices.Add(legacyKey, source.LegacyIndex);
            save.PersistentIntVarProperties.Add(legacyKey, new SaveDataMapping.VarProperties { SyncType = SaveDataMapping.SyncType.Server });
            Legacy.Add(source.LegacyIndex);

            source.FirstReceipt = index;
            for (var i = 0; i < 3; i++) {
                var key = new PersistentItemKey { SceneName = source.Scene, Id = "SeamlessFixedLoot/" + i + "/" + source.Id };
                save.PersistentIntIndices.Add(key, index);
                save.PersistentIntVarProperties.Add(key, new SaveDataMapping.VarProperties { SyncType = SaveDataMapping.SyncType.Player });
                Receipts.Add(index++, (source, i));
            }
        }
    }
}
