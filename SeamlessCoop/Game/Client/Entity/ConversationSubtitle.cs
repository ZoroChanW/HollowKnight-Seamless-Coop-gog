// Adapted from HKMultiplayerMOD f982e76b (MIT, Yesid Robayo). See THIRD_PARTY.md.
using UnityEngine;
using UnityEngine.UI;

namespace Hkmp.Game.Client.Entity;

internal sealed class ConversationSubtitle : MonoBehaviour {
    private const float FadeSpeed = 6f;

    // The native card destroys itself on Done. Keep receiving pages so an
    // ongoing conversation can resume without covering the local instructions.
    internal static PromptMarker Prompt { get; set; }
    internal static PlayMakerFSM Shop { private get; set; }
    internal static GameObject ItemCard { private get; set; }
    internal static bool CardVisible => ItemCard && ItemCard.activeInHierarchy;

    private static ConversationSubtitle _instance;
    private Text _name;
    private Text _body;
    private CanvasGroup _group;
    private RectTransform _backdrop;
    private bool _visible;

    public static void Show(string playerName, string text) {
        if (_instance == null) {
            Create();
        }

        _instance._name.text = playerName;
        _instance._body.text = text;
        _instance._visible = true;
    }

    private void Place() {
        // The living body can be on a different floor from the camera.
        // Keep the lower controls clear for both voluntary and death views.
        var camera = GameCameras.instance ? GameCameras.instance.mainCamera : null;
        var hero = HeroController.instance;
        var high = camera && (Ui.SessionMenu.Spectator?.ShowingSpectatorControls == true ||
            hero && camera.WorldToViewportPoint(hero.transform.position).y < 0.33f);
        // The native shop leaves the left side free below the Geo counter.
        // Keep the other Knight's page legible without covering prices or buttons.
        var shop = Shop && Shop.isActiveAndEnabled && Shop.ActiveStateName != "Idle";
        var anchor = shop ? Vector2.up : new Vector2(0.5f, high ? 1f : 0f);
        if (_backdrop.pivot != anchor)
            _backdrop.anchorMin = _backdrop.anchorMax = _backdrop.pivot = anchor;
        var size = shop ? new Vector2(660f, 318f) : new Vector2(1040f, 194f);
        if (_backdrop.sizeDelta != size) _backdrop.sizeDelta = size;
        if (shop) {
            _backdrop.anchoredPosition = new Vector2(24f, -192f);
            return;
        }
        var top = 128f;
        if (high && Prompt && Prompt.isActiveAndEnabled) {
            // A tall NPC can raise LISTEN into the upper caption after the
            // page has opened. Move the caption below the native marker.
            var point = camera.WorldToViewportPoint(Prompt.transform.position);
            var height = ((RectTransform) _backdrop.parent).rect.height;
            var fromTop = (1f - point.y) * height;
            if (point.x > 0.15f && point.x < 0.85f && fromTop > 0f && fromTop < top + _backdrop.rect.height)
                top = Mathf.Max(top, fromTop + 68f);
        }
        _backdrop.anchoredPosition = new Vector2(0f, high ? -top : 28f);
    }

    public static void Hide() {
        if (_instance != null) {
            _instance._visible = false;
        }
    }

    private static void Create() {
        var root = new GameObject("Seamless Conversation", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 505;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);

        var background = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(root.transform, false);
        var backgroundRect = (RectTransform) background.transform;
        var image = background.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0.78f);
        image.raycastTarget = false;

        var font = Ui.Resources.FontManager.UIFontRegular;
        var name = CreateText("Speaker", background.transform, font, 28, new Color(0.85f, 0.85f, 0.85f),
            TextAnchor.MiddleCenter, new Vector2(0f, 1f), Vector2.one, new Vector2(30f, -44f), new Vector2(-30f, -4f));
        var body = CreateText("Body", background.transform, font, 34, Color.white, TextAnchor.UpperCenter,
            Vector2.zero, Vector2.one, new Vector2(30f, 10f), new Vector2(-30f, -46f));

        _instance = root.AddComponent<ConversationSubtitle>();
        _instance._backdrop = backgroundRect;
        _instance._name = name;
        _instance._body = body;
        _instance._group = root.GetComponent<CanvasGroup>();
        _instance._group.alpha = 0f;
        _instance._group.blocksRaycasts = false;
        _instance._group.interactable = false;
    }

    private static Text CreateText(string objectName, Transform parent, Font font, int size, Color color, TextAnchor anchor,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax) {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text), typeof(Shadow));
        textObject.transform.SetParent(parent, false);
        var rect = (RectTransform) textObject.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        var text = textObject.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = anchor;
        text.color = color;
        text.supportRichText = false;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 24;
        text.resizeTextMaxSize = size;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        textObject.GetComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private void Update() {
        if (_visible) Place();
        var target = _visible ? 1f : 0f;
        var gm = global::GameManager.instance;
        _group.alpha = CardVisible || gm && gm.isPaused
            ? 0f
            : Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime * FadeSpeed);
    }
}
