using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Game.Client.Save;
using Hkmp.Serialization;
using Hkmp.Util;

namespace Hkmp.Game.Server.Save;

internal partial class ServerSaveData {
    internal bool HasVoidHeart(string member) =>
        PlayerSaveData.TryGetValue(member, out var personal) &&
        personal.TryGetValue(SaveDataMapping.Instance.PlayerDataIndices["royalCharmState"], out var value) &&
        value.Length == sizeof(int) && BitConverter.ToInt32(value, 0) == 4;

    internal static BossSequenceDoorCompletion ReadDoor(Dictionary<ushort, byte[]> data, string field) {
        var index = SaveDataMapping.Instance.PlayerDataIndices[field];
        return data.TryGetValue(index, out var raw)
            ? (BossSequenceDoorCompletion) EncodeUtil.DecodeSaveDataValue(field, raw) : new();
    }

    internal int BindingCount() => SaveDataMapping.Instance.BossSequenceDoorCompletionVariables
        .Sum(field => ReadDoor(GlobalSaveData, field).CountBindings());

    internal bool CompletedThrough(int tier) => SaveDataMapping.Instance.BossSequenceDoorCompletionVariables
        .Take(tier).All(field => ReadDoor(GlobalSaveData, field).Completed);

    // Reconcile the original world fields and the later member-owned records
    // before any subscription. No inferred participant for anonymous trophies.
    internal void RestoreGodhome() {
        var map = SaveDataMapping.Instance;
        var ids = map.PlayerDataIndices;
        GlobalSaveData.Remove(map.PersistentBoolIndices[SaveDataMapping.SpaCocoon]);
        foreach (var field in map.BossStatueCompletionVariables) GlobalSaveData.Remove(ids[field]);
        foreach (var field in map.BossSequenceDoorCompletionVariables) {
            var index = ids[field];
            var shared = new BossSequenceDoorCompletion();
            shared.IncludeWorld(ReadDoor(GlobalSaveData, field));
            foreach (var member in PlayerSaveData.Values) {
                if (!member.ContainsKey(index)) continue;
                var old = ReadDoor(member, field);
                shared.IncludeWorld(old);
                var personal = new BossSequenceDoorCompletion();
                personal.IncludePersonal(old);
                member[index] = EncodeUtil.EncodeSaveDataValue(personal);
            }
            if (shared.Completed || shared.CanUnlock || shared.Unlocked || GlobalSaveData.ContainsKey(index))
                GlobalSaveData[index] = EncodeUtil.EncodeSaveDataValue(shared);
        }

        // The Atrium opens the door on approach. Eight marks alone never
        // substitute for that interaction or the Dream React in GG_Blue_Room.
        var door = ids["blueRoomDoorUnlocked"];
        var active = ids["blueRoomActivated"];
        var opened = IsSet(GlobalSaveData, door);
        var activated = IsSet(GlobalSaveData, active);
        foreach (var member in PlayerSaveData.Values) {
            opened |= IsSet(member, door);
            activated |= IsSet(member, active);
            member.Remove(door);
            member.Remove(active);
        }
        if (!opened && !activated) return;
        if (BindingCount() < 8) {
            GlobalSaveData[door] = [0];
            GlobalSaveData[active] = [0];
            return;
        }
        GlobalSaveData[door] = [1];
        if (activated) GlobalSaveData[active] = [1];
    }

    internal byte[] DoorFor(string field, Dictionary<ushort, byte[]> member) {
        var result = ReadDoor(GlobalSaveData, field);
        if (member != null) result.IncludePersonal(ReadDoor(member, field));
        return EncodeUtil.EncodeSaveDataValue(result);
    }

    internal void ProjectDoors(Dictionary<ushort, byte[]> snapshot, Dictionary<ushort, byte[]> member) {
        // Include empty doors too. A sparse campaign must overwrite any
        // uncommitted result left in the host's parallel native image.
        var map = SaveDataMapping.Instance;
        foreach (var field in map.BossSequenceDoorCompletionVariables)
            snapshot[map.PlayerDataIndices[field]] = DoorFor(field, member);
    }
}
