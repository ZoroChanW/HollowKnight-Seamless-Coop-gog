using System.Collections.Generic;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using Modding;
using UnityEngine;

namespace Hkmp.Game.Client.Entity.Component;

/// <summary>Native wake and FSM enable state of the original object, retained for host transfer.</summary>
internal sealed class FsmActivationComponent : EntityComponent {
    private readonly FSMActivator _activator;
    private readonly List<PlayMakerFSM> _fsms;
    private readonly bool[] _enabled;
    private bool? _activated;

    public FsmActivationComponent(NetClient client, ushort id, HostClientPair<GameObject> objects,
        FSMActivator activator, List<PlayMakerFSM> fsms) : base(client, id, objects) {
        _activator = activator;
        _fsms = fsms;
        _enabled = new bool[fsms.Count];
    }

    public void PublishChanges() {
        var activated = ReflectionHelper.GetField<FSMActivator, bool>(_activator, "activated");
        var changed = _activated != activated;
        for (var i = 0; i < _enabled.Length; i++) {
            changed |= _enabled[i] != _fsms[i].enabled;
            _enabled[i] = _fsms[i].enabled;
        }
        if (!changed) return;
        _activated = activated;
        var data = new EntityNetworkData { Type = EntityComponentType.FsmActivation };
        data.Packet.Write(activated);
        foreach (var enabled in _enabled) data.Packet.Write(enabled);
        SendData(data);
    }

    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled || data.Packet.Length != 1 + _enabled.Length) return;
        _activated = data.Packet.ReadBool();
        for (var i = 0; i < _enabled.Length; i++) _enabled[i] = data.Packet.ReadBool();
    }

    // Set the flags on the still inactive original so normal OnEnable runs only
    // for FSMs that were enabled on the departing authority.
    public void Restore() {
        if (!_activated.HasValue) return;
        ReflectionHelper.SetField(_activator, "activated", _activated.Value);
        for (var i = 0; i < _enabled.Length; i++) _fsms[i].enabled = _enabled[i];
    }

    public override void InitializeHost() => PublishChanges();
    public override void Destroy() { }

    // Adapted from HKMultiplayerMOD af1e0ef0 EnemySync.RefreshZoneFlags and
    // ZoneOccupied (MIT). Re-evaluate child sensors once on transfer, never
    // replay entry/exit gameplay actions or write to a different actor.
    internal static void RefreshZoneFlags(GameObject actor) {
        foreach (var zone in actor.GetComponentsInChildren<PlayMakerFSM>(true)) {
            var collider = zone != null ? zone.GetComponent<Collider2D>() : null;
            if (collider == null) {
                continue;
            }

            string enterEvent = null, exitEvent = null;
            HutongGames.PlayMaker.FsmString enterTag = null;
            foreach (var state in zone.FsmStates) {
                foreach (var action in state.Actions) {
                    if (action is not HutongGames.PlayMaker.Actions.Trigger2dEvent trigger) {
                        continue;
                    }

                    var name = trigger.sendEvent?.Name;
                    if (trigger.trigger == PlayMakerUnity2d.Trigger2DType.OnTriggerExit2D) {
                        exitEvent ??= name;
                    } else if (enterEvent == null) {
                        enterEvent = name;
                        enterTag = trigger.collideTag;
                    }
                }
            }

            if (enterEvent == null || exitEvent == null) {
                continue;
            }

            var inside = collider.enabled && collider.gameObject.activeInHierarchy && ZoneOccupied(collider, enterTag);
            var wanted = inside ? enterEvent : exitEvent;
            foreach (var state in zone.FsmStates) {
                foreach (var transition in state.Transitions) {
                    if (transition.EventName != wanted) {
                        continue;
                    }

                    var target = System.Array.Find(zone.FsmStates, s => s.Name == transition.ToState);
                    if (target == null) {
                        continue;
                    }

                    foreach (var action in target.Actions) {
                        if (action is HutongGames.PlayMaker.Actions.SetFsmBool set) {
                            var owner = zone.Fsm.GetOwnerDefaultTarget(set.gameObject);
                            var fsm = owner != null ? FSMUtility.LocateFSM(owner, set.fsmName.Value) : null;
                            var variable = fsm != null ? fsm.FsmVariables.FindFsmBool(set.variableName.Value) : null;
                            if (variable != null && owner == actor) {
                                variable.Value = set.setValue.Value;
                            }
                        }
                    }
                }
            }
        }
    }

    private static readonly Collider2D[] ZoneHits = new Collider2D[16];

    private static bool ZoneOccupied(Collider2D zone, HutongGames.PlayMaker.FsmString tag) {
        var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true,
            layerMask = Physics2D.GetLayerCollisionMask(zone.gameObject.layer) };
        var count = zone.Overlap(filter, ZoneHits);
        var wanted = tag == null || tag.IsNone || string.IsNullOrEmpty(tag.Value) || tag.Value == "Untagged" ? null : tag.Value;
        var own = zone.attachedRigidbody;
        var found = false;
        for (var i = 0; i < count; i++) {
            var hit = ZoneHits[i];
            if (!found && hit != null && hit != zone && (own == null || hit.attachedRigidbody != own) &&
                (wanted == null || hit.gameObject.tag == wanted)) {
                found = true;
            }

            ZoneHits[i] = null;
        }

        return found;
    }
}
