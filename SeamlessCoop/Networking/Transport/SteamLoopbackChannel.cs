// Adapted from SSMP a6602afa, Extremelyd1, LGPL-2.1-or-later. See THIRD_PARTY.md.
#nullable enable
using System;
using Hkmp.Logging;

namespace Hkmp.Networking.Transport;

internal class SteamLoopbackChannel {
    private static readonly object Lock = new();
    private static SteamLoopbackChannel? _instance;
    private SteamEncryptedTransportServer? _server;
    private SteamEncryptedTransport? _client;

    private SteamLoopbackChannel() {
    }

    public static SteamLoopbackChannel GetOrCreate() {
        lock (Lock) {
            return _instance ??= new SteamLoopbackChannel();
        }
    }

    public static void ReleaseIfEmpty() {
        lock (Lock) {
            if (_instance?._server == null && _instance?._client == null) {
                _instance = null;
            }
        }
    }

    public void RegisterServer(SteamEncryptedTransportServer server) {
        lock (Lock) {
            _server = server;
        }
    }

    public void UnregisterServer() {
        lock (Lock) {
            _server = null;
        }
    }

    public void RegisterClient(SteamEncryptedTransport client) {
        lock (Lock) {
            _client = client;
        }
    }

    public void UnregisterClient() {
        lock (Lock) {
            _client = null;
        }
    }

    public void SendToServer(byte[] data, int offset, int length) {
        SteamEncryptedTransportServer? srv;
        lock (Lock) {
            srv = _server;
        }
        if (srv == null) {
            Logger.Debug("Steam Loopback: Server not registered, dropping packet");
            return;
        }
        var copy = new byte[length];
        try {
            Array.Copy(data, offset, copy, 0, length);
            srv.ReceiveLoopbackPacket(copy, length);
        } catch (Exception e) {
            Logger.Error($"Steam Loopback: Error sending to server: {e}");
        }
    }

    public void SendToClient(byte[] data, int offset, int length) {
        SteamEncryptedTransport? client;
        lock (Lock) {
            client = _client;
        }
        if (client == null) {
            Logger.Debug("Steam Loopback: Client not registered, dropping packet");
            return;
        }
        var copy = new byte[length];
        try {
            Array.Copy(data, offset, copy, 0, length);
            client.ReceiveLoopbackPacket(copy, length);
        } catch (Exception e) {
            Logger.Error($"Steam Loopback: Error sending to client: {e}");
        }
    }
}
