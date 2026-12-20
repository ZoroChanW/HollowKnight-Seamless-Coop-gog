using System.Collections.Generic;

namespace Hkmp.Game.Client.Save;

internal static class CampaignCityVisit {
    internal static readonly PersistentItemKey Key = new() { SceneName = "Town", Id = "NpcJourney/ZoteCity" };

    // Original SceneManager.mapZone == CITY in the supported native scene assets.
    // A validated room entry works for a member who already owns the map discovery.
    internal static readonly HashSet<string> Scenes = [
        "Crossroads_49b", "Ruins1_01", "Ruins1_02", "Ruins1_03", "Ruins1_04",
        "Ruins1_05", "Ruins1_05b", "Ruins1_05c", "Ruins1_06", "Ruins1_09",
        "Ruins1_17", "Ruins1_18", "Ruins1_24", "Ruins1_27", "Ruins1_28",
        "Ruins1_29", "Ruins1_30", "Ruins1_31", "Ruins1_31b", "Ruins2_01",
        "Ruins2_01_b", "Ruins2_03", "Ruins2_03b", "Ruins2_04", "Ruins2_05",
        "Ruins2_06", "Ruins2_07", "Ruins2_08", "Ruins2_09", "Ruins2_10b",
        "Ruins2_11", "Ruins2_11_b", "Ruins_Bathhouse", "Ruins_Elevator", "Ruins_House_01",
        "Ruins_House_02", "Ruins_House_03"
    ];
}
