using System;
using System.Reflection;
using Hkmp.Api.Server;
using Hkmp.Menu;

// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable AutoPropertyCanBeMadeGetOnly.Global
// ReSharper disable StringLiteralTypo

namespace Hkmp.Game.Settings;

/// <inheritdoc cref="IServerSettings" />
public class ServerSettings : IServerSettings, IEquatable<ServerSettings> {
    // Keep HKMP's writable slots and reflection order for old settings files,
    // addons and v25. A legacy PvP flag can never opt another player into damage.
    internal static PropertyInfo[] EditableProperties() => Array.FindAll(
        typeof(ServerSettings).GetProperties(), p => p.IsDefined(typeof(ModMenuSettingAttribute), false));

    /// <inheritdoc />
    public bool IsPvpEnabled { get => false; set { } }

    /// <inheritdoc />
    public bool IsBodyDamageEnabled { get => false; set { } }

    /// <inheritdoc />
    [SettingAlias("globalmapicons")]
    [ModMenuSetting("settings.AlwaysShowMapIcons", "settings.AlwaysShowMapIcons.hint")]
    public bool AlwaysShowMapIcons { get; set; }

    /// <inheritdoc />
    [SettingAlias("compassicon", "compassicons", "waywardicon", "waywardicons")]
    [ModMenuSetting("settings.OnlyBroadcastMapIconWithWaywardCompass", "settings.OnlyBroadcastMapIconWithWaywardCompass.hint")]
    public bool OnlyBroadcastMapIconWithWaywardCompass { get; set; } = true;

    // The two public v25 flags have three effective combinations. Keep the
    // legacy compass preference intact while the global override is active.
    internal int MapVisibility {
        get => AlwaysShowMapIcons ? 2 : OnlyBroadcastMapIconWithWaywardCompass ? 1 : 0;
        set {
            AlwaysShowMapIcons = value == 2;
            if (!AlwaysShowMapIcons) OnlyBroadcastMapIconWithWaywardCompass = value == 1;
        }
    }

    /// <inheritdoc />
    [SettingAlias("names")]
    [ModMenuSetting("settings.DisplayNames", "settings.DisplayNames.hint")]
    public bool DisplayNames { get; set; } = true;

    /// <inheritdoc />
    [SettingAlias("teams")]
    [ModMenuSetting("settings.TeamsEnabled", "settings.TeamsEnabled.hint")]
    public bool TeamsEnabled { get; set; }

    /// <inheritdoc />
    [SettingAlias("skins")]
    [ModMenuSetting("settings.AllowSkins", "settings.AllowSkins.hint")]
    public bool AllowSkins { get; set; } = true;

    /// <inheritdoc />
    public bool AllowParries { get => false; set { } }

    /// <inheritdoc />
    public byte NailDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte GrubberflyElegyDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte VengefulSpiritDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte ShadeSoulDamage { get; set; } = 2;

    /// <inheritdoc />
    public byte DesolateDiveDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte DescendingDarkDamage { get; set; } = 2;

    /// <inheritdoc />
    public byte HowlingWraithDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte AbyssShriekDamage { get; set; } = 2;

    /// <inheritdoc />
    public byte GreatSlashDamage { get; set; } = 2;

    /// <inheritdoc />
    public byte DashSlashDamage { get; set; } = 2;

    /// <inheritdoc />
    public byte CycloneSlashDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte SporeShroomDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte SporeDungShroomDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte ThornOfAgonyDamage { get; set; } = 1;

    /// <inheritdoc />
    public byte SharpShadowDamage { get; set; } = 1;

    /// <summary>
    /// Set all properties in this <see cref="ServerSettings"/> instance to the values from the given
    /// <see cref="ServerSettings"/> instance.
    /// </summary>
    /// <param name="serverSettings">The instance to copy from.</param>
    public void SetAllProperties(ServerSettings serverSettings) {
        // Use reflection to copy over all properties into this object
        foreach (var prop in GetType().GetProperties()) {
            if (!prop.CanRead || !prop.CanWrite) {
                continue;
            }

            prop.SetValue(this, prop.GetValue(serverSettings, null), null);
        }
    }

    /// <summary>
    /// Get a copy of this instance of the server settings.
    /// </summary>
    /// <returns>A new instance of the server settings with the same values as this instance.</returns>
    public ServerSettings GetCopy() {
        var serverSettings = new ServerSettings();
        serverSettings.SetAllProperties(this);

        return serverSettings;
    }

    /// <inheritdoc />
    public bool Equals(ServerSettings other) {
        if (ReferenceEquals(null, other)) {
            return false;
        }
    
        if (ReferenceEquals(this, other)) {
            return true;
        }
    
        foreach (var prop in GetType().GetProperties()) {
            if (!prop.CanRead) {
                continue;
            }
    
            if (prop.GetValue(this) != prop.GetValue(other)) {
                return false;
            }
        }
    
        return true;
    }
    
    /// <inheritdoc />
    public override bool Equals(object obj) {
        if (ReferenceEquals(null, obj)) {
            return false;
        }
    
        if (ReferenceEquals(this, obj)) {
            return true;
        }
    
        if (obj.GetType() != GetType()) {
            return false;
        }
    
        return Equals((ServerSettings) obj);
    }
    
    /// <inheritdoc />
    public override int GetHashCode() {
        unchecked {
            var hashCode = 0;
            var first = true;
            foreach (var prop in GetType().GetProperties()) {
                if (!prop.CanRead) {
                    continue;
                }
                
                var propHashCode = prop.GetValue(this).GetHashCode();
    
                if (first) {
                    hashCode = propHashCode;
                    first = false;
                    continue;
                }
    
                hashCode = (hashCode * 397) ^ propHashCode;
            }
    
            return hashCode;
        }
    }
    
    /// <summary>
    /// Indicates whether one <see cref="ServerSettings"/> is equal to another <see cref="ServerSettings"/>.
    /// </summary>
    /// <param name="left">The first <see cref="ServerSettings"/> to compare.</param>
    /// <param name="right">The second <see cref="ServerSettings"/> to compare.</param>
    /// <returns>true if <paramref name="left"/> is equal to <paramref name="right"/>; false otherwise.</returns>
    public static bool operator ==(ServerSettings left, ServerSettings right) {
        return Equals(left, right);
    }
    
    /// <summary>
    /// Indicates whether one <see cref="ServerSettings"/> is not equal to another <see cref="ServerSettings"/>.
    /// </summary>
    /// <param name="left">The first <see cref="ServerSettings"/> to compare.</param>
    /// <param name="right">The second <see cref="ServerSettings"/> to compare.</param>
    /// <returns>true if <paramref name="left"/> is not equal to <paramref name="right"/>; false otherwise.</returns>
    public static bool operator !=(ServerSettings left, ServerSettings right) {
        return !Equals(left, right);
    }
}
