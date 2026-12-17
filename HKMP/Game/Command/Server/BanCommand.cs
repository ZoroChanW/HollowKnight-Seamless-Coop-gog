using System.Linq;
using System.Net;
using Hkmp.Api.Command.Server;
using Hkmp.Game.Server;
using Hkmp.Game.Server.Auth;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;

namespace Hkmp.Game.Command.Server;

/// <summary>
/// Command for banning users.
/// </summary>
internal class BanCommand : IServerCommand {
    /// <inheritdoc />
    public string Trigger => "/ban";

    /// <inheritdoc />
    public string[] Aliases => new[] { "/unban", "/banip", "/unbanip" };

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The ban list instance.
    /// </summary>
    private readonly BanList _banList;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    public BanCommand(BanList banList, ServerManager serverManager) {
        _banList = banList;
        _serverManager = serverManager;
    }

    /// <inheritdoc />
    public void Execute(ICommandSender commandSender, string[] args) {
        var ipBan = args[0].Contains("ip");
        var unban = args[0].Contains("unban");

        if (args.Length < 2) {
            SendUsage(commandSender, ipBan, unban);
            return;
        }

        var identifier = args[1];
        IPAddress address;

        if (unban) {
            if (ipBan) {
                if (!IPAddress.TryParse(identifier, out address)) {
                    commandSender.SendMessage(SystemText.Wire("badIp"));
                    return;
                }

                _banList.RemoveIp(address.ToString());
                commandSender.SendMessage(SystemText.Wire("allowIp", identifier));
            } else {
                if (!AuthUtil.IsValidAuthKey(identifier)) {
                    commandSender.SendMessage(SystemText.Wire("badKey"));
                    return;
                }

                _banList.Remove(identifier);
                commandSender.SendMessage(SystemText.Wire("unbanKey"));
            }

            return;
        }

        // If the command is not an unban, we check whether the second argument is a special argument
        if (identifier == "clear") {
            if (ipBan) {
                _banList.ClearIps();
                commandSender.SendMessage(SystemText.Wire("clearIps"));
            } else {
                _banList.Clear();
                commandSender.SendMessage(SystemText.Wire("clearKeys"));
            }

            return;
        }

        // To make sure we can still (ip) ban a player that has the name "clear",
        // we add an intermediate argument
        if (identifier == "add") {
            if (args.Length < 3) {
                SendUsage(commandSender, ipBan, false, true);
                return;
            }

            identifier = args[2];
        }

        // Cast each element in the collection of players to ServerPlayerData
        var players = _serverManager.Players.Select(p => (ServerPlayerData) p).ToList();

        // Check if the identifier argument is an authentication key, which by definition means that it can't
        // be a player name or IP address
        if (AuthUtil.IsValidAuthKey(identifier)) {
            var foundPlayerWithAuthKey = CommandUtil.TryGetPlayerByAuthKey(
                players,
                identifier,
                out var playerWithAuthKey
            );

            // First check if this is not an IP ban, because then we simply add the auth key to the ban list
            if (!ipBan) {
                _banList.Add(identifier);
                commandSender.SendMessage(SystemText.Wire("banKey"));

                if (foundPlayerWithAuthKey) {
                    DisconnectPlayer(playerWithAuthKey);
                }

                return;
            }

            // If it is an IP ban, we can only issue it if a player with that auth key is online
            if (!foundPlayerWithAuthKey) {
                commandSender.SendMessage(SystemText.Wire("noKey"));
                return;
            }

            _banList.AddIp(playerWithAuthKey.IpAddressString);
            commandSender.SendMessage(SystemText.Wire("banIp", playerWithAuthKey.IpAddressString));

            DisconnectPlayer(playerWithAuthKey);

            return;
        }

        // Now we check whether the argument supplied is the username of a player
        if (CommandUtil.TryGetPlayerByName(_serverManager.Players, identifier, out var player)) {
            var playerData = (ServerPlayerData) player;

            // Based on whether it is an IP ban or not, add it to the correct ban list and inform the
            // command sender of the behaviour
            if (ipBan) {
                _banList.AddIp(playerData.IpAddressString);
                commandSender.SendMessage(SystemText.Wire("banPlayerIp", playerData.Username));
            } else {
                _banList.Add(playerData.AuthKey);
                commandSender.SendMessage(SystemText.Wire("banPlayer", playerData.Username));
            }

            DisconnectPlayer(playerData);

            return;
        }

        // If it is not an IP ban, we have not found the user that was targeted by the identifier
        if (!ipBan) {
            commandSender.SendMessage(SystemText.Wire("noMember", identifier));
            return;
        }

        // Now we can check whether the argument was an IP address
        if (!IPAddress.TryParse(identifier, out address)) {
            commandSender.SendMessage(SystemText.Wire("noPeer", identifier));
            return;
        }

        _banList.AddIp(address.ToString());
        commandSender.SendMessage(SystemText.Wire("banIp", identifier));

        // If a player with the given IP is connected, disconnect them
        if (CommandUtil.TryGetPlayerByIpAddress(players, address.ToString(), out var playerWithIp)) {
            DisconnectPlayer(playerWithIp);
        }
    }

    /// <summary>
    /// Disconnect the player with the given player data.
    /// </summary>
    /// <param name="playerData">The player data for the player to disconnect.</param>
    private void DisconnectPlayer(ServerPlayerData playerData) => _serverManager.InternalDisconnectPlayer(
        playerData.Id,
        DisconnectReason.Banned
    );

    /// <summary>
    /// Sends the command usage to the given command sender.
    /// </summary>
    /// <param name="commandSender">The command sender to send to.</param>
    /// <param name="ipBan">Whether the command was for an IP ban.</param>
    /// <param name="unban">Whether the command was for an unban.</param>
    /// <param name="addArgument">Whether the 'add' argument was supplied.</param>
    private void SendUsage(ICommandSender commandSender, bool ipBan, bool unban, bool addArgument = false) {
        if (ipBan) {
            if (unban) {
                commandSender.SendMessage(SystemText.Wire("unbanIpUsage", Aliases[2]));
            } else {
                commandSender.SendMessage(
                    SystemText.Wire("banIpUsage", Aliases[1], (addArgument ? "add" : "")));
            }
        } else {
            if (unban) {
                commandSender.SendMessage(SystemText.Wire("unbanUsage", Aliases[0]));
            } else {
                commandSender.SendMessage(SystemText.Wire("banUsage", Trigger, (addArgument ? "add" : "")));
            }
        }
    }
}
