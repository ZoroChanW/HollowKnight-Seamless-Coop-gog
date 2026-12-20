using System.Collections.Generic;
using Hkmp.Game.Client.Save;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking.Packet.Update;

/// <summary>
/// Specialization of the update packet for client to server communication.
/// </summary>
internal class ServerUpdatePacket : UpdatePacket<ServerUpdatePacketId> {
    // These two personal remainders legitimately fall to zero on assembly. Compare
    // their source frames, never the values. Receipts, spend events and additive
    // updates in the very same packet must still reach the ordinary dispatcher.
    internal sealed class FragmentOrder {
        private long _heart = long.MinValue;
        private long _vessel = long.MinValue;

        internal void Apply(ServerUpdatePacket packet, long receivedThrough) {
            Filter(packet.NormalPacketData, Position(packet.Sequence, receivedThrough));
            foreach (var prior in packet.ResendPacketData) {
                Filter(prior.Value, Position(prior.Key, receivedThrough));
            }
        }

        private static long Position(ushort origin, long through) =>
            through + unchecked((short) (origin - through));

        private void Filter(Dictionary<ServerUpdatePacketId, IPacketData> data, long position) {
            if (!data.TryGetValue(ServerUpdatePacketId.SaveUpdate, out var field)) return;
            var values = ((RawPacketDataCollection) field).DataInstances;
            var ids = SaveDataMapping.Instance.PlayerDataIndices;
            var heart = ids["heartPieces"];
            var vessel = ids["vesselFragments"];
            for (var i = values.Count - 1; i >= 0; --i) {
                var item = (SaveUpdate) values[i];
                if (item.SaveDataIndex != heart && item.SaveDataIndex != vessel) continue;
                ref var latest = ref (item.SaveDataIndex == heart ? ref _heart : ref _vessel);
                if (position < latest || item.Value.Length != sizeof(int)) values.RemoveAt(i);
                else latest = position;
            }
        }
    }

    /// <inheritdoc />
    protected override IPacketData InstantiatePacketDataFromId(ServerUpdatePacketId packetId) {
        switch (packetId) {
            case ServerUpdatePacketId.Slice:
                return new SliceData();
            case ServerUpdatePacketId.SliceAck:
                return new SliceAckData();
            case ServerUpdatePacketId.PlayerUpdate:
                return new PlayerUpdate();
            case ServerUpdatePacketId.PlayerMapUpdate:
                return new PlayerMapUpdate();
            case ServerUpdatePacketId.EntitySpawn:
                return new PacketDataCollection<EntitySpawn>();
            case ServerUpdatePacketId.EntityUpdate:
                return new PacketDataCollection<EntityUpdate>();
            case ServerUpdatePacketId.ReliableEntityUpdate:
                return new PacketDataCollection<ReliableEntityUpdate>();
            case ServerUpdatePacketId.RoomCommand:
                return new PacketDataCollection<RoomCommand>();
            case ServerUpdatePacketId.PlayerEnterScene:
                return new ServerPlayerEnterScene();
            case ServerUpdatePacketId.PlayerLeaveScene:
                return new ServerPlayerLeaveScene();
            case ServerUpdatePacketId.ChatMessage:
                return new ChatMessage();
            case ServerUpdatePacketId.SaveUpdate:
                return new PacketDataCollection<SaveUpdate>();
            case ServerUpdatePacketId.ServerSettings:
                return new ServerSettingsUpdate();
            case ServerUpdatePacketId.PlayerSetting:
                return new ServerPlayerSettingUpdate();
            default:
                return new EmptyData();
        }
    }
}
