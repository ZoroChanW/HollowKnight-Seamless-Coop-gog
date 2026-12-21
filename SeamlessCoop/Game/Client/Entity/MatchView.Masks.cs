using System.Collections.Generic;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class MatchView {
    private readonly List<Renderer> _covered = new();
    private readonly List<GameObject> _backboards = new();
    private Transform _row;
    private (int, int, int, int, int) _display;

    // Read the native slot numbers, including dynamically-created Lifeblood.
    // Leave the HUD FSMs running against actual health. Only cover slots whose
    // contents differ, so real healing/damage animations and Soul still work.
    private void DisplayMasks(int white, int blue) {
        var data = PlayerData.instance;
        if (data == null || white >= data.health && blue >= data.healthBlue) {
            ClearMasks();
            return;
        }
        if (!_row) {
            var cameras = GameCameras.instance;
            if (!cameras || !cameras.hudCanvas) return;
            _row = cameras.hudCanvas.transform.Find("Health");
            if (!_row) return;
        }
        var state = (white, blue, data.health, data.healthBlue, _row.childCount);
        if (_display == state) return;
        ClearMasks();
        _display = state;
        foreach (var slot in _row.GetComponentsInChildren<PlayMakerFSM>(true)) {
            var lifeblood = slot.FsmName == "blue_health_display";
            if (!lifeblood && slot.FsmName != "health_display") continue;
            // An eliminated observer has no remaining combat masks. Hide
            // every slot, including Joni's special slot zero and transitions.
            if (white == 0 && blue == 0) {
                HideMeshes(slot.gameObject, _covered);
                continue;
            }
            var number = slot.FsmVariables.FindFsmInt("Health Number")?.Value ?? 0;
            if (lifeblood ? number <= blue || number > data.healthBlue :
                number <= white || number > data.health) continue;
            HideMeshes(slot.gameObject, _covered);
            if (lifeblood) continue;

            // Use the authored empty mask, never a cloned FSM or a health event.
            var animator = slot.GetComponent<tk2dSpriteAnimator>();
            var clip = animator.GetClipByName(data.equippedCharm_29 ? "Hive Health Empty" : "Health Empty");
            var frame = clip.frames[0];
            var shell = new GameObject(clip.name) { layer = slot.gameObject.layer };
            shell.transform.SetParent(slot.transform, false);
            tk2dSprite.AddComponent(shell, frame.spriteCollection, frame.spriteId);
            _backboards.Add(shell);
        }
    }

    private void ClearMasks() {
        _display = default;
        ShowMeshes(_covered);
        foreach (var shell in _backboards) {
            if (!shell) continue;
            shell.SetActive(false);
            Object.Destroy(shell);
        }
        _backboards.Clear();
    }
}
