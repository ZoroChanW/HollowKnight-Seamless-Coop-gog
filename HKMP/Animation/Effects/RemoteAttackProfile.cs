using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace Hkmp.Animation.Effects;

// The original nailart_damage FSM reads both personal inputs before applying its own multipliers.
internal sealed class RemoteAttackProfile : MonoBehaviour {
    internal OwnedArea Grant;
    // Bound only during synchronous clip dispatch. Coroutines retain the grant for
    // their own later emissions before yielding, even when another player casts.
    internal static OwnedArea Playing;

    internal static GameObject Clone(GameObject prefab, Transform parent, OwnedArea grant) {
        if (grant == null) return Instantiate(prefab, parent);
        GameObject obj;
        if (prefab.activeSelf) {
            var staging = new GameObject();
            staging.SetActive(false);
            obj = Instantiate(prefab, staging.transform);
            obj.SetActive(false);
            obj.transform.SetParent(parent, false);
            Destroy(staging);
        } else obj = Instantiate(prefab, parent);
        obj.AddComponent<RemoteAttackProfile>().Grant = grant;
        return obj;
    }

    internal static void ReadNail(On.GetNailDamage.orig_OnEnter orig, GetNailDamage read) {
        var profile = read.Fsm.Name == "nailart_damage" ? read.Owner.GetComponentInParent<RemoteAttackProfile>() : null;
        if (!profile) {
            orig(read);
            return;
        }
        var grant = profile.Grant;
        read.storeValue.Value = grant.OwnerNailDamage;
        read.Fsm.FsmComponent.GetFirstAction<BoolTest>("Fury?").boolVariable = grant.Kind == AreaKind.CombatAnimation ? grant.CombatModifier : grant.Modified;
        read.Finish();
    }
}
