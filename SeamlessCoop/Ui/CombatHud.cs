// Adapted from HKMultiplayerMOD FriendlyDuel.UpdateHud / ShowHud (MIT, Yesid Robayo,
// a0dfef8). Use the existing HKMP canvas, localized room roster and native mask HUD.
using System.Linq;
using Hkmp.Game.Client.Entity;
using Hkmp.Networking.Packet.Data;
using Hkmp.Ui.Component;
using UnityEngine;
using UnityEngine.UI;
using static Hkmp.Ui.UiManager;

namespace Hkmp.Ui;

internal static class CombatHud {
    private static TextComponent _label;
    private static string _shown, _winner;
    private static byte _outcome;
    private static float _until, _nextRefresh;
    private const float ResultSeconds = 4f;
    private static bool _localWinner;
    private static CanvasGroup _banner;
    private static Text _headline, _victor;

    internal static void Clear() {
        _outcome = 0;
        _winner = null;
        _localWinner = false;
        _nextRefresh = 0;
        HideBanner();
        Show(null);
    }

    internal static void Result(byte outcome, string winner, bool localWinner = false) {
        _outcome = outcome;
        _winner = winner;
        _localWinner = outcome == 1 && localWinner;
        _until = Time.unscaledTime + ResultSeconds;
        _nextRefresh = 0;
    }

    internal static string Response(byte state) => Label(state switch {
        1 => "combatAccepted",
        2 => "combatDeclined",
        3 => "combatEliminated",
        _ => "combatWaiting"
    });

    internal static void Tick() {
        var combat = KnightCombat.Instance;
        var now = Time.unscaledTime;
        if (_outcome != 0 && now >= _until) Clear();
        if (_outcome == 0 && !combat.Pending && !combat.Playing && !combat.Eliminated && combat.Countdown <= 0) {
            Show(null);
            return;
        }
        if (ObservationClient.Instance?.Partners.HideWorldNames == true) {
            HideBanner();
            Show(null);
            return;
        }
        if (_outcome is 1 or 2 && combat.MatchId == 0) {
            Show(null);
            ShowBanner(now);
            return;
        }
        HideBanner();
        if (now < _nextRefresh) return;
        _nextRefresh = now + .1f;
        if (combat.Pending) {
            if (combat.CanReply) {
                Show(Label("combatQuestion", combat.Inviter, combat.SecondsLeft) + "\n" + Label("combatReplyHint"));
            } else {
                var roster = combat.Roster.ToArray();
                if (roster.Length == 2 && roster.Any(member => member.State == (byte) Entry.Pending)) {
                    var other = roster.First(member => member.State == (byte) Entry.Pending);
                    Show(Label("combatWaitingFor", other.Name, combat.SecondsLeft));
                    return;
                }
                var groups = roster.GroupBy(member => member.State).OrderBy(group => group.Key)
                    .Select(group => Label("combatGroup", Response(group.Key), string.Join(", ", group.Select(m => m.Name))));
                Show(Label("combatPending", combat.SecondsLeft) + "\n" + string.Join("\n", groups));
            }
        } else if (combat.Countdown > 0) {
            Show(Label("combatCountdown", combat.Countdown));
        } else if (combat.Eliminated) {
            Show(Label("combatWatching", combat.AliveCount));
        } else if (combat.Playing) {
            Show(Label("combatPlaying", combat.AliveCount, MatchView.AvailableSoul, Combat.Capacity));
        } else {
            Show(_outcome switch {
                3 => Label("combatCancelled"),
                4 => Label("combatTooFew"),
                5 => Label("combatLeft"),
                6 => Label("combatUnavailable"),
                _ => null
            });
        }
    }

    // FriendlyDuel.BuildHud's two lines on the existing HKMP canvas. Only
    // borrow the native flourish, with no menu, selection or input handlers.
    private static void ShowBanner(float now) {
        if (!_banner) {
            var root = new GameObject("Match result", typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform) root.transform;
            rect.SetParent(UiGameObject.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .81f);
            _banner = root.GetComponent<CanvasGroup>();
            _banner.blocksRaycasts = _banner.interactable = false;
            var extras = global::UIManager.instance.extrasMenuScreen;
            var line = new GameObject("Fleur", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            line.transform.SetParent(rect, false);
            line.sprite = extras.transform.Find("TopFleur").GetComponent<Image>().sprite;
            line.rectTransform.sizeDelta = new Vector2(560f, 48f);
            line.preserveAspect = true;
            line.raycastTarget = false;
            _headline = ResultText("Heading", 62f, 66);
            _victor = ResultText("Winner", -54f, 44);
        }
        if (!_banner.gameObject.activeSelf || now >= _nextRefresh) {
            _nextRefresh = now + .1f;
            _headline.text = Label(_outcome == 2 ? "combatDraw" : _localWinner ? "combatVictory" : "combatOver");
            _headline.color = _localWinner ? new Color(1f, .91f, .70f) : Color.white;
            _victor.text = _outcome == 1 && !string.IsNullOrEmpty(_winner) ? Label("combatWinner", _winner) : "";
            _banner.gameObject.SetActive(true);
        }
        var remaining = _until - now;
        var enter = Mathf.SmoothStep(0f, 1f, (ResultSeconds - remaining) / .25f);
        _banner.alpha = enter * Mathf.SmoothStep(0f, 1f, remaining / .5f);
        _banner.transform.localScale = Vector3.one * Mathf.Lerp(.90f, 1f, enter);
    }

    private static Text ResultText(string name, float y, int size) {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
        obj.transform.SetParent(_banner.transform, false);
        var text = obj.GetComponent<Text>();
        text.rectTransform.anchoredPosition = new Vector2(0f, y);
        text.rectTransform.sizeDelta = new Vector2(880f, size * 1.5f);
        text.font = Resources.FontManager.UIFontRegular;
        text.alignment = TextAnchor.MiddleCenter;
        text.supportRichText = text.raycastTarget = false;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 26;
        text.resizeTextMaxSize = text.fontSize = size;
        obj.GetComponent<Outline>().effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private static void HideBanner() {
        if (_banner && _banner.gameObject.activeSelf) _banner.gameObject.SetActive(false);
    }

    private static void Show(string text) {
        if (_shown == text) return;
        _shown = text;
        if (text == null) {
            _label?.SetActive(false);
            return;
        }

        // Keep the native Soul / masks and the lower spectator controls clear.
        if (_label == null) {
            _label = new TextComponent(new ComponentGroup(), new Vector2(1240, 1000), new Vector2(1160, 60),
                string.Empty, 26);
            _label.UsePlainText();
        }
        _label.SetText(text);
        _label.SetActive(true);
    }
}
