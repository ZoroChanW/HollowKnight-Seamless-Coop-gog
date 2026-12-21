// Adapted from SSMP a6602afa, Extremelyd1, LGPL-2.1-or-later. See THIRD_PARTY.md.
#nullable enable
using System;
using System.Net;

namespace Hkmp.Networking.Transport;

internal interface IEncryptedTransportClient {
    string ToDisplayString();
    string GetUniqueIdentifier();
    IPEndPoint? EndPoint { get; }
    bool RequiresReliability { get; }
    bool RequiresSequencing { get; }
    event Action<byte[], int>? DataReceivedEvent;
    void Send(byte[] buffer, int offset, int length);
}
