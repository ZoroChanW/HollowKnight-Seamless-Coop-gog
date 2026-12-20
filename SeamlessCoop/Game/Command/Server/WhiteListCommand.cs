using System;
using Hkmp.Api.Command.Server;
using Hkmp.Game.Server;
using Hkmp.Game.Server.Auth;
using Hkmp.Util;

namespace Hkmp.Game.Command.Server;

/// <summary>
/// Command for managing the white-list.
/// </summary>
internal class WhiteListCommand : IServerCommand {
    /// <inheritdoc />
    public string Trigger => "/whitelist";

    /// <inheritdoc />
    public string[] Aliases => Array.Empty<string>();

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The white-list instance.
    /// </summary>
    private readonly WhiteList _whiteList;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    public WhiteListCommand(WhiteList whiteList, ServerManager serverManager) {
        _whiteList = whiteList;
        _serverManager = serverManager;
    }

    /// <inheritdoc />
    public void Execute(ICommandSender commandSender, string[] args) {
        if (args.Length < 2) {
            SendUsage(commandSender);
            return;
        }

        var action = args[1].ToLower();

        if (action == "on") {
            if (_whiteList.IsEnabled) {
                commandSender.SendMessage(SystemText.Wire("alreadyWhite"));
                return;
            }

            _whiteList.IsEnabled = true;
            commandSender.SendMessage(SystemText.Wire("whiteOn"));
        } else if (action == "off") {
            if (!_whiteList.IsEnabled) {
                commandSender.SendMessage(SystemText.Wire("alreadyOff"));
                return;
            }

            _whiteList.IsEnabled = false;
            commandSender.SendMessage(SystemText.Wire("whiteOff"));
        } else if (action == "add" || action == "remove") {
            if (args.Length < 3) {
                commandSender.SendMessage(SystemText.Wire("editWhite", Trigger));
                return;
            }

            // Store whether the action is to add or whether to remove
            var addAction = action == "add";

            var identifier = args[2];
            if (AuthUtil.IsValidAuthKey(identifier)) {
                if (addAction) {
                    _whiteList.Add(identifier);
                    commandSender.SendMessage(SystemText.Wire("addWhite"));
                } else {
                    _whiteList.Remove(identifier);
                    commandSender.SendMessage(SystemText.Wire("removeWhite"));
                }
            } else {
                // Since the given argument was not a valid auth key, we try player names instead
                if (!CommandUtil.TryGetPlayerByName(_serverManager.Players, identifier, out var player)) {
                    if (addAction) {
                        _whiteList.AddPreList(identifier);
                        commandSender.SendMessage(
                            SystemText.Wire("preAdd", identifier));
                    } else {
                        _whiteList.RemovePreList(identifier);
                        commandSender.SendMessage(
                            SystemText.Wire("preRemove", identifier));
                    }

                    return;
                }

                var playerData = (ServerPlayerData) player;

                if (addAction) {
                    _whiteList.Add(playerData.AuthKey);
                    commandSender.SendMessage(
                        SystemText.Wire("addWhitePlayer", player.Username));
                } else {
                    _whiteList.Remove(playerData.AuthKey);
                    commandSender.SendMessage(
                        SystemText.Wire("removeWhitePlayer", player.Username));
                }
            }
        } else if (action == "prelist") {
            commandSender.SendMessage(SystemText.Wire("preList", _whiteList.GetPreListed()));
        } else if (action == "clear") {
            if (args.Length < 3) {
                _whiteList.Clear();
                commandSender.SendMessage(SystemText.Wire("clearWhite"));
                return;
            }

            if (args[2] == "prelist") {
                _whiteList.ClearPreList();
                commandSender.SendMessage(SystemText.Wire("clearPre"));
            } else {
                commandSender.SendMessage(SystemText.Wire("clearUsage", Trigger));
            }
        } else {
            SendUsage(commandSender);
        }
    }

    /// <summary>
    /// Send the general command usage to the given command sender.
    /// </summary>
    /// <param name="commandSender">The command sender to send to.</param>
    private void SendUsage(ICommandSender commandSender) {
        commandSender.SendMessage(SystemText.Wire("whiteUsage", Trigger));
    }
}
