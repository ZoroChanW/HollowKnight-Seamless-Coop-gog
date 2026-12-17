namespace Hkmp.Networking.Packet.Connection;

/// <summary>
/// Enumeration of packet IDs for the connection packet for client to server communication.
/// </summary>
internal enum ServerConnectionPacketId {
    /// <summary>
    /// Information about the client that the server can use to determine whether to accept the connection.
    /// </summary>
    ClientInfo = 0,
    BossParticipantsV1 = 1,
    BossRetryV1 = 2,
    BossTargetingV1 = 3,
    HealthScalingV1 = 4,
    VictoryRevivalV1 = 5,
    HornetAdmissionV1 = 6,
    DetachedFlightV1 = 7,
}
