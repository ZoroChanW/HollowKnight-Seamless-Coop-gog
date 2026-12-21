using System.Collections.Generic;
using Hkmp.Networking.Packet.Data;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class MatchView {
    internal static int AvailableSoul =>
        Mathf.Clamp(KnightCombat.Instance.Soul - MatchCasting.Pending, 0, Combat.Capacity);

    private readonly List<Renderer> _campaignSoul = new();
    private tk2dSprite _source, _liquid, _eyes;
    private float _bottom, _step;
    private int _shownSoul = -1;

    // The native Vessel Drain FSM actually transfers reserve Soul. Never clone
    // the orb hierarchy or send it gain/drain events. As in PartnerPins, borrow
    // just the art, including the game's masked liquid material and wave frames.
    private void DisplaySoul() {
        if (!_liquid) {
            var cameras = GameCameras.instance;
            if (!cameras || !cameras.hudCanvas) return;
            var orb = cameras.hudCanvas.transform.Find("Soul Orb");
            if (!orb) return;
            var vars = orb.GetComponent<PlayMakerFSM>().FsmVariables;
            _bottom = vars.FindFsmFloat("Liquid Bottom Y").Value;
            _step = vars.FindFsmFloat("Liquid Y Per MP").Value;
            _source = orb.Find("SoulOrb_fill/Liquid").GetComponent<tk2dSprite>();
            foreach (var renderer in orb.GetComponentsInChildren<Renderer>(true)) {
                if (renderer.forceRenderingOff || renderer.name is "HUD_frame" or "mask") continue;
                renderer.forceRenderingOff = true;
                _campaignSoul.Add(renderer);
            }
            _liquid = BorrowSprite(_source, "Match Liquid");
            _eyes = BorrowSprite(orb.Find("Eyes").GetComponent<tk2dSprite>(), "Match Eyes");
        }
        if (_source.spriteId != _liquid.spriteId) _liquid.SetSprite(_source.spriteId);
        var soul = AvailableSoul;
        if (soul == _shownSoul) return;
        _shownSoul = soul;
        var position = _source.transform.localPosition;
        position.y = _bottom + _step * soul;
        _liquid.transform.localPosition = position;
        _liquid.gameObject.SetActive(soul > 0);
        _eyes.gameObject.SetActive(soul >= Combat.Cost && PlayerData.instance.hasSpell);
    }

    private static tk2dSprite BorrowSprite(tk2dSprite source, string name) {
        var obj = new GameObject(name) { layer = source.gameObject.layer };
        obj.transform.SetParent(source.transform.parent, false);
        obj.transform.localPosition = source.transform.localPosition;
        obj.transform.localScale = source.transform.localScale;
        var copy = tk2dSprite.AddComponent(obj, source.Collection, source.spriteId);
        // The orb frame occludes default-layer meshes, regardless of their Z.
        var original = source.GetComponent<Renderer>();
        var renderer = obj.GetComponent<Renderer>();
        renderer.sharedMaterial = original.sharedMaterial;
        renderer.sortingLayerID = original.sortingLayerID;
        renderer.sortingOrder = original.sortingOrder;
        return copy;
    }

    private void ClearSoul() {
        if (_liquid) {
            _liquid.gameObject.SetActive(false);
            Object.Destroy(_liquid.gameObject);
        }
        if (_eyes) {
            _eyes.gameObject.SetActive(false);
            Object.Destroy(_eyes.gameObject);
        }
        _source = _liquid = _eyes = null;
        _shownSoul = -1;
        ShowMeshes(_campaignSoul);
    }
}
