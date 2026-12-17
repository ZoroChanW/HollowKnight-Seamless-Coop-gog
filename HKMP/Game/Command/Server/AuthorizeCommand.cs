using Hkmp.Api.Command.Server;
using Hkmp.Game.Server;
using Hkmp.Game.Server.Auth;
using Hkmp.Util;

namespace Hkmp.Game.Command.Server;

/// <summary>
/// Command for managing authorization of users.
/// </summary>
internal class AuthorizeCommand : IServerCommand {
    /// <inheritdoc />
    public string Trigger => "/auth";

    /// <inheritdoc />
    public string[] Aliases => new[] { "/deauth", "/authorize", "/deauthorize" };

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The authorized list instance.
    /// </summary>
    private readonly AuthKeyList _authorizedList;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    public AuthorizeCommand(AuthKeyList authorizedList, ServerManager serverManager) {
        _authorizedList = authorizedList;
        _serverManager = serverManager;
    }

    /// <inheritdoc />
    public void Execute(ICommandSender commandSender, string[] args) {
        if (args.Length < 2) {
            SendUsage(commandSender);
            return;
        }

        // Store whether the action is to authorize or whether to de-authorize
        var authAction = !args[0].Contains("deauth");
        var identifier = args[1];

        if (AuthUtil.IsValidAuthKey(identifier)) {
            if (authAction) {
                _authorizedList.Add(identifier);
                commandSender.SendMessage(SystemText.Wire("authorized"));
            } else {
                _authorizedList.Remove(identifier);
                commandSender.SendMessage(SystemText.Wire("unauthorized"));
            }
        } else {
            // Since the given argument was not a valid auth key, we try player names instead
            if (!CommandUtil.TryGetPlayerByName(_serverManager.Players, identifier, out var player)) {
                commandSender.SendMessage(SystemText.Wire("unknownName", identifier));
                return;
            }

            var playerData = (ServerPlayerData) player;

            if (authAction) {
                _authorizedList.Add(playerData.AuthKey);
                commandSender.SendMessage(SystemText.Wire("playerAuthorized", player.Username));
            } else {
                _authorizedList.Remove(playerData.AuthKey);
                commandSender.SendMessage(SystemText.Wire("playerUnauthorized", player.Username));
            }
        }
    }

    /// <summary>
    /// Sends the command usage to the given command sender.
    /// </summary>
    /// <param name="commandSender">The command sender to send to.</param>
    private void SendUsage(ICommandSender commandSender) {
        commandSender.SendMessage(SystemText.Wire("authUsage", Trigger, Aliases[0]));
    }
}
