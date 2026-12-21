// Adapted from SSMP a6602afa, Extremelyd1, LGPL-2.1-or-later. See THIRD_PARTY.md.
#nullable enable
using System;

namespace Hkmp.Networking.Transport;

internal interface IEncryptedTransport {
    event Action<byte[], int>? DataReceivedEvent;
    void Connect(string address, int port);
    void Send(byte[] buffer, int offset, int length);
    bool RequiresReliability { get; }
    bool RequiresSequencing { get; }
    int MaxPacketSize { get; }
    void Disconnect();
}
