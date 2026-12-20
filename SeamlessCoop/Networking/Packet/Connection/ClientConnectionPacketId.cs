namespace Hkmp.Networking.Packet.Connection;

/// <summary>
/// Enumeration of packet IDs for connection packet for server to client communication.
/// </summary>
internal enum ClientConnectionPacketId {
    /// <summary>
    /// Information about the server meant for the client detailing whether the connection was accepted.
    /// </summary>
    ServerInfo = 0,
    BossParticipantsV1 = 1,
    BossRetryV1 = 2,
    BossTargetingV1 = 3,
    HealthScalingV1 = 4,
    VictoryRevivalV1 = 5,
    HornetAdmissionV1 = 6,
    DetachedFlightV1 = 7,
}
