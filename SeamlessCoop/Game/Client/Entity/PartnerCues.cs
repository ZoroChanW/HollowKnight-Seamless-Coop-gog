// HKMultiplayerMOD f982e76b / 09e8ae3 (MIT, Yesid Robayo). See THIRD_PARTY.md.
// Adapted QuickChat input guards, HudCanvas.GameHudHidden and PartnerHud.PlaceArrow.
using System;
using System.Collections.Generic;
using Hkmp.Networking.Packet.Data;
using Hkmp.Ui;
using Hkmp.Ui.Resources;
using InControl;
using MonoMod.Cil;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static Hkmp.Ui.UiManager;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class PartnerTools {
    private readonly Dictionary<ClientPlayerData, SignalTrack> _cues = new();
    private readonly SignalTrack _self = new();
    private readonly List<Rect> _captionBounds = new(7), _nameplates = new(6);
    private readonly SignalSound _sounds = new();
    private PlayMakerFSM _gameHudSlide;
    private SignalWheel _wheel;
    private Image _marker, _shadeTip, _shadeIcon;
    private bool _choosing, _armed, _returning;
    private float _nextSignal;
    private uint _serial;

    // The native idle look loop reads rs_up/down separately from movement.
    // Consume just those reads until the last signal flick returns to center.
    // Keep the original action values for the wheel and every other consumer.
    internal static void FilterSignalLook(ILContext il) {
        var cursor = new ILCursor(il);
        while (cursor.TryGotoNext(MoveType.After,
                   i => i.MatchLdfld<HeroActions>(nameof(HeroActions.rs_up)) ||
                        i.MatchLdfld<HeroActions>(nameof(HeroActions.rs_down)),
                   i => i.MatchCallOrCallvirt<OneAxisInputControl>("get_IsPressed"))) {
            cursor.EmitDelegate<Func<bool, bool>>(pressed => {
                if (!pressed) return false;
                var tools = ObservationClient.Instance?.Partners;
                return tools == null || !(tools._choosing || tools._returning);
            });
        }
    }

    private void ReadInput(bool ready) {
        var input = InputHandler.Instance;
        var keys = Settings.Keybinds;
        if (!ready || !Settings.QuickMessages || !input || !CanSendNow(input, keys)) {
            _choosing = _armed = _returning = false;
            return;
        }

        Press(keys.SignalRally, 0);
        Press(keys.SignalHeal, 1);
        Press(keys.SignalAttack, 2);
        Press(keys.SignalQuestion, 3);

        var hold = keys.SignalWheel;
        if (hold.WasPressed && !Conflicts(input, hold)) {
            _choosing = true;
            _armed = false;
        }
        if (!hold.IsPressed) _choosing = false;
        if (_choosing || _returning) _returning = input.inputActions.rightStick.Vector.sqrMagnitude > .30f * .30f;
        if (!_choosing) return;

        var stick = input.inputActions.rightStick.Vector;
        var choice = Flick(stick.x, stick.y, ref _armed);
        _wheel ??= new SignalWheel();
        if (choice >= 0) {
            _wheel.Highlight(choice);
            Send((byte) choice);
        }

        void Press(PlayerAction action, byte kind) {
            if (action.WasPressed && !Conflicts(input, action)) Send(kind);
        }
    }

    internal static int Flick(float x, float y, ref bool armed) {
        var radius = x * x + y * y;
        if (radius <= .30f * .30f) armed = true;
        if (!armed || radius < .66f * .66f) return -1;
        armed = false;
        return System.Math.Abs(x) > System.Math.Abs(y) ? x > 0 ? 2 : 1 : y > 0 ? 0 : 3;
    }

    // Keep native bindings and other mod controls authoritative after a rebind.
    private bool Conflicts(InputHandler input, PlayerAction action) {
        return BoundInGame(input.inputActions, action) || BoundInGame(Settings.Keybinds, action);
    }

    private static bool BoundInGame(PlayerActionSet set, PlayerAction source) {
        foreach (var action in set.Actions) {
            if (action == source) continue;
            foreach (var binding in action.Bindings) {
                foreach (var candidate in source.Bindings) {
                    if (binding.Equals(candidate)) return true;
                    if (binding is not KeyBindingSource a || candidate is not KeyBindingSource b) continue;
                    for (var i = 0; i < a.Control.IncludeCount; i++)
                        for (var j = 0; j < b.Control.IncludeCount; j++)
                            if (a.Control.GetInclude(i) == b.Control.GetInclude(j)) return true;
                }
            }
        }
        return false;
    }

    private static bool CanSendNow(InputHandler input, Menu.Keybinds keys) {
        var hero = HeroController.instance;
        var selected = EventSystem.current?.currentSelectedGameObject;
        return hero && !hero.cState.transitioning && !hero.cState.dead && hero.acceptingInput &&
               !hero.controlReqlinquished && input.acceptingInput && !input.inputActions.quickMap.IsPressed &&
               !input.inputActions.IsListeningForBinding && !keys.IsListeningForBinding &&
               InternalChatBox?.IsOpen != true && !keys.OpenChat.WasPressed &&
               string.IsNullOrEmpty(Input.compositionString) &&
               (!selected || !selected.TryGetComponent<InputField>(out var field) || !field.isFocused) &&
               global::UIManager.instance.uiState == GlobalEnums.UIState.PLAYING;
    }

    private void Send(byte kind) {
        if (_visit == 0 || kind >= 4) return;
        Pop(_self, kind);
        var now = Time.unscaledTime;
        if (now < _nextSignal) return;
        _nextSignal = now + .05f;
        if (++_serial == 0) ++_serial;
        _send(ObservationId.Quick, new Observation {
            Token = _visit, Sequence = _serial, Data = new[] { kind }, Spare = true
        });
    }

    private void Pop(SignalTrack track, byte kind) {
        track.Pop(kind);
        if (Settings.SignalSounds) _sounds.Play(kind);
    }

    private SignalTrack Track(ClientPlayerData peer) {
        if (!_cues.TryGetValue(peer, out var track)) _cues.Add(peer, track = new SignalTrack());
        return track;
    }

    private void ReceiveSignal(ClientPlayerData peer, Observation packet) {
        var data = packet.Data;
        if (data.Length != 6 || data[0] > 3 || data[1] > 1 || packet.QueueDelay > 700 ||
            packet.Sequence != _visit || _visit == 0 || packet.Token == 0 ||
            (data[1] == 1) != peer.IsInLocalScene || !CurrentVisit(peer, packet.Token)) return;
        var track = Track(peer);
        var serial = BitConverter.ToUInt32(data, 2);
        if (serial == 0 || track.Serial != 0 && unchecked((int) (serial - track.Serial)) <= 0) return;
        track.Serial = serial;
        track.Visit = packet.Token;
        track.SameRoom = peer.IsInLocalScene;
        track.Bearing = !track.SameRoom && Get(peer) is { } other
            ? MapManager.SignalBearing(_local.MapRoom, other.MapRoom) : default;
        Pop(track, data[0]);
    }

    private bool CurrentVisit(ClientPlayerData peer, uint visit) =>
        peer.IsInLocalScene ? peer.RoomVisit == visit : Get(peer)?.Visit == visit;

    private void RemoveCue(ClientPlayerData peer) {
        if (_cues.Remove(peer, out var cue)) cue.Dispose();
    }

    private void ResetCues() {
        foreach (var track in _cues.Values) track.Dispose();
        _cues.Clear();
        _self.Dispose();
        if (_marker) Object.Destroy(_marker.gameObject);
        if (_shadeIcon) Object.Destroy(_shadeIcon.gameObject);
        if (_shadeTip) Object.Destroy(_shadeTip.gameObject);
        _marker = _shadeIcon = _shadeTip = null;
        _sounds.Clear();
        _wheel?.Dispose();
        _wheel = null;
        _nextSignal = 0f;
        _choosing = _armed = _returning = false;
    }

    // BenchSeating.UpdateNames and HKMultiplayerMOD Revive label lift (MIT).
    // Only move text. The marker, compass icon and target stay in world space.
    internal static float PlaceLabel(List<Rect> taken, Rect box, float gap, bool below = false, bool reserve = true) {
        var original = box.y;
        // HUD and map iteration are by peer, not screen height. Recheck earlier
        // rows after a shift. Each move clears one more rectangle permanently.
        for (var i = 0; i < taken.Count; i++) {
            var other = taken[i];
            if (!box.Overlaps(other)) continue;
            box.y = below ? other.yMin - gap - box.height : other.yMax + gap;
            i = -1;
        }
        if (reserve) taken.Add(box);
        return box.y - original;
    }

    internal bool HideWorldNames => _map || global::GameManager.instance && global::GameManager.instance.isPaused || GameHudHidden();

    internal bool GameHudHidden() {
        if (ConversationSubtitle.CardVisible) return true;
        if (_gameHudSlide == null) {
            var canvas = GameCameras.instance != null ? GameCameras.instance.hudCanvas : null;
            _gameHudSlide = canvas != null ? PlayMakerFSM.FindFsmOnGameObject(canvas, "Slide Out") : null;
            if (_gameHudSlide == null) {
                return false;
            }
        }

        var state = _gameHudSlide.ActiveStateName;
        return state == "Out" || state == "Go Out" || state == "Go Out Instant";
    }

    private bool ShowingSignals() {
        if (_self.Active || Settings.TeammateArrows) return true;
        foreach (var track in _cues.Values)
            if (track.Active) return true;
        return false;
    }

    private static void Tip(ref Image image, Vector2 at, float angle, Color tint) {
        if (!image) {
            image = SignalTrack.Image("Local pointer", 26);
            image.sprite = TextureManager.SignalTip;
        }
        SignalTrack.Place(image, at, Vector2.one, angle, tint);
    }

    private void LocalPointers(bool show, Camera camera, HeroController hero, SharedShades shades) {
        if (show && Settings.SelfMarker && hero.acceptingInput && !hero.controlReqlinquished) {
            var at = camera.WorldToViewportPoint(hero.transform.position + Vector3.up * .86f);
            Tip(ref _marker, new Vector2(at.x * 1920, at.y * 1080), -90, new Color(1f, .8f, .18f));
        } else if (_marker) _marker.gameObject.SetActive(false);

        // Native markers can be a floor below the arena. Use only the
        // owner's current live generation, never the saved origin of a kill.
        if (show && shades.OwnBody is { } body) {
            var point = camera.WorldToViewportPoint(body.position);
            var outside = point.x < 0 || point.x > 1 || point.y < 0 || point.y > 1;
            if (outside || shades.Multiple) {
                // Multiple Knights can get exactly the same native Shade spawn.
                // Mark just this owner's actor without moving either enemy.
                var at = new Vector2(point.x * 1920, point.y * 1080 + 87);
                if (outside) {
                    var dir = new Vector2((point.x - .5f) * 1920, (point.y - .5f) * 1080).normalized;
                    at = SignalTrack.Edge(dir);
                    if (at.x < 515 && at.y > 765) at.y = 765;
                    Tip(ref _shadeTip, at, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, new Color(.66f, .8f, 1));
                    at -= dir * 38;
                } else {
                    if (_shadeTip) _shadeTip.gameObject.SetActive(false);
                    at.x = Mathf.Clamp(at.x, 36, 1884);
                    at.y = Mathf.Min(at.y, at.x < 515 ? 745 : 1040);
                }
                if (!_shadeIcon) {
                    var map = global::GameManager.instance.gameMap;
                    var marker = map ? map.GetComponent<GameMap>().shadeMarker : null;
                    var sprite = marker ? marker.GetComponentInChildren<SpriteRenderer>(true) : null;
                    if (sprite && sprite.sprite) {
                        _shadeIcon = SignalTrack.Image("My Shade", 48);
                        _shadeIcon.sprite = sprite.sprite;
                        _shadeIcon.preserveAspect = true;
                    }
                }
                if (_shadeIcon) SignalTrack.Place(_shadeIcon, at, Vector2.one, 0, Color.white);
                _captionBounds.Add(new Rect(at.x - 60, at.y - 60, 120, 120));
                return;
            }
        }
        if (_shadeTip) _shadeTip.gameObject.SetActive(false);
        if (_shadeIcon) _shadeIcon.gameObject.SetActive(false);
    }

    private void UpdateCues(HeroController hero, global::GameManager gm, SharedShades shades) {
        var camera = GameCameras.instance ? GameCameras.instance.mainCamera : null;
        var view = ObservationClient.Instance;
        var watch = SessionMenu.Spectator;
        var watching = watch?.ShowingSpectatorControls == true || watch?.Watching != null || view.RemoteView;
        var show = camera && !gm.isPaused && !gm.IsInSceneTransition && !_map &&
                   !ConversationSubtitle.CardVisible && (watching ||
                   gm.gameState == GlobalEnums.GameState.PLAYING && !hero.cState.dead && !GameHudHidden());
        ReadInput(show && !watching);
        _wheel?.Draw(_choosing);
        _captionBounds.Clear();
        LocalPointers(show && !watching, camera, hero, shades);
        var prompt = ConversationSubtitle.Prompt;
        if (show && !view.RemoteView && prompt && prompt.isActiveAndEnabled) {
            var point = camera.WorldToViewportPoint(prompt.transform.position);
            if (point.z > 0) _captionBounds.Add(new Rect(point.x * 1920 - 88, point.y * 1080 - 65, 176, 130));
        }
        // A nearby player's name can be raised directly above the sender's
        // label. Measure the displayed stack before laying out any bubbles.
        _nameplates.Clear();
        if (show && !view.RemoteView && ShowingSignals()) {
            SignalTrack.MeasureName(camera, hero.transform, _nameplates, _self);
            foreach (var peer in _members.Values) {
                if (!peer.IsInLocalScene || peer.IsDead || !peer.PlayerContainer) continue;
                _cues.TryGetValue(peer, out var track);
                if (Settings.TeammateArrows) track ??= Track(peer);
                SignalTrack.MeasureName(camera, peer.PlayerContainer.transform, _nameplates, track);
            }
        }
        if (_self.Active) _self.Draw(show && !watching, camera, hero.transform, _nameplates,
            null, Color.white, false, _captionBounds);

        foreach (var peer in _members.Values) {
            _cues.TryGetValue(peer, out var track);
            if (track == null && (!Settings.TeammateArrows || !peer.IsInLocalScene || view.RemoteView)) continue;
            if (track != null && track.Visit != 0 && (track.SameRoom != peer.IsInLocalScene ||
                !CurrentVisit(peer, track.Visit))) track.Expire();

            var presented = camera;
            Transform body = null;
            if (view.RemoteView) {
                body = view.Presented(peer, out presented);
            } else if (peer.IsInLocalScene && !peer.IsDead && peer.PlayerObject && peer.PlayerObject.activeInHierarchy) {
                body = peer.PlayerObject.transform;
            }
            track ??= Track(peer);
            track.Draw(show && (body || view.RemoteView || !peer.IsInLocalScene), presented, body, view.RemoteView ? null : _nameplates,
                peer.Username, view.Cloaks.Identity(peer.Id), Settings.TeammateArrows, _captionBounds);
        }
    }
}
