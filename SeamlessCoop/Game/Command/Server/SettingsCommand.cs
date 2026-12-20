using System.Linq;
using System.Reflection;
using Hkmp.Api.Command;
using Hkmp.Api.Command.Server;
using Hkmp.Game.Server;
using Hkmp.Game.Settings;

namespace Hkmp.Game.Command.Server;

/// <summary>
/// Command for managing server settings.
/// </summary>
internal class SettingsCommand : IServerCommand {
    /// <inheritdoc />
    public string Trigger => "/set";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    /// <summary>
    /// The server settings.
    /// </summary>
    protected readonly ServerSettings ServerSettings;

    public SettingsCommand(ServerManager serverManager, ServerSettings serverSettings) {
        _serverManager = serverManager;
        ServerSettings = serverSettings;
    }

    /// <inheritdoc />
    public virtual void Execute(ICommandSender commandSender, string[] args) {
        if (args.Length < 2) {
            commandSender.SendMessage(SystemText.Wire("settingsUsage", Trigger));
            return;
        }

        var settingName = args[1].ToLower().Replace("_", "").Replace("-", "");

        var propertyInfos = Game.Settings.ServerSettings.EditableProperties();

        PropertyInfo settingProperty = null;
        foreach (var prop in propertyInfos) {
            // Check if the property name in lower case equals the argument
            if (prop.Name.ToLower().Equals(settingName)) {
                settingProperty = prop;
                break;
            }
            
            // Alternatively check for the alias attribute and all aliases
            var aliasAttribute = prop.GetCustomAttribute<SettingAliasAttribute>();
            if (aliasAttribute != null) {
                if (aliasAttribute.Aliases.Contains(settingName)) {
                    settingProperty = prop;
                    break;
                }
            }
        }

        if (settingProperty == null || !settingProperty.CanRead) {
            commandSender.SendMessage(SystemText.Wire("unknownSetting", settingName));
            return;
        }
        
        var propName = settingProperty.Name;

        if (args.Length < 3) {
            // The user only supplied the name of the setting, so we print its value
            var currentValue = settingProperty.GetValue(ServerSettings, null);

            commandSender.SendMessage(SystemText.Wire("settingValue", propName, currentValue));
            return;
        }

        if (_serverManager.ManagedCampaign &&
            (commandSender is not IPlayerCommandSender player || !_serverManager.IsLocalHost(player.Id))) {
            commandSender.SendMessage(SystemText.Wire("permission"));
            return;
        }

        var newValueString = args[2];

        if (!settingProperty.CanWrite) {
            commandSender.SendMessage(SystemText.Wire("readonly", propName));
            return;
        }

        object newValueObject;

        if (settingProperty.PropertyType == typeof(bool)) {
            if (!bool.TryParse(newValueString, out var newValueBool)) {
                commandSender.SendMessage(SystemText.Wire("boolValue"));
                return;
            }

            newValueObject = newValueBool;
        } else if (settingProperty.PropertyType == typeof(byte)) {
            if (!byte.TryParse(newValueString, out var newValueByte)) {
                commandSender.SendMessage(SystemText.Wire("byteValue"));
                return;
            }

            newValueObject = newValueByte;
        } else {
            commandSender.SendMessage(
                SystemText.Wire("settingType", propName));
            return;
        }

        if (settingProperty.GetValue(ServerSettings).Equals(newValueObject)) {
            commandSender.SendMessage(SystemText.Wire("sameSetting", propName, newValueObject));
            return;
        }

        settingProperty.SetValue(ServerSettings, newValueObject, null);

        commandSender.SendMessage(SystemText.Wire("newSetting", propName, newValueObject));

        _serverManager.OnUpdateServerSettings();
    }
}
