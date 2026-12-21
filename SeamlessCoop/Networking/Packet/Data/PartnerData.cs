using System;

namespace Hkmp.Networking.Packet.Data;

// Display data only. Short, fixed layouts avoid deserializing arbitrary strings.
// Vitals has a ten-byte native header followed by charms, a map room index and status.
internal static class PartnerData {
    // Vitals is session-wide. Its unused sequence word can carry the equipped
    // charm variants without changing the payload, IDs or any spatial stamp.
    // Legacy relays wrote zero or a room visit. Only accept the tagged form.
    internal const uint CharmTag = 0x434D0100;
    internal static uint CharmForms(uint sequence) => (sequence & ~31u) == CharmTag ? sequence : 0;

    // HKMultiplayerMOD Companions (MIT). Each occupied slot has a
    // generation and up to six native sprite indices. No asset payloads.
    internal const int MaxCompanions = 12;
    internal const int MaxParts = 6;

    // Authorised presentation cues, scoped to their scene. No arbitrary FSM state
    // or action reference is accepted. The marker is outside the page range.
    internal const byte Stage = byte.MaxValue;
    internal static readonly string[] TentCues = [
        "Spotlight Anim", "Sting", "Tele SFX", "Grimm Appear", "Meet 1", "Meet 2", "Box Up 3", "Accept",
        "Get Charm", "Box Up 4", "Ritual Complete", "Tele Out Anim", "Tele Poof", "End",
        "Tele SFX 2", "Grimm Appear 2", "Levelup 1", "Levelup 2", "Hand Out", "Click", "Flame Ring",
        "Level Up To 2", "Levelup 3", "Tele SFX 3", "Grimm Appear 3", "Battle Convo 1", "Absorb Start",
        "Absorb End", "Box Up 7", "Battle Convo 2", "Hand Out 2", "Click 2", "Lights Up", "Battle Convo 3",
        "Tele SFX 4", "Grimm Appear 4", "Absorb Start 2", "Absorb End 2", "Look Back 2",
        "Hand Out 3", "Click 3", "Lights Up 2", "Battle Start"
    ];

    // Append to the cue space. No choice, payment or CreateObject event.
    internal static readonly string[] RitualCues = ["Start Summon", "Summoning 1", "Summoning 2", "Spawn", "Retreat"];

    internal const byte ClothEmerge = 48;
    internal const string ClothRoom = "Fungus2_09";

    internal static string StageRoom(byte id) => id < TentCues.Length ? BossRoster.Tent :
        id < TentCues.Length + RitualCues.Length ? ShadeRoster.RitualRoom :
        id == ClothEmerge ? ClothRoom : null;

    // Non-bench story pose (Shop Region). This is never a rest request.
    internal const byte StorySeat = 5;

    private static bool Companions(byte[] data) {
        if (data.Length < 5 || data[4] > MaxCompanions) return false;
        var used = 0;
        var offset = 5;
        for (var i = 0; i < data[4]; i++) {
            if (offset + 22 > data.Length) return false;
            var slot = data[offset];
            if (slot >= MaxCompanions || (used & (1 << slot)) != 0 ||
                !Coordinate(data, offset + 3, 10000) || !Coordinate(data, offset + 7, 10000) ||
                !Coordinate(data, offset + 11, 10000)) return false;
            used |= 1 << slot;
            var visible = data[offset + 21];
            if (visible >= 1 << MaxParts) return false;
            offset += 22;
            for (var mask = (int) visible; mask != 0; mask &= mask - 1) offset += 3;
        }
        return offset == data.Length;
    }

    // Scene authority's lease, sample number and sample age (0.5 ms).
    // Each entry is a stable path, existing loop hash and cycle fraction.
    internal const int HazardHeader = 10;
    internal const int HazardSize = 12;
    internal const int MaxHazards = 60;

    internal static bool HazardSource(bool simulator, uint lease, byte[] data) =>
        simulator && lease != 0 && BitConverter.ToUInt32(data, 0) == lease;

    internal static bool Valid(ObservationId kind, byte[] data) {
        switch (kind) {
            case ObservationId.Hazards:
                if (data.Length <= HazardHeader || data.Length > HazardHeader + MaxHazards * HazardSize ||
                    (data.Length - HazardHeader) % HazardSize != 0 || BitConverter.ToUInt32(data, 4) == 0) return false;
                for (var i = HazardHeader; i < data.Length; i += HazardSize) {
                    if (BitConverter.ToSingle(data, i + 8) is not (>= 0f and <= 1f)) return false;
                }
                return true;
            case ObservationId.Vitals:
                if (data.Length < 13 || data[9] > 40 || data.Length != 13 + data[9] || data[^1] > StorySeat ||
                    data[7] > 4) return false;
                for (var i = 10; i < data.Length - 3; i++)
                    if (data[i] is 0 or > 40) return false;
                return true;
            case ObservationId.Gate:
                if (data.Length < 2) return false;
                if (BitConverter.ToUInt16(data, 0) == ushort.MaxValue) return data.Length == 2;
                return data.Length == 10 && Coordinate(data, 2, 10000) && Coordinate(data, 6, 10000);
            case ObservationId.Companions:
                return Companions(data);
            case ObservationId.Dialogue:
                if (data.Length == 2) return data[0] == Stage && StageRoom(data[1]) != null;
                // HKMMOD PartnerConversationPage. Only native language identifiers travel.
                // A zero page closes the sender's panel and never carries text.
                if (data.Length == 1) return data[0] == 0;
                if (data.Length < 4 || data[0] is 0 or > 60 || data[1] is 0 or > 64 ||
                    data.Length - 2 - data[1] is < 1 or > 128) return false;
                for (var i = 2; i < data.Length; i++)
                    if (data[i] is < 32 or > 126) return false;
                return true;
            case ObservationId.Quick:
                return data.Length == 1 && data[0] < 4;
            case ObservationId.Pins:
                var offset = 0;
                for (var color = 0; color < 4; color++) {
                    if (offset >= data.Length) return false;
                    var count = data[offset++];
                    if (count > 32 || offset + count * 12 > data.Length) return false;
                    for (var i = 0; i < count * 3; i++, offset += 4)
                        if (!Coordinate(data, offset, 1000)) return false;
                }
                return offset == data.Length;
            default:
                return false;
        }
    }

    private static bool Coordinate(byte[] data, int offset, int limit) =>
        System.Math.Abs(BitConverter.ToSingle(data, offset)) <= limit;
}
