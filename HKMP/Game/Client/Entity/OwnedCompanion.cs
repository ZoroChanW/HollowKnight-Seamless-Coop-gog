using System.Linq;
using Hkmp.Game.Client.Entity.Component;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

// These authored companion FSMs subtract from a read of the victim's HP and finish with
// SetHP / InstaDeath. Their contact bypasses HealthManager.Hit and SubtractHealth entirely.
internal sealed class OwnedCompanion : MonoBehaviour {
    private OwnedContacts.Use _use;
    private bool _firesGrimmballs;

    private void OnDisable() {
        _use = null;
        _firesGrimmballs = false;
    }

    internal static void Spawned(SpawnObjectFromGlobalPool action) {
        var name = action.Fsm.Name;
        byte profile;
        if (name is "Weaverling Control" or "Spawn Orbit Shield" or "Spawn Grimmchild") {
            if (!action.Owner.transform.IsChildOf(HeroController.instance.transform)) return;
            profile = name == "Weaverling Control" ? OwnedContact.Weaver : OwnedContact.Shield;
        } else if (action.State.Name == "Shoot" && action.Owner.TryGetComponent<OwnedCompanion>(out var parent) && parent._firesGrimmballs) {
            var level = action.Fsm.Variables.GetFsmInt("Grimm Level").Value;
            if (level is < 2 or > 4) return;
            profile = (byte)(OwnedContact.GrimmLevel2 + level - 2);
        } else return;

        var obj = action.storeObject.Value;
        if (!obj.TryGetComponent<OwnedCompanion>(out var source)) source = obj.AddComponent<OwnedCompanion>();
        source._firesGrimmballs = name == "Spawn Grimmchild";
        if (!source._firesGrimmballs)
            source._use = new OwnedContacts.Use { Source = obj, Activation = OwnedContacts.NextActivation(), Variant = profile };
    }

    internal static void WriteHp(On.SetHP.orig_OnEnter orig, SetHP action) {
        var source = action.Owner.GetComponentInParent<OwnedCompanion>();
        if (source && source._use != null && action.Fsm.Name is "Attack" or "Shield Hit") {
            var victim = FSMUtility.GetSafe(action.target, action);
            if (victim && victim.TryGetComponent<HealthManager>(out var health)) {
                var death = action.State.Actions.OfType<InstaDeath>().First();
                if (HealthManagerComponent.RecordOwnedContact(health, source._use, death.direction.Value)) {
                    action.Finish();
                    return;
                }
                var before = health.hp;
                orig(action);
                HealthManagerComponent.RecordEffective(health, before, -1);
                return;
            }
        }
        if (HealthManagerComponent.TryScaledRefill(action, out var maximum)) {
            var authored = action.hp;
            action.hp = new HutongGames.PlayMaker.FsmInt { Value = maximum };
            try { orig(action); } finally { action.hp = authored; }
        } else orig(action);
    }

    private static GameObject NativeCompanion(string spawnerName) {
        var effects = HeroController.instance.transform.Find("Charm Effects").gameObject;
        var fsm = FSMUtility.LocateFSM(effects, spawnerName);
        return fsm.FsmStates.SelectMany(s => s.Actions).OfType<SpawnObjectFromGlobalPool>().First().gameObject.Value;
    }

    internal static void Settle(HealthManager victim, OwnedContact contact) {
        int damage;
        if (contact.Variant == OwnedContact.Shield) {
            damage = contact.OwnerNailDamage;
        } else if (contact.Variant == OwnedContact.Weaver) {
            var attack = NativeCompanion("Weaverling Control").GetComponentsInChildren<PlayMakerFSM>(true)
                .First(f => f.FsmName == "Attack");
            EntityInitializer.CheckPreProcessFsm(attack);
            damage = attack.GetFirstAction<IntOperator>("Hit").integer2.Value;
        } else {
            var control = FSMUtility.LocateFSM(NativeCompanion("Spawn Grimmchild"), "Control");
            EntityInitializer.CheckPreProcessFsm(control);
            var level = 2 + contact.Variant - OwnedContact.GrimmLevel2;
            damage = control.GetFirstAction<SetIntValue>($"Level {level}").intValue.Value;
        }
        var before = victim.hp;
        victim.hp -= damage;
        HealthManagerComponent.RecordEffective(victim, before, contact.Owner);
        if (victim.hp <= 0) victim.Die(Mathf.Sign(contact.Direction), AttackTypes.Generic, false);
    }
}
