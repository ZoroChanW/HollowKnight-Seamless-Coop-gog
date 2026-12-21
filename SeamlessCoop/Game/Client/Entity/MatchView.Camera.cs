using System.Collections.Generic;
using System.Linq;
using Hkmp.Ui;
using Modding;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class BossSpectator {
    // FC30 owns an eliminated observer until the result. No voluntary exit,
    // remote subscription, death coroutine or encounter admission.
    private bool _matchView;
    private ClientPlayerData _matchTarget;
    private Transform _matchFollow;

    internal string FollowMatch(HashSet<ushort> alive) {
        var gm = global::GameManager.instance;
        var hero = HeroController.instance;
        if (!_client.IsConnected || !gm || gm.IsInSceneTransition || !hero || hero.cState.dead ||
            hero.cState.transitioning || !gm.cameraCtrl || !gm.cameraCtrl.camTarget) {
            EndMatchView();
            return null;
        }
        if (_matchView && _view != gm.cameraCtrl.camTarget) EndMatchView();
        if (!_matchView) {
            StopWatching();
            CaptureView(gm, hero);
            _matchView = true;
        }
        _matchTarget = SelectTarget(_players.Where(p => alive.Contains(p.Id) && p.LiveBody),
            null, gm.isPaused, _matchTarget);
        _matchFollow = _matchTarget == null ? _originalFollow : _matchTarget.PlayerObject.transform;
        if (_matchTarget != null) FollowLocal(gm, hero, _matchTarget, false);
        else {
            // A survivor's avatar can disappear before its departure message.
            Follow(_view, _originalFollow);
            _lighting.Offset();
            UiManager.InternalChatBox.SetWatching(!gm.isPaused);
            _spectatorHud.Hide();
        }
        return _matchTarget?.Username;
    }

    internal void EndMatchView() {
        if (!_matchView) return;
        // A native sequence can take over this same camera before the host's
        // cancellation arrives. Leave its new target and camera bounds alone.
        var owns = _view && ReflectionHelper.GetField<CameraTarget, Transform>(_view, "heroTransform") == _matchFollow;
        _matchTarget = null;
        _matchFollow = null;
        _matchView = false;
        ReleaseView(owns);
    }
}
