// Adapted from HKMultiplayerMOD Game/World/AbsentEssence.cs (Yesid Robayo, MIT).
// Use the actual native Get and the member receipt instead of inferring a grant from location.
using System;
using System.Collections.Generic;
using Hkmp.Logging;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using HutongGames.PlayMaker.Actions;

namespace Hkmp.Game.Client.Save;

internal sealed class AbsentEssence {
    private readonly NetClient _net;
    private readonly ulong _login;
    private uint _sequence;
    private byte _issued;
    private byte _applied;
    private byte _sent;
    private int _balance;
    private byte _reservedWakes;
    private byte _sentWakes;

    internal static AbsentEssence Load(NetClient net, ulong login, Dictionary<ushort, byte[]> save) {
        if (login == 0 || !save.ContainsKey(WarriorEssence.ReceiptIndex)) return null;
        var index = SaveDataMapping.Instance.PlayerDataIndices[WarriorEssence.Balance];
        var balance = save.TryGetValue(index, out var value) ? BitConverter.ToInt32(value, 0) : 0;
        // A native host image can be newer than the last committed member receipt.
        PlayerData.instance.dreamOrbs = balance;
        var wakes = DreamWake.Claims(save);
        foreach (var wake in DreamWake.Both) PlayerData.instance.SetBoolInternal(wake.Claim, (wakes & wake.Bit) != 0);
        return new AbsentEssence(net, login, WarriorEssence.Receipt(save), balance) { _sentWakes = wakes };
    }

    private AbsentEssence(NetClient net, ulong login, int receipt, int balance) {
        _net = net;
        _login = login;
        _issued = (byte)receipt;
        _reservedWakes = (byte)(receipt >> 16);
        _applied = _sent = (byte)(receipt >> 8);
        _balance = balance;
    }

    internal void Receive(byte[] receipt) {
        if (receipt.Length != sizeof(int)) return;
        _issued |= receipt[0];
        _reservedWakes |= receipt[2];
    }

    internal void OnNativeGet(On.HutongGames.PlayMaker.Actions.PlayerDataIntAdd.orig_OnEnter orig,
        PlayerDataIntAdd action) {
        if (action.intName?.Value != WarriorEssence.Balance || action.State?.Name != "Get" ||
            action.Fsm.Name != "Conversation Control" || action.Owner.name != "Ghost Warrior NPC") {
            orig(action);
            return;
        }

        var field = action.Fsm.Variables.GetFsmString("PD Int Name").Value;
        if (!WarriorEssence.Warriors.TryGetValue(field, out var warrior) ||
            !Array.Exists(warrior.Scenes, scene => scene == action.Owner.scene.name) ||
            action.amount.Value != warrior.Amount) {
            orig(action);
            return;
        }
        if ((_applied & warrior.Bit) != 0 || PlayerData.instance.GetInt(field) != 1 ||
            !action.Owner.activeInHierarchy || !SaveManager.CanSettleReward()) {
            action.Finish();
            return;
        }
        _applied |= warrior.Bit;
        orig(action);
    }

    internal void OnCollected(SetPlayerDataInt action) {
        var field = action.intName.Value;
        if (action.value.Value != WarriorEssence.Absorbed || action.State?.Name != "Collected" ||
            action.Fsm.Name != "Conversation Control" || action.Owner.name != "Ghost Warrior NPC" ||
            !WarriorEssence.Warriors.ContainsKey(field)) return;
        // The absorber may be a guest in the simulator's room.
        _net.UpdateManager.SetSaveUpdate(SaveDataMapping.Instance.PlayerDataIndices[field],
            BitConverter.GetBytes(WarriorEssence.Absorbed));
    }

    private byte SettleWakes(PlayerData pd) {
        var paid = _sentWakes;
        foreach (var wake in DreamWake.Both) {
            if ((paid & wake.Bit) != 0) continue;
            if (!pd.GetBoolInternal(wake.Claim)) {
                // Let the native Get Up listener run first. A rejoining
                // participant can instead settle safely at their checkpoint.
                if ((_reservedWakes & wake.Bit) == 0 || !HeroController.instance.acceptingInput ||
                    HeroController.instance.controlReqlinquished || SceneUtil.GetCurrentSceneName() == wake.Battle) continue;
                pd.SetBoolInternal(wake.Claim, true);
                global::GameManager.instance.IntAdd(WarriorEssence.Balance, DreamWake.Amount);
                Logger.Info($"[T54] personal wake +{DreamWake.Amount} source={wake.Claim}");
            }
            paid |= wake.Bit;
        }
        return paid;
    }

    internal void Settle(PlayerData pd) {
        if ((_issued & ~_applied) != 0) {
            foreach (var warrior in WarriorEssence.Warriors.Values) {
                if ((_issued & ~_applied & warrior.Bit) == 0) continue;
                global::GameManager.instance.IntAdd(WarriorEssence.Balance, warrior.Amount);
                _applied |= warrior.Bit;
                Logger.Info($"[T54] personal Essence +{warrior.Amount} claimed={_applied}");
            }
        }
        // Do not persist a native Get ahead of its world commit. Retrying after
        // disconnect restores both the personal total and claims from the same save.
        var wakes = SettleWakes(pd);
        if ((_applied & ~_issued) != 0 || _sent == _applied && _balance == pd.dreamOrbs && _sentWakes == wakes) return;
        _sentWakes = wakes;
        _sent = _applied;
        _balance = pd.dreamOrbs;
        var update = new EssenceUpdate(_login, ++_sequence, _balance, _applied) { Wakes = wakes };
        _net.UpdateManager.SetSaveUpdate(WarriorEssence.ReceiptIndex, update.Bytes());
    }
}
