using System.Collections.Generic;
using Hkmp.Ui;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class MatchView {
    private readonly List<Renderer> _hidden = new();
    private readonly List<Rigidbody2D> _suspended = new();
    private BossSpectator _camera;
    private HeroController _hero;
    private Collider2D _body;
    private Scene _scene;
    private Vector3 _origin;
    private Vector3? _ground;
    internal string TargetName { get; private set; }

    internal void Tick(IEnumerable<ClientPlayerData> peers, HashSet<ushort> alive, HashSet<ushort> fallen,
        bool playing, bool eliminated, int masks, int blue) {
        UpdateAvatars(peers, alive, fallen, playing);
        var hero = HeroController.SilentInstance;
        var gm = global::GameManager.instance;
        if ((!playing && !eliminated) || !gm || gm.IsInSceneTransition || !Available(hero)) {
            Release();
            return;
        }
        if (playing) {
            if (_camera != null) Release();
            if (hero.cState.onGround) _ground = hero.transform.position;
            DisplayMasks(masks, blue);
            DisplaySoul();
            return;
        }

        ClearSoul();
        if (_camera == null) {
            _camera = SessionMenu.Spectator;
            if (_camera == null) return;
            _hero = hero;
            _scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            _origin = hero.transform.position;
            // The native Knight owns its HeroBox, slashes and cast hitboxes.
            // Suspending the bodies also covers colliders enabled mid-animation.
            foreach (var rigid in hero.GetComponentsInChildren<Rigidbody2D>(true)) {
                if (!rigid.simulated) continue;
                _suspended.Add(rigid);
                rigid.simulated = false;
            }
            if (hero.TryGetComponent<Collider2D>(out var body) && body.enabled) {
                _body = body;
                body.enabled = false; // OrdinaryTargets.RefreshKnights
            }
            HideMeshes(hero.gameObject, _hidden, hero);
        }
        DisplayMasks(0, 0);
        TargetName = _camera.FollowMatch(alive);
    }

    private static bool Available(HeroController hero) => hero && hero.isActiveAndEnabled &&
        !hero.cState.dead && !hero.cState.transitioning && !hero.cState.hazardDeath &&
        !hero.cState.hazardRespawning && !hero.IsEnteringDream && !hero.IsDreamReturning &&
        !InGameCutsceneInfo.IsInCutscene && PlayerData.instance.health > 0;

    // BossSpectator.HideDreamKnight / ShowDreamKnight, from HKMultiplayerMOD
    // Revive (MIT). Borrow visibility only, never death or invincibility flags.
    private static void HideMeshes(GameObject obj, List<Renderer> hidden, HeroController hero = null) {
        foreach (var mesh in obj.GetComponentsInChildren<Renderer>(true)) {
            if (mesh.forceRenderingOff || hero && (mesh == hero.heroLight || mesh == hero.vignette)) continue;
            mesh.forceRenderingOff = true;
            hidden.Add(mesh);
        }
    }

    private static void ShowMeshes(List<Renderer> hidden) {
        foreach (var mesh in hidden)
            if (mesh) mesh.forceRenderingOff = false;
        hidden.Clear();
    }

    private void Release() {
        ClearSoul();
        ClearMasks();
        _row = null;
        if (_camera != null) {
            var gm = global::GameManager.instance;
            if (gm && !gm.IsInSceneTransition && _scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene() &&
                _hero == HeroController.SilentInstance && Available(_hero)) {
                // Use only this Knight's elimination and last grounded positions.
                // A missing floor must never warp a player to the survivor.
                var spot = BossSpectator.SafeGround(_hero, _origin);
                if (spot == null && _ground is { } ground) spot = BossSpectator.SafeGround(_hero, ground);
                _hero.transform.position = spot ?? _origin;
                var motion = _hero.GetComponent<Rigidbody2D>();
#if HK_UNITY6
                motion.linearVelocity = Vector2.zero;
#else
                motion.velocity = Vector2.zero;
#endif
            }
            foreach (var rigid in _suspended)
                if (rigid) rigid.simulated = true;
            _suspended.Clear();
            if (_body) _body.enabled = true;
            _body = null;
            ShowMeshes(_hidden);
            _camera.EndMatchView();
            _camera = null;
            _hero = null;
            TargetName = null;
        }
        _ground = null;
    }

    internal void Clear() {
        Release();
        ClearAvatars();
    }
}
