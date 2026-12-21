using System;

namespace Hkmp.Game.Client.Save;

/// <summary>
/// Authored NPC grants whose permanent ability flag also serves as the member receipt.
/// </summary>
internal sealed class NpcGrant(string scene, string actor, string ability) {
    internal const string NailArt = "hasNailArt";
    internal const string AllNailArts = "hasAllNailArts";

    // UI Msg Get Item / All Nail Art Check. The other Knights never run the
    // pupil's item card. Derive this prerequisite from their own receipts.
    internal static bool HasAll(Func<string, bool> has) =>
        has("hasCyclone") && has("hasDashSlash") && has("hasUpwardSlash");

    // Paid lesson. Never include it in the free M06 / M18 recipient loop.
    internal static readonly NpcGrant Oro = new("Room_nailmaster_03", "NM Oro NPC", "hasUpwardSlash");
    internal static readonly NpcGrant[] FreeNailArts = [
        new("Room_nailmaster", "NM Mato NPC", "hasCyclone"),
        new("Room_nailmaster_02", "NM Sheo NPC", "hasDashSlash")
    ];

    internal PersistentItemKey Key { get; } = new() { SceneName = scene, Id = "NpcGrant/" + ability };
    internal string Actor => actor;
    internal string Ability => ability;

    internal static bool IsEntitlement(string field) =>
        field is NailArt or AllNailArts || Array.Exists(FreeNailArts, grant => grant.Ability == field);
}
