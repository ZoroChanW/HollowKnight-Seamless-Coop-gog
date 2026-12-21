using System.Collections.Generic;
using Hkmp.Networking.Packet.Data;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Save;

internal sealed class NailPurchase {
    internal bool Enabled { get; private set; }
    internal bool Charging { get; private set; }
    internal bool MixedQuests { get; private set; }
    private NailEconomy.DivineService _divine;
    private PlayMakerFSM _waitingInspect;
    private int _ore;
    internal int AppliedGifts { get; set; }
    internal bool Pending => Charging || _completed.Count != 0;
    private readonly Queue<(int Wallet, NailEconomy Outcome)> _completed = new();
    private float _nextSend;

    internal void Load(bool enabled, Dictionary<ushort, byte[]> save) {
        Enabled = enabled && save.TryGetValue(NailEconomy.OfferIndex, out var offer) && offer is [NailEconomy.Version];
        MixedQuests = save.Remove(SaveUpdate.MixedQuests);
        _divine = null;
        Charging = false;
        _completed.Clear();
    }

    internal void Register() {
        if (!Enabled) return;
        On.HeroController.TakeGeo += Debit;
        if (MixedQuests) On.PlayMakerFSM.OnEnable += WaitForReceipt;
        On.HutongGames.PlayMaker.Actions.IncrementPlayerDataInt.OnEnter += Upgrade;
    }

    internal void Unregister() {
        MixedQuests = false;
        _divine = null;
        if (!Enabled) return;
        On.HeroController.TakeGeo -= Debit;
        On.PlayMakerFSM.OnEnable -= WaitForReceipt;
        _waitingInspect = null;
        On.HutongGames.PlayMaker.Actions.IncrementPlayerDataInt.OnEnter -= Upgrade;
        Enabled = Charging = false;
        _completed.Clear();
    }

    private static bool Confirming(string name, string control) {
        var owner = GameObject.Find(name);
        var fsm = owner ? FSMUtility.LocateFSM(owner, control) : null;
        return fsm && fsm.ActiveStateName is "Send Text" or "Yes";
    }

    private void Debit(On.HeroController.orig_TakeGeo orig, HeroController hero, int price) {
        var pd = PlayerData.instance;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (MixedQuests && pd.geo >= price) {
            // Yes debits before the unskippable portion of the lesson.
            // Like Upgrade, publish the debit only with the native award.
            if (scene == NpcGrant.Oro.Key.SceneName && price == NailEconomy.OroPrice &&
                !pd.hasUpwardSlash && Confirming(NpcGrant.Oro.Actor, "Conversation Control")) {
                Charging = true;
                orig(hero, price);
                return;
            }
            var trial = scene == NailEconomy.Foyer;
            var toll = trial
                ? System.Array.Find(NailEconomy.Trials, board => board.Price == price)
                : NailEconomy.MachineIn(scene);
            if (toll != null && toll.Price == price) {
                var buying = toll switch {
                    NailEconomy.Bench => Confirming(NailEconomy.BenchMachine, NailEconomy.BenchMachine),
                    NailEconomy.Trial => Confirming("Little Fool NPC", "Conversation Control"),
                    NailEconomy.Gate => Confirming(NailEconomy.Terminal, "Toll Machine") ||
                                        Confirming(NailEconomy.OtherTerminal, "Toll Machine"),
                    _ when toll == NailEconomy.CityLift => Confirming(NailEconomy.LiftMachine, "Toll Machine"),
                    _ => Confirming("Station Bell", "Stag Bell")
                };
                if (buying) {
                    Charging = true;
                    orig(hero, price);
                    Complete(toll.Code);
                    return;
                }
            }
        }
        if (MixedQuests && scene == "Grimm_Divine") {
            var owner = GameObject.Find("Divine NPC");
            var fsm = owner ? FSMUtility.LocateFSM(owner, "Conversation Control") : null;
            if (fsm && fsm.ActiveStateName is "Send Text 2" or "Yes 2" && pd.geo >= price) {
                _divine = System.Array.Find(NailEconomy.Divine, job => job.Price == price &&
                    pd.GetBool(job.Held) && !pd.GetBool(job.Paid) && !pd.GetBool(job.Upgraded));
                Charging = _divine != null;
            }
        } else if (hero.gameObject.scene.name == "Room_nailsmith" ||
            scene == "Room_nailsmith") {
            var owner = GameObject.Find("Nailsmith");
            var fsm = owner ? FSMUtility.LocateFSM(owner, "Conversation Control") : null;
            var cost = NailEconomy.Cost(pd.nailSmithUpgrades + 1);
            if (fsm && fsm.ActiveStateName is "Send Text" or "Yes" && cost.Geo == price && price > 0 && pd.geo >= price && pd.ore >= cost.Ore) {
                Charging = true;
                Logger.Info($"[T44] native purchase debit begins grade={pd.nailSmithUpgrades + 1} cost={price}/{cost.Ore}");
            }
        }
        orig(hero, price);
    }

    // HKMultiplayerMOD NailsmithDeparture.FinishStuckOffer (b0358cb, MIT).
    // Catch-up grants the weapon, not another Knight's departure or choice.
    // Offer Type has no edge for grade four. Let the native final page own
    // the departure, fade and release without another payment or upgrade.
    internal bool FinishOffer(PlayMakerFSM conversation) {
        if (!Enabled || conversation.FsmName != "Conversation Control" ||
            conversation.gameObject.scene.name != "Room_nailsmith" || conversation.gameObject.name != "Nailsmith" ||
            PlayerData.instance.nailSmithUpgrades != 4) return false;
        conversation.SetState("Complete Convo");
        return true;
    }

    internal void LessonTaught() {
        if (Charging && PlayerData.instance.hasUpwardSlash) Complete(NailEconomy.OroLesson);
    }

    // Poo 1 marks an unclaimed paid object, several states before it is visible.
    internal void DivinePaid(string field) {
        if (_divine == null || _divine.Paid != field || !PlayerData.instance.GetBool(field)) return;
        Complete(_divine.Charm);
        _divine = null;
    }

    // At inspection, after any pending payment receipt. Town's Shiny
    // Control already contains Divine's three gold pickups, just like
    // the originals in the tent (charms 23..25, Trinket Num 15..17).
    internal void PrepareReturn(PlayMakerFSM shiny) {
        if (!MixedQuests || shiny.gameObject.scene.name != "Town" || shiny.transform.parent?.name != "Divine Charm")
            return;
        var pd = PlayerData.instance;
        var vars = shiny.FsmVariables;
        var job = NailEconomy.Service(vars.GetFsmInt("Charm ID").Value);
        if (job == null || !pd.destroyedNightmareLantern || !pd.GetBool(job.Held) || !pd.GetBool(job.Paid)) return;
        vars.GetFsmBool("Charm").Value = false;
        vars.GetFsmInt("Trinket Num").Value = job.Charm - 8;
    }

    // Native fling and landing continue. Gate the child's prompt, since a
    // running inspect FSM can take control even when Shiny Control is paused.
    private void WaitForReceipt(On.PlayMakerFSM.orig_OnEnable orig, PlayMakerFSM fsm) {
        if (_completed.TryPeek(out var pending) && NailEconomy.Service(pending.Outcome.Grade) is { } service &&
            fsm.FsmName == "inspect" && fsm.transform.parent is { } item &&
            (item.gameObject.scene.name == "Grimm_Divine" && item.name is "Poo Greed" or "Poo Heart" or "Poo Strength" ||
             item.gameObject.scene.name == "Town" && item.name == "Shiny Item" &&
             FSMUtility.LocateFSM(item.gameObject, "Shiny Control")?.FsmVariables.FindFsmInt("Charm ID")?.Value == service.Charm)) {
            _waitingInspect = fsm;
            fsm.enabled = false;
            return;
        }
        orig(fsm);
    }

    private void Upgrade(On.HutongGames.PlayMaker.Actions.IncrementPlayerDataInt.orig_OnEnter orig,
        HutongGames.PlayMaker.Actions.IncrementPlayerDataInt action) {
        var completing = Charging && action.Fsm.Name == "Conversation Control" && action.State.Name == "Upgrade" &&
            action.intName.Value == nameof(PlayerData.nailSmithUpgrades) && action.Owner.scene.name == "Room_nailsmith";
        orig(action);
        if (!completing) return;
        Complete(checked((byte)PlayerData.instance.nailSmithUpgrades));
    }

    private void Complete(byte id) {
        var pd = PlayerData.instance;
        _completed.Enqueue((pd.geo - AppliedGifts, new NailEconomy(pd.ore, id)));
        Charging = false;
        _nextSend = 0;
    }

    internal bool ShouldSend(int lastWallet) {
        if (!Enabled) return lastWallet != PlayerData.instance.geo;
        return _completed.Count != 0 ? Time.realtimeSinceStartup >= _nextSend :
            !Charging && (lastWallet != PlayerData.instance.geo || _ore != PlayerData.instance.ore);
    }

    internal void Observe() => _ore = PlayerData.instance.ore;

    internal void Snapshot(ShadeChange change) {
        if (!Enabled) return;
        if (_completed.TryPeek(out var purchase) && change.Kind == ShadeChangeKind.Personal) {
            change.Wallet = purchase.Wallet;
            change.Economy = purchase.Outcome;
            _ore = purchase.Outcome.Ore;
            _nextSend = Time.realtimeSinceStartup + 0.5f;
        } else {
            Observe();
            change.Economy = new NailEconomy(_ore, 0);
        }
    }

    internal void Acknowledge(byte grade) {
        if (_completed.TryPeek(out var front) && grade == front.Outcome.Grade + 64 &&
            NailEconomy.Toll(front.Outcome.Grade) is { } paid) {
            _completed.Dequeue();
            HeroController.instance.AddGeo(paid.Price);
        }
        if (grade == 0 && _completed.TryPeek(out var held) && NailEconomy.Service(held.Outcome.Grade) is { } job) {
            // A negative receipt is only sent for an unpaid service overtaken
            // by banishment. The debit was local and never reached the wallet.
            _completed.Dequeue();
            PlayerData.instance.SetBoolInternal(job.Paid, false);
            HeroController.instance.AddGeo(job.Price);
        }
        while (_completed.TryPeek(out var purchase) &&
               (grade == purchase.Outcome.Grade || grade <= 4 && grade > purchase.Outcome.Grade)) _completed.Dequeue();
        if (_waitingInspect != null && _completed.Count == 0) {
            var inspect = _waitingInspect;
            _waitingInspect = null;
            if (inspect && (grade != 0 || inspect.gameObject.scene.name == "Town")) inspect.enabled = true;
        }
    }
}
