using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking.Packet.Connection;

/// <summary>
/// Packet that contains connection information for client to server communication.
/// </summary>
internal class ServerConnectionPacket : BasePacket<ServerConnectionPacketId> {
    internal bool TakeScalingCapability() => NormalPacketData.Remove(ServerConnectionPacketId.HealthScalingV1);
    internal bool TakeTargetingCapability() => NormalPacketData.Remove(ServerConnectionPacketId.BossTargetingV1);
    internal bool TakeVictoryCapability() => NormalPacketData.Remove(ServerConnectionPacketId.VictoryRevivalV1);
    internal bool TakeAdmissionCapability() => NormalPacketData.Remove(ServerConnectionPacketId.HornetAdmissionV1);
    internal bool TakeFlightCapability() => NormalPacketData.Remove(ServerConnectionPacketId.DetachedFlightV1);
    internal bool TakeRetryCapability() => NormalPacketData.Remove(ServerConnectionPacketId.BossRetryV1);
    internal bool TakeBossCapability() => NormalPacketData.Remove(ServerConnectionPacketId.BossParticipantsV1);

    /// <inheritdoc />
    protected override IPacketData InstantiatePacketDataFromId(ServerConnectionPacketId packetId) {
        switch (packetId) {
            case ServerConnectionPacketId.ClientInfo:
                return new ClientInfo();
            default:
                return new EmptyData();
        }
    }
}
