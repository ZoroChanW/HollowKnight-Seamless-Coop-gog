using System.IO;
using UnityEngine;

namespace Hkmp.Util;

/// <summary>Which store build of the game is running. Read on the Unity main thread first.</summary>
internal static class Store {
    // GOG ships no Steam native library, so Steam invites and lobbies can never work there.
    internal static readonly bool HasSteam =
        File.Exists(Path.Combine(Application.dataPath, "Plugins", "x86_64", "steam_api64.dll"));
}
