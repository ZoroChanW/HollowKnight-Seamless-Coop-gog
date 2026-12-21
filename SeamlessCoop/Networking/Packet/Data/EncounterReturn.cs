using System;
using System.IO;
using System.Text;
using Hkmp.Game.Client.Save;

namespace Hkmp.Networking.Packet.Data;

// A current-save offer, not a new checkpoint. Authority, roster and retry
// still come exclusively from room bootstrap. No member key goes on the wire.
internal enum ReturnKind : byte { Alive, Fallen, Victory, Wake, Godhome, GodhomeFallen, Personal }

internal readonly record struct EncounterVitals(byte Masks, byte Blue, byte Soul, byte Reserve) {
    internal byte[] Report(ulong login, uint visit, uint sequence) =>
        [.. BitConverter.GetBytes(login), .. BitConverter.GetBytes(visit), .. BitConverter.GetBytes(sequence),
            Masks, Blue, Soul, Reserve];
}

internal sealed record EncounterReturn(string Scene, ReturnKind Kind, float X, float Y, EncounterVitals Vitals) {
    internal const ushort Index = ushort.MaxValue - 15;
    // Only persist a Shade reference with an already committed victory.
    public Guid Owner { get; init; }
    public uint Generation { get; init; }
    // A Godhome foyer contains several native exits for the same scene.
    public string EntryField { get; init; }
    // Session-only fence. A retry can complete during the ContinueGame fade.
    internal uint RoomGeneration { get; init; }
    internal uint RetryLease { get; init; }

    internal static string WakingRoom(string scene) => scene switch {
        BossRoster.Champion => "Crossroads_10",
        BossRoster.Kin => "Abyss_19",
        BossRoster.Tyrant => "Ruins1_24",
        BossRoster.Prince => DreamWake.Prince.Room,
        BossRoster.White => DreamWake.Defender.Room,
        BossRoster.Nightmare => BossRoster.Tent,
        BossRoster.Ordeal => "GG_Workshop",
        "GG_Workshop" or "GG_Atrium" or "GG_Atrium_Roof" => scene,
        _ => null
    };

    private static bool HasEntry(string scene, string field) => scene switch {
        "GG_Workshop" => SaveDataMapping.Instance.BossStatueCompletionVariables.Contains(field),
        "GG_Atrium" => field != "bossDoorStateTier5" &&
            SaveDataMapping.Instance.BossSequenceDoorCompletionVariables.Contains(field),
        "GG_Atrium_Roof" => field == "bossDoorStateTier5",
        _ => false
    };

    internal byte[] Bytes() {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write((byte) Kind);
        writer.Write(X);
        writer.Write(Y);
        writer.Write(Vitals.Masks);
        writer.Write(Vitals.Blue);
        writer.Write(Vitals.Soul);
        writer.Write(Vitals.Reserve);
        writer.Write(RoomGeneration);
        writer.Write(RetryLease);
        writer.Write(Encoding.UTF8.GetBytes(EntryField == null ? Scene : Scene + "#" + EntryField));
        return bytes.ToArray();
    }

    internal static EncounterReturn Read(byte[] data) {
        if (data.Length is <= 21 or > 128 || data[0] > (byte) ReturnKind.Personal) return null;
        var scene = Encoding.UTF8.GetString(data, 21, data.Length - 21);
        var kind = (ReturnKind) data[0];
        string field = null;
        var separator = scene.IndexOf('#');
        if (separator >= 0) {
            field = scene[(separator + 1)..];
            scene = scene[..separator];
            if (kind != ReturnKind.Wake || !HasEntry(scene, field)) return null;
        } else if (kind is ReturnKind.Godhome or ReturnKind.GodhomeFallen) {
            if (!scene.StartsWith("GG_", StringComparison.Ordinal)) return null;
        } else if (!BossRoster.SupportsAdmission(scene) && !Game.OrdinaryArenaScenes.HasLocalBattleGates(scene)) return null;
        var x = BitConverter.ToSingle(data, 1);
        var y = BitConverter.ToSingle(data, 5);
        if (!(System.Math.Abs(x) < 2048 && System.Math.Abs(y) < 2048)) return null;
        return new EncounterReturn(scene, kind, x, y, new EncounterVitals(data[9], data[10], data[11], data[12])) {
            RoomGeneration = BitConverter.ToUInt32(data, 13), RetryLease = BitConverter.ToUInt32(data, 17),
            EntryField = field
        };
    }
}
