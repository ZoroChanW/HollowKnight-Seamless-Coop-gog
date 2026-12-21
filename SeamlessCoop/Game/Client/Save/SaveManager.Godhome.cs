using System;
using System.Collections.Generic;
using Hkmp.Game.Server.Save;
using Hkmp.Networking.Packet.Data;
using Hkmp.Serialization;
using Hkmp.Util;

namespace Hkmp.Game.Client.Save;

internal partial class SaveManager {
    // Restore only the host's native records, never anonymous world medals.
    // Merge the legacy member even when the native image is a frame behind.
    internal static void IncludeLegacyGodhome(PlayerData pd, Dictionary<ushort, byte[]> world,
        Dictionary<ushort, byte[]> owner) {
        var ids = SaveDataMapping.PlayerDataIndices;
        foreach (var field in SaveDataMapping.BossSequenceDoorCompletionVariables) {
            var door = ServerSaveData.ReadDoor(owner, field);
            var native = (BossSequenceDoorCompletion) pd.GetVariableInternal<BossSequenceDoor.Completion>(field);
            door.IncludeWorld(native);
            var shared = ServerSaveData.ReadDoor(world, field);
            native.NoHits &= !shared.NoHits;
            door.IncludePersonal(native);
            owner[ids[field]] = EncodeUtil.EncodeSaveDataValue(door);
        }
        foreach (var field in SaveDataMapping.BossStatueCompletionVariables) {
            var index = ids[field];
            var native = pd.GetVariableInternal<BossStatue.Completion>(field);
            // A trophy visible in the old shared image alone has no owner.
            if (world.TryGetValue(index, out var old)) {
                var shared = (BossStatue.Completion) DecodeSaveDataValue(field, old);
                native.completedTier1 &= !shared.completedTier1;
                native.completedTier2 &= !shared.completedTier2;
                native.completedTier3 &= !shared.completedTier3;
            }
            if (owner.TryGetValue(index, out var raw))
                native = MergeStatue(native, (BossStatue.Completion) DecodeSaveDataValue(field, raw));
            owner[index] = EncodeSaveDataValue(native);
        }
        foreach (var field in SaveDataMapping.GodhomeUnlocks)
            if (pd.GetBoolInternal(field)) world[ids[field]] = [1];
    }

    internal static void RestoreHostStatues(Dictionary<ushort, byte[]> owner) {
        foreach (var field in SaveDataMapping.BossStatueCompletionVariables) {
            // A sparse member record has no receipt. A local image can be a
            // frame ahead after a failed transition or interrupted save.
            var statue = owner.TryGetValue(SaveDataMapping.PlayerDataIndices[field], out var raw)
                ? (BossStatue.Completion) DecodeSaveDataValue(field, raw)
                : WithMedals(PlayerData.instance.GetVariableInternal<BossStatue.Completion>(field), default);
            PlayerData.instance.SetVariableInternal(field, statue);
        }
    }

    private static BossStatue.Completion WithMedals(BossStatue.Completion statue, BossStatue.Completion committed) {
        statue.completedTier1 = committed.completedTier1;
        statue.completedTier2 = committed.completedTier2;
        statue.completedTier3 = committed.completedTier3;
        return statue;
    }

    // BossDoorLockUI mutates its list in place. Snapshot it only on change.
    private static BossSequenceDoor.Completion DoorSnapshot(BossSequenceDoor.Completion door) =>
        (BossSequenceDoor.Completion) GetCompoundCopy(door);

    // The result can reach us before or after our FinishLastBossScene. Send
    // the native no-hit claim immediately, before a same-frame save/reload or
    // progress broadcast can absorb it into the compound delta baseline.
    private object RecordGodhome(Type type, string field, object value) {
        if (!_netClient.IsConnected || !_netClient.UpdateManager.BossRetry) return value;
        if (type == typeof(BossStatue.Completion) && value is BossStatue.Completion statue &&
            SaveDataMapping.BossStatueCompletionVariables.Contains(field)) {
            // Keep native selection and plaque presentation. Only the roster
            // receipt writes medals via SetVariableInternal, even on the host.
            return WithMedals(statue, PlayerData.instance.GetVariableInternal<BossStatue.Completion>(field));
        }
        if (type != typeof(BossSequenceDoor.Completion) || value is not BossSequenceDoor.Completion result ||
            !result.completed || !BossSequenceController.IsInSequence) return value;
        var tier = SaveDataMapping.BossSequenceDoorCompletionVariables.IndexOf(field) + 1;
        if (tier == 0) return value;
        var current = PlayerData.instance.GetVariableInternal<BossSequenceDoor.Completion>(field);
        if (BossSequenceController.WasCompleted && !BossSequenceController.KnightDamaged &&
            result.noHits && !current.noHits && Challenges.Attempt != 0)
            _netClient.UpdateManager.SetSaveUpdate(SaveUpdate.PantheonNoHit,
                [(byte) tier, ..BitConverter.GetBytes(Challenges.Attempt)]);
        // Only the server commits the door. The native result UI reads
        // PreviousCompletion, bindings and KnightDamaged independently.
        return current;
    }

    private BossSequenceDoor.Completion MergeDoor(string field, BossSequenceDoor.Completion update) {
        var current = PlayerData.instance.GetVariableInternal<BossSequenceDoor.Completion>(field);
        var merged = (BossSequenceDoorCompletion) update;
        var prior = (BossSequenceDoorCompletion) current;
        merged.IncludeWorld(prior);
        merged.IncludePersonal(prior);
        if (!current.completed && merged.Completed || !current.unlocked && merged.Unlocked ||
            !current.canUnlock && merged.CanUnlock || !current.noHits && merged.NoHits ||
            merged.CountBindings() != prior.CountBindings() || merged.AllBindings != current.allBindings)
            _saveChanges.QueueStoryPresentation(field);
        return (BossSequenceDoor.Completion) merged;
    }

    private static BossStatue.Completion MergeStatue(BossStatue.Completion current, BossStatue.Completion update) {
        current.hasBeenSeen |= update.hasBeenSeen;
        current.isUnlocked |= update.isUnlocked;
        current.seenTier3Unlock |= update.seenTier3Unlock;
        current.completedTier1 |= update.completedTier1;
        current.completedTier2 |= update.completedTier2;
        current.completedTier3 |= update.completedTier3;
        return current;
    }
}
