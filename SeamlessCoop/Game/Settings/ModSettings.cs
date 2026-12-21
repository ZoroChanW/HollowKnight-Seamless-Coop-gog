using System.Collections.Generic;
using Hkmp.Menu;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using Modding.Converters;
using Newtonsoft.Json;

namespace Hkmp.Game.Settings;

/// <summary>
/// Settings class that stores user preferences.
/// </summary>
internal class ModSettings {
    private int _bossBonus = SessionPopulation.DefaultBossBonus;
    public int BossBonus {
        get => _bossBonus;
        set => _bossBonus = SessionPopulation.ValidBonus(value);
    }

    // Optional local overlay. Native and third-party HUDs are independent.
    public bool ShowBossHealthBars { get; set; }
    public string CloakColor { get; set; } = string.Empty;
    public string CustomKnight { get; set; } = string.Empty;
    public bool ShowCustomKnights { get; set; } = true;
    public bool AutoCheckUpdates { get; set; } = true;
    public bool PreviewReleases { get; set; }
    public bool UpdateChannelInitialized { get; set; }

    // Earlier offline builds serialized false even though the switch was hidden.
    internal void InitializeUpdateChannel(string version) {
        if (UpdateChannelInitialized) return;
        PreviewReleases |= version?.Contains("-rc.") == true;
        UpdateChannelInitialized = true;
    }
    public bool UseUpdateMirror { get; set; }
    public int CloakShade { get; set; }

    /// <summary>
    /// The authentication key for the user.
    /// </summary>
    public string AuthKey { get; set; }

    // HKMultiplayerMOD 70c71082, HKMultiplayerMod.Initialize (MIT, Yesid Robayo).
    // A campaign indexes personal progress by this key, even before the first clean quit.
    internal void EnsureIdentity(System.Action save) {
        if (AuthUtil.IsValidAuthKey(AuthKey)) return;

        AuthKey = AuthUtil.GenerateAuthKey();
        save();
    }

    /// <summary>
    /// The keybinds for HKMP.
    /// </summary>
    [JsonConverter(typeof(PlayerActionSetConverter))]
    public Keybinds Keybinds { get; set; } = new();

    /// <summary>
    /// The last used address to join a server.
    /// </summary>
    public string ConnectAddress { get; set; }

    /// <summary>
    /// The last used port to join a server.
    /// </summary>
    public int ConnectPort { get; set; } = -1;

    /// <summary>
    /// The last used username to join a server.
    /// </summary>
    public string Username { get; set; }

    // HKMultiplayerMOD 999e9563 RememberRecentGame (MIT). Never store the code.
    internal sealed class RecentGame {
        public string Address { get; set; }
        public int Port { get; set; }
        public System.DateTime LastPlayed { get; set; }
    }

    public List<RecentGame> RecentGames { get; set; } = new();
    public bool TeammateArrows { get; set; }
    public bool SelfMarker { get; set; }

    // Local presentation only. Keep the silhouette visible even at the highest setting.
    private int _teammateTransparency;
    public int TeammateTransparency {
        get => _teammateTransparency;
        set => _teammateTransparency = System.Math.Min(8, System.Math.Max(0, value / 10)) * 10;
    }

    // Keep the existing local opt-out when upgrading from text cues.
    public bool QuickMessages { get; set; } = true;
    public bool SignalSounds { get; set; } = true;
    public bool SharePartySize { get; set; }

    internal void RememberRecentGame(string address, int port) {
        if (string.IsNullOrWhiteSpace(address) || port is < 1 or > 65535) return;
        RecentGames ??= new();
        RecentGames.RemoveAll(g => g == null || g.Address == address && g.Port == port);
        RecentGames.Insert(0, new RecentGame { Address = address, Port = port, LastPlayed = System.DateTime.UtcNow });
        while (RecentGames.Count > 3) RecentGames.RemoveAt(RecentGames.Count - 1);
        ConnectAddress = address;
        ConnectPort = port;
    }

    /// <summary>
    /// Whether to display a UI element for the ping.
    /// </summary>
    public bool DisplayPing { get; set; }

    /// <summary>
    /// Set of addon names for addons that are disabled by the user.
    /// </summary>
    // ReSharper disable once AutoPropertyCanBeMadeGetOnly.Global
    public HashSet<string> DisabledAddons { get; set; } = [];

    /// <summary>
    /// Whether full synchronisation of bosses, enemies, worlds, and saves is enabled.
    /// </summary>
    // ReSharper disable once AutoPropertyCanBeMadeGetOnly.Global
    public bool FullSynchronisation { get; set; }

    /// <summary>
    /// The last used server settings in a hosted server.
    /// </summary>
    public ServerSettings ServerSettings { get; set; }
}
