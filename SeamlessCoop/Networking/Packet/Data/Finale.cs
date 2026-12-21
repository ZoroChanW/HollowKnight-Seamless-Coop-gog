using System;
using Hkmp.Game.Client.Save;

namespace Hkmp.Networking.Packet.Data;

// Only these native destinations are admissible. A scene name or coordinates
// supplied by a remote player can never become a travel instruction.
internal static class Finale {
    internal const ushort Offer = ushort.MaxValue - 5;
    // Same 17-byte visit stamp, separate from the ending branch ordinals.
    // The cue carries no travel destination and cannot commit a seal.
    internal const byte DreamEnter = 16;
    internal const byte DreamWound = 17;
    internal const byte CoreFocus = 18;
    internal static string Guardian(string scene, byte cue) => (scene, cue) switch {
        ("Ruins2_Watcher_Room", DreamEnter) or ("Dream_Guardian_Lurien", DreamWound) => "lurienDefeated",
        ("Fungus3_archive_02", DreamEnter) or ("Dream_Guardian_Monomon", DreamWound) => "monomonDefeated",
        ("Deepnest_Spider_Town", DreamEnter) or ("Dream_Guardian_Hegemol", DreamWound) => "hegemolDefeated",
        _ => null
    };

    internal const string Core = "Room_Final_Boss_Core";
    internal const string Dream = "Dream_Final_Boss";
    internal static readonly string[] Destinations = [Dream, "Cinematic_Ending_A", "Cinematic_Ending_B", "Cinematic_Ending_C"];
    internal static readonly ushort[] Records = new ushort[3];

    internal static void Register(SaveDataMapping map, ref ushort index) {
        for (var i = 0; i < Records.Length; i++) {
            var key = new PersistentItemKey { SceneName = "SeamlessCampaign", Id = Destinations[i + 1] };
            Records[i] = index++;
            map.PersistentBoolIndices.Add(key, Records[i]);
            map.PersistentBoolVarProperties.Add(key, new SaveDataMapping.VarProperties {
                Sync = true, SyncType = SaveDataMapping.SyncType.Server
            });
        }
    }

    internal static string Source(int branch) => branch == 3 ? Dream : Core;

    // Scene ownership may change during the cutscene. Match the authenticated
    // login, the Knight's visit and the arena lifetime, not the simulation lease.
    internal static byte[] Signal(ulong login, RoomStamp room, byte branch) =>
        [branch, .. BitConverter.GetBytes(login), .. BitConverter.GetBytes(room.Visit), .. BitConverter.GetBytes(room.Generation)];

    internal static bool Matches(byte[] bytes, ulong login, RoomStamp room, string scene) =>
        MatchesVisit(bytes, login, room) && bytes[0] < Destinations.Length && scene == Source(bytes[0]);

    internal static bool MatchesVisit(byte[] bytes, ulong login, RoomStamp room) =>
        bytes is { Length: 17 } &&
        login != 0 && room.Generation != 0 && login == BitConverter.ToUInt64(bytes, 1) &&
        room.Visit == BitConverter.ToUInt32(bytes, 9) && room.Generation == BitConverter.ToUInt32(bytes, 13);
}
