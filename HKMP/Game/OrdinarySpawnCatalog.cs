using System.Collections.Generic;
using Hkmp.Util;

namespace Hkmp.Game;

internal static class OrdinarySpawnCatalog {
    // Shipped GameObject path IDs in the pinned level files fit below bit 15.
    // The high namespace keeps their room binding disjoint from transient wire IDs.
    internal const int Authored = 0x8000;
    internal static readonly Dictionary<string, Dictionary<string, ushort>> Paths =
        FileUtil.LoadObjectFromEmbeddedJson<Dictionary<string, Dictionary<string, ushort>>>("Hkmp.Resource.ordinary-spawns.json");
    internal static bool Contains(string scene, ushort id) => id >= Authored &&
        Paths.TryGetValue(scene, out var paths) && paths.ContainsValue((ushort)(id - Authored));
}
