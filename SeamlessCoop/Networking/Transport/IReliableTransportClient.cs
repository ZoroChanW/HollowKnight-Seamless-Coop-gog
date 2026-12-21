// Adapted from SSMP a6602afa, Extremelyd1, LGPL-2.1-or-later. See THIRD_PARTY.md.
#nullable enable

namespace Hkmp.Networking.Transport;

internal interface IReliableTransportClient : IEncryptedTransportClient {
    void SendReliable(byte[] buffer, int offset, int length);
}
