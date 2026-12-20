using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking.Packet.Connection;

/// <summary>
/// Packet that contains connection information for server to client communication.
/// </summary>
internal class ClientConnectionPacket : BasePacket<ClientConnectionPacketId> {
    internal SessionPopulation TakePopulation() {
        if (!NormalPacketData.TryGetValue(ClientConnectionPacketId.HealthScalingV1, out var population)) return null;
        NormalPacketData.Remove(ClientConnectionPacketId.HealthScalingV1);
        return (SessionPopulation)population;
    }

    internal bool TakeTargetingCapability() => NormalPacketData.Remove(ClientConnectionPacketId.BossTargetingV1);
    internal bool TakeVictoryCapability() => NormalPacketData.Remove(ClientConnectionPacketId.VictoryRevivalV1);
    internal bool TakeAdmissionCapability() => NormalPacketData.Remove(ClientConnectionPacketId.HornetAdmissionV1);
    internal bool TakeFlightCapability() => NormalPacketData.Remove(ClientConnectionPacketId.DetachedFlightV1);
    internal bool TakeRetryCapability() => NormalPacketData.Remove(ClientConnectionPacketId.BossRetryV1);
    internal bool TakeBossCapability() => NormalPacketData.Remove(ClientConnectionPacketId.BossParticipantsV1);

    /// <inheritdoc />
    protected override IPacketData InstantiatePacketDataFromId(ClientConnectionPacketId packetId) {
        switch (packetId) {
            case ClientConnectionPacketId.HealthScalingV1:
                return new SessionPopulation();
            case ClientConnectionPacketId.ServerInfo:
                return new ServerInfo();
            default:
                return new EmptyData();
        }
    }
}
