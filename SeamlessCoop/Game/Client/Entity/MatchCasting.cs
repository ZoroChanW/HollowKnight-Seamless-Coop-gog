using System;
using Hkmp.Networking.Packet.Data;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Actions = HutongGames.PlayMaker.Actions;
using Hooks = On.HutongGames.PlayMaker.Actions;

namespace Hkmp.Game.Client.Entity;

// Only the native Knight's Spell Control can spend match Soul. Keep PlayerData,
// reserve transfers, the real HUD, other heals and PvE Soul gains on their own paths.
internal static class MatchCasting {
    private static HeroController _caster;
    private static bool _playing, _draining, _spellPaid;
    internal static int Pending { get; private set; }

    internal static void Register() {
        Hooks.GetPlayerDataInt.OnEnter += Read;
        Hooks.SendMessage.DoSendMessage += Message;
        Hooks.CallMethodProper.DoMethodCall += Method;
        IL.HeroController.Update += Drain;
    }

    internal static void Deregister() {
        Tick(false);
        IL.HeroController.Update -= Drain;
        Hooks.CallMethodProper.DoMethodCall -= Method;
        Hooks.SendMessage.DoSendMessage -= Message;
        Hooks.GetPlayerDataInt.OnEnter -= Read;
    }

    internal static void Tick(bool playing) {
        _playing = playing;
        if (playing) {
            if (_caster && _caster.spellControl.ActiveStateName == "Inactive") _caster = null;
            return;
        }

        // Only unwind a spell that *started* here. Never convert a partially
        // channelled match heal into a real one on surrender or disconnect.
        if (_caster && _draining) _caster.StopMPDrain();
        if (_caster && _caster.spellControl && _caster.spellControl.ActiveStateName != "Inactive") {
            var s = _caster.cState;
            if (_caster.controlReqlinquished && !s.dead && !s.transitioning &&
                !s.hazardDeath && !s.hazardRespawning && !s.recoiling && !s.recoilFrozen) {
                // Cancel All alone leaves Shape of Unn's smaller HeroBox behind.
                // The native slug cancel restores the collider and returns control.
                var slug = _draining && PlayerData.instance.GetBool(nameof(PlayerData.equippedCharm_28));
                _caster.spellControl.SetState(slug ? "Focus Cancel 2" : "Cancel All");
            }
        }
        Pending = 0;
        _draining = false;
        _caster = null;
    }

    private static bool Owns(HutongGames.PlayMaker.Fsm fsm) =>
        _caster && _caster.spellControl && fsm == _caster.spellControl.Fsm;

    // Scoped store/Finish adapted from HKMultiplayerMOD ShadeSync.cs (a0dfef8,
    // MIT, Copyright (c) 2026 Yesid Robayo) via SharedShades.Stat. See THIRD_PARTY.md.
    // CanCast/CanFocus still decide input, movement, and all other preconditions.
    // Bind at their MP check, never at release: a real cast in progress when
    // the countdown expires must still use the real pool.
    private static void Read(Hooks.GetPlayerDataInt.orig_OnEnter orig, Actions.GetPlayerDataInt action) {
        // An eliminated Knight is hidden but the native Hatchling Spawn FSM
        // still runs. Let its affordability check take the normal wait path,
        // before it spends real Soul or creates a new companion.
        if (KnightCombat.Instance.Eliminated && action.Fsm.Name == "Hatchling Spawn" &&
            action.State.Name == "Can Hatch?" && action.intName.Value == nameof(PlayerData.MPCharge) &&
            HeroController.UnsafeInstance && action.Owner.transform.IsChildOf(HeroController.UnsafeInstance.transform)) {
            action.storeValue.Value = 0;
            action.Finish();
            return;
        }
        if (!_playing || action.Fsm.Name != "Spell Control") { orig(action); return; }
        var name = action.intName.Value;
        var state = action.State.Name;
        var match = KnightCombat.Instance;
        if (name == nameof(PlayerData.MPCharge) && state is "Can Cast?" or "Can Cast? QC" or "Can Focus?") {
            var hero = HeroController.UnsafeInstance;
            if (hero && hero.spellControl && action.Fsm == hero.spellControl.Fsm && match.Playing) {
                _caster = hero;
                _spellPaid = false;
            }
        }
        if (!Owns(action.Fsm)) { orig(action); return; }
        if (name == nameof(PlayerData.MPCharge)) {
            // Full HP? rechecks after the heal animation, including on the
            // Shape of Unn path. The HP comparison itself uses a cached value.
            var startingHeal = state is "Can Focus?" or "Full HP?" or "Full HP? 2";
            action.storeValue.Value = startingHeal && !match.CanHeal ? 0 : System.Math.Max(0, match.Soul - Pending);
        } else if (name == nameof(PlayerData.health) && state is "Focus Heal" or "Focus Heal 2") {
            // The stock Full HP? comparison controls consecutive heals.
            action.storeValue.Value = PlayerData.instance.maxHealth - (match.CanHeal ? 1 : 0);
        } else {
            orig(action);
            return;
        }
        action.Finish();
    }

    private static void Message(Hooks.SendMessage.orig_DoSendMessage orig, Actions.SendMessage action) {
        if (!Owns(action.Fsm)) { orig(action); return; }
        var call = action.functionCall;
        if (call.FunctionName == nameof(HeroController.TakeMP) && action.State.Name is
            "Fireball 1" or "Fireball 2" or "Scream Burst 1" or "Scream Burst 2" or "Level Check 2") {
            // MP Cost includes the native Spell Twister adjustment.
            if (_playing && !_spellPaid) _spellPaid = KnightCombat.Instance.Spend(call.IntParameter.Value, false);
        } else if (call.FunctionName == nameof(HeroController.SetMPCharge) &&
                   action.State.Name is "Grace Check" or "First Grace Check" or "Grace Check 2" or "First Grace Check 2") {
            // The FSM grants a native early-release refund. Nothing was sent
            // yet, so only this channel's uncommitted drain needs clearing.
            Pending = 0;
        } else orig(action);
    }

    private static void Method(Hooks.CallMethodProper.orig_DoMethodCall orig, Actions.CallMethodProper action) {
        if (!Owns(action.Fsm) || action.behaviour.Value != nameof(HeroController)) {
            orig(action);
            return;
        }
        var heal = action.State.Name is "Focus Heal" or "Focus Heal 2";
        switch (action.methodName.Value) {
            case nameof(HeroController.StartMPDrain):
                _draining = true;
                break;
            case nameof(HeroController.StopMPDrain):
                _draining = false;
                if (!heal) Settle(0);
                break;
            case nameof(HeroController.AddHealth) when heal:
                // Read the same Health Increase variable as CallMethodProper
                // (Deep Focus sets it to two). No real HeroCtrl-Healed event.
                action.parameters[0].UpdateValue();
                Settle((int) action.parameters[0].GetValue());
                return;
        }
        orig(action);
    }

    private static void Settle(int masks) {
        var cost = Pending;
        Pending = 0;
        if (!_playing || cost == 0) return;
        var match = KnightCombat.Instance;
        if (masks > 0 && cost == Combat.Cost && match.CanHeal) match.Heal(masks);
        else match.Spend(cost, true);
    }

    // Keep HeroController.Update's loop, native charm rates, accumulated
    // time, completion event and interruption. Skip only its one-point debit
    // and paired MP DRAIN notification, which would wake real vessel refill.
    private static void Drain(ILContext il) {
        var c = new ILCursor(il);
        c.GotoNext(i => i.MatchLdarg(0), i => i.MatchLdcI4(1),
            i => i.MatchCallvirt(typeof(HeroController), nameof(HeroController.TakeMP)));
        var paid = c.DefineLabel();
        c.Emit(OpCodes.Ldarg_0);
        c.EmitDelegate<Func<HeroController, bool>>(hero => {
            if (!_draining || hero != _caster) return false;
            if (Pending < Combat.Cost) Pending++;
            return true;
        });
        c.Emit(OpCodes.Brtrue, paid);
        c.GotoNext(MoveType.After, i => i.MatchLdstr("MP DRAIN"),
            i => i.MatchCallvirt(typeof(PlayMakerFSM), nameof(PlayMakerFSM.SendEvent)));
        c.MarkLabel(paid);
    }
}
