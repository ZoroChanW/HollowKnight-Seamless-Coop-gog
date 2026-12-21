// Adapted from SSMP a6602afa, Extremelyd1, LGPL-2.1-or-later. See THIRD_PARTY.md.
#nullable enable
using System;

namespace Hkmp.Networking.Transport;

internal interface IEncryptedTransportServer {
    event Action<IEncryptedTransportClient>? ClientConnectedEvent;
    void Start(int port);
    void Stop();
    void DisconnectClient(IEncryptedTransportClient client);
}
