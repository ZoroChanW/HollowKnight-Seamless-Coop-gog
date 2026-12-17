namespace Hkmp.Game;

// Authored wave controllers in the pinned build. Only rooms with a matching
// persistent item commit a permanent clear. Path of Pain has no such key.
internal static class OrdinaryArenaScenes {
    // Single guard, two start volumes, one personal key on the corpse.
    internal const string LurkerRoom = "GG_Lurker";

    internal static string Controller(string scene) => scene switch {
        "Ruins1_09" or "Room_Fungus_Shaman" or "Crossroads_08" or "Crossroads_22" or "Ruins2_09" or
        "Fungus3_05" or "Fungus3_10" or "Waterways_13" or "White_Palace_02" or "White_Palace_20" => "Battle Scene",
        "Fungus1_32" or "Ruins1_23" or "Ruins1_31b" or "Ruins1_05" or "Fungus2_05" or "Deepnest_33" => "Battle Scene v2",
        LurkerRoom => "Lurker Control",
        _ => null
    };

    internal static bool HasLocalBattleGates(string scene) => Controller(scene) != null;
}
