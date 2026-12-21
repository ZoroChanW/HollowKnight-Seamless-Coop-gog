// Adapted from HKMultiplayerMOD MatchHostLevel.BuildBools, IntFields, Summarize
// and CharacterData.IsIndividualItem (999e9563, MIT, Copyright 2026 Yesid Robayo).
using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Game.Client.Save;
using Hkmp.Game.Server.Save;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server;

// A short-lived offer. Durable receipts are the very same PlayerData and
// PersistentBoolItem entries the native pickups and purchases check.
internal sealed class MatchProgress {
    private static SaveDataMapping Map => SaveDataMapping.Instance;
    private static ushort Id(string field) => Map.PlayerDataIndices.GetByFirst(field);
    private static readonly string[] BoolFields = BuildBools();

    private static string[] BuildBools() {
        var fields = new List<string> {
            "hasDash", "hasShadowDash", "hasWalljump", "hasDoubleJump", "hasSuperDash", "hasAcidArmour",
            "hasKingsBrand", "hasDreamNail", "hasCyclone", "hasDashSlash", "hasUpwardSlash", "hasLantern"
        };
        for (var i = 1; i <= 40; i++) {
            // Grub rewards, Fragile custody, quest transformations and Grimm branches
            // require their own native eligibility, even when a partner owns them.
            if (i is 3 or 23 or 24 or 25 or 30 or 35 or 36 or 40) continue;
            fields.Add($"gotCharm_{i}");
        }
        return fields.ToArray();
    }

    // Paired native Shiny Control receipts, keyed by the authored scene and object.
    private static readonly Dictionary<string, PersistentItemKey> Pickups = new() {
        ["gotCharm_6"] = new() { SceneName = "Tutorial_01", Id = "Shiny Item (1)" },
        ["gotCharm_22"] = new() { SceneName = "Crossroads_22", Id = "Shiny Item" },
        ["gotCharm_20"] = new() { SceneName = "Crossroads_ShamanTemple", Id = "Shiny Item" },
        ["gotCharm_33"] = new() { SceneName = "Ruins1_30", Id = "Shiny Item Stand" },
        ["hasDash"] = new() { SceneName = "Fungus1_04", Id = "Shiny Item" },
        ["gotCharm_12"] = new() { SceneName = "Fungus1_14", Id = "Shiny Item" },
        ["gotCharm_5"] = new() { SceneName = "Fungus1_28", Id = "Shiny Item" },
        ["gotCharm_28"] = new() { SceneName = "Fungus1_Slug", Id = "Shiny Item" },
        ["notchShroomOgres"] = new() { SceneName = "Fungus2_05", Id = "Shiny Item" },
        ["hasWalljump"] = new() { SceneName = "Fungus2_14", Id = "Shiny Item Stand" },
        ["gotCharm_17"] = new() { SceneName = "Fungus2_20", Id = "Shiny Item Stand" },
        ["gotCharm_31"] = new() { SceneName = "Fungus2_23", Id = "Shiny Item Stand" },
        ["gotCharm_13"] = new() { SceneName = "Fungus2_31", Id = "Shiny Item Charm" },
        ["notchFogCanyon"] = new() { SceneName = "Fungus3_28", Id = "Shiny Item" },
        ["gotCharm_27"] = new() { SceneName = "Cliffs_05", Id = "Shiny Item Stand" },
        ["gotCharm_21"] = new() { SceneName = "RestingGrounds_10", Id = "Shiny Item Stand" },
        ["gotCharm_38"] = new() { SceneName = "RestingGrounds_17", Id = "Shiny Item Stand" },
        ["gotCharm_34"] = new() { SceneName = "Mines_36", Id = "Shiny Item Stand" },
        ["gotCharm_16"] = new() { SceneName = "Deepnest_44", Id = "Shiny Item Stand" },
        ["gotCharm_39"] = new() { SceneName = "Deepnest_45_v02", Id = "Shiny Item (1)" },
        ["gotCharm_32"] = new() { SceneName = "Deepnest_East_14b", Id = "Shiny Item" },
        ["hasKingsBrand"] = new() { SceneName = "Room_Wyrm", Id = "Shiny Item Stand" },
        ["gotCharm_9"] = new() { SceneName = "Abyss_08", Id = "Shiny Item" },
        ["gotCharm_10"] = new() { SceneName = "Waterways_05", Id = "Shiny Item" },
        ["gotCharm_11"] = new() { SceneName = "Waterways_12", Id = "Shiny Item" },
        ["gotCharm_29"] = new() { SceneName = "Hive_05", Id = "Shiny Item Stand" },
    };

    internal readonly Dictionary<ushort, byte[]> Changes = new();
    internal readonly byte[] Summary = new byte[7]; // abilities, spells, charms, grades, shards, fragments, notches
    internal int Request;
    internal uint Visit;
    internal DateTime Expires;

    internal static bool Finite(PersistentItemKey key) =>
        key.Id is "Heart Piece" or "Vessel Fragment" || Pickups.ContainsValue(key);

    // A native pickup can save in the same frame, before the owner's
    // incremental PlayerData packet. On reopen the new delta baseline
    // already includes it. Only fold in explicit permanent acquisitions.
    internal static void RestoreOwner(Dictionary<ushort, byte[]> owner, Func<string, bool> acquired) {
        foreach (var field in BoolFields) {
            if (!ServerSaveData.IsSet(owner, Id(field)) && acquired(field)) owner[Id(field)] = [1];
        }
    }

    internal static bool Permanent(string field) =>
        Array.IndexOf(BoolFields, field) >= 0 || field is "slyShellFrag1" or "slyShellFrag2" or
            "slyShellFrag3" or "slyShellFrag4" or "slyVesselFrag1" or "slyVesselFrag2" or
            "vesselFragStagNest" or "salubraNotch1" or "salubraNotch2" or "salubraNotch3" or
            "salubraNotch4" or "notchShroomOgres" or "notchFogCanyon" or "heartPieceMax" or "vesselFragmentMax";

    internal static bool IsGain(ushort index, byte[] value) {
        if (!Map.PlayerDataIndices.TryGetValue(index, out var field))
            return value is [1] && Map.PersistentBoolIndices.TryGetValue(index, out var item) &&
                Map.PersistentBoolVarProperties[item].SyncType == SaveDataMapping.SyncType.Player && Finite(item);
        if (Map.PlayerDataVarProperties[field].SyncType != SaveDataMapping.SyncType.Player) return false;
        if (Permanent(field) || field is "hasCharm" or "hasNailArt" or "hasAllNailArts" or "hasSpell" or "honedNail")
            return value is [1];
        return value.Length == sizeof(int) && field is "fireballLevel" or "quakeLevel" or "screamLevel" or
            "nailSmithUpgrades" or "nailDamage" or "charmSlots" or "charmsOwned" or "maxHealthBase" or
            "heartPieces" or "MPReserveMax" or "vesselFragments";
    }

    internal static MatchProgress Build(Dictionary<ushort, byte[]> host, Dictionary<ushort, byte[]> guest) {
        var plan = new MatchProgress();
        var changes = plan.Changes;
        bool Has(string field) => ServerSaveData.IsSet(guest, Id(field)) || changes.ContainsKey(Id(field));
        bool Own(string field) => ServerSaveData.IsSet(host, Id(field));
        static int Number(Dictionary<ushort, byte[]> data, string field, int initial = 0) =>
            data.TryGetValue(Id(field), out var b) && b.Length == 4 ? BitConverter.ToInt32(b, 0) : initial;
        void Flag(string field) {
            if (!Has(field)) changes[Id(field)] = [1];
        }
        void Set(string field, int value) => changes[Id(field)] = BitConverter.GetBytes(value);
        void Claim(string field) {
            Flag(field);
            if (Pickups.TryGetValue(field, out var key) && Map.PersistentBoolIndices.TryGetValue(key, out var item) &&
                Map.PersistentBoolVarProperties[key].SyncType == SaveDataMapping.SyncType.Player)
                changes[item] = [1];
        }

        foreach (var field in BoolFields) {
            if (!Own(field) || Has(field)) continue;
            if (field == "hasShadowDash" && !Has("hasDash")) continue;
            Claim(field);
            if (field.StartsWith("gotCharm_", StringComparison.Ordinal)) plan.Summary[2]++;
            else plan.Summary[0]++;
        }
        if (plan.Summary[2] != 0) {
            Flag("hasCharm");
            Set("charmsOwned", System.Math.Min(40, Number(guest, "charmsOwned") + plan.Summary[2]));
        }
        if (changes.ContainsKey(Id("hasCyclone")) || changes.ContainsKey(Id("hasDashSlash")) ||
            changes.ContainsKey(Id("hasUpwardSlash"))) {
            Flag("hasNailArt");
            if (NpcGrant.HasAll(Has)) Flag(NpcGrant.AllNailArts);
        }

        foreach (var field in new[] { "fireballLevel", "quakeLevel", "screamLevel" }) {
            var level = Number(host, field);
            if (level is < 1 or > 2 || level <= Number(guest, field)) continue;
            Set(field, level);
            Flag("hasSpell");
            plan.Summary[1]++;
        }
        var grade = Number(host, "nailSmithUpgrades");
        var previous = Number(guest, "nailSmithUpgrades");
        if (grade is > 0 and <= 4 && previous >= 0 && grade > previous &&
            Number(host, "nailDamage") == 5 + 4 * grade && Number(guest, "nailDamage", 5) <= 5 + 4 * grade) {
            Set("nailSmithUpgrades", grade);
            Set("nailDamage", 5 + 4 * grade);
            Flag("honedNail");
            plan.Summary[3] = (byte)(grade - previous);
        }

        Fragments("Heart Piece", "maxHealthBase", 5, 1, "heartPieces", 4, 16, "heartPieceMax", 4,
            "slyShellFrag1", "slyShellFrag2", "slyShellFrag3", "slyShellFrag4");
        Fragments("Vessel Fragment", "MPReserveMax", 0, 33, "vesselFragments", 3, 9, "vesselFragmentMax", 5,
            "slyVesselFrag1", "slyVesselFrag2", "vesselFragStagNest");

        void Fragments(string item, string cap, int initial, int step, string pieces, int unit, int max,
            string full, int category, params string[] fields) {
            int Count(Dictionary<ushort, byte[]> data) {
                var value = Number(data, cap, initial) - initial;
                var rest = Number(data, pieces);
                return value < 0 || value % step != 0 || rest < 0 || rest >= unit ? -1 : value / step * unit + rest;
            }
            var mine = Count(guest);
            var target = Count(host);
            if (mine < 0 || target <= mine || target > max || Has(full)) return;
            var sources = Map.PersistentBoolVarProperties.Where(p => p.Key.Id == item &&
                    p.Value.Sync && p.Value.SyncType == SaveDataMapping.SyncType.Player)
                .Select(p => Map.PersistentBoolIndices.GetByFirst(p.Key)).Concat(fields.Select(Id)).OrderBy(i => i).ToArray();
            // Unknown guest provenance could overlap any candidate. Never infer a
            // receipt from an aggregate or award more than the confirmed gap.
            if (sources.Count(i => ServerSaveData.IsSet(guest, i)) != mine ||
                sources.Count(i => ServerSaveData.IsSet(host, i)) > target) return;
            var count = mine;
            foreach (var index in sources) {
                if (!ServerSaveData.IsSet(host, index) || ServerSaveData.IsSet(guest, index)) continue;
                // Count these receipts for provenance, but leave milestone and
                // paid fountain collection to the guest's own native quest.
                if (Map.PersistentBoolIndices.TryGetValue(index, out var key) &&
                    key.SceneName is "Room_Mansion" or "Crossroads_38" or "Abyss_04" or "Room_Bretta") continue;
                changes[index] = [1];
                if (++count == target) break;
            }
            if (count == mine) return;
            Set(cap, initial + count / unit * step);
            Set(pieces, count % unit);
            if (count == max) Flag(full);
            plan.Summary[category] = (byte)(count - mine);
        }

        var slots = Number(guest, "charmSlots", 3);
        var goal = Number(host, "charmSlots", 3);
        var notches = new[] { "notchShroomOgres", "notchFogCanyon", "salubraNotch1", "salubraNotch2",
            "salubraNotch3", "salubraNotch4" };
        if (slots == 3 + notches.Count(Has) && goal <= 11 && goal >= 3 + notches.Count(Own)) {
            foreach (var field in notches) {
                if (slots >= goal) break;
                if (!Own(field) || Has(field)) continue;
                if (field.StartsWith("salubra", StringComparison.Ordinal) &&
                    Number(guest, "charmsOwned") + plan.Summary[2] < new[] { 5, 10, 18, 25 }[field.Last() - '1']) continue;
                Claim(field);
                Set("charmSlots", ++slots);
                plan.Summary[6]++;
            }
        }
        return plan;
    }

    internal bool Same(MatchProgress other) => Changes.Count == other.Changes.Count &&
        Changes.All(e => other.Changes.TryGetValue(e.Key, out var bytes) && e.Value.SequenceEqual(bytes));

    internal byte[] Receipt() {
        var data = new CurrentSave { SaveData = Changes };
        var packet = new Packet();
        data.WriteData(packet);
        return packet.ToArray();
    }
}
