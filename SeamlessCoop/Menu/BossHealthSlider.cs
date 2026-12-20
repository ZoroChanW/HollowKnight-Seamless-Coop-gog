using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hkmp.Menu;

// Keep the native option in the navigation graph. Only the track handles a
// pointer drag. Never clone the volume control's mixer or its event listeners.
internal sealed class BossHealthSlider : Slider, IPointerClickHandler {
    internal System.Action<int> Commit;

    internal static BossHealthSlider Attach(MenuOptionHorizontal row, int min, int max) {
        Ui.MenuLanguage.FitRow(480f, 28, row.transform.Find("Label").GetComponent<Text>());
        Ui.MenuLanguage.FitRow(152f, 32, row.optionText);

        var root = new GameObject("Track", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)root.transform;
        rect.SetParent(row.transform, false);
        rect.sizeDelta = new Vector2(292f, 60f);
        rect.anchoredPosition = new Vector2(155f, 0f);
        root.GetComponent<Image>().color = Color.clear;
        Image Part(string name, float width, float height) {
            var part = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            part.rectTransform.SetParent(rect, false);
            part.rectTransform.sizeDelta = new Vector2(width, height);
            part.raycastTarget = false;
            return part;
        }

        var rail = Part("Rail", rect.sizeDelta.x, 4f);
        rail.color = new Color(1f, 1f, 1f, .32f);
        // Slider stretches the fill and handle anchors vertically across the
        // full pointer target. Keep the painted track as thin as the rail.
        var fill = Part("Fill", 0f, 4f - rect.sizeDelta.y);
        // The native knob includes transparent padding. Keep its artwork at
        // game size without enlarging the drag hit area over nearby values.
        var thumb = new GameObject("Thumb", typeof(RectTransform)).GetComponent<RectTransform>();
        thumb.SetParent(rect, false);
        thumb.sizeDelta = new Vector2(12f, 0f);
        var handle = Part("Handle", 14f, 32f);
        handle.rectTransform.SetParent(thumb, false);
        var audio = UIManager.instance.masterSlider;
        var volume = audio ? audio.GetComponentInChildren<Slider>(true) : null;
        if (volume && volume.handleRect && volume.handleRect.TryGetComponent<Image>(out var knob) && knob.sprite) {
            handle.sprite = knob.sprite;
            handle.rectTransform.sizeDelta = knob.rectTransform.rect.size;
        }

        var slider = root.AddComponent<BossHealthSlider>();
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.targetGraphic = handle;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = thumb;
        slider.wholeNumbers = true;
        slider.minValue = min;
        slider.maxValue = max;
        return slider;
    }

    public override void OnPointerDown(PointerEventData eventData) {
        if (!IsInteractable() || eventData.button != PointerEventData.InputButton.Left) return;
        GetComponentInParent<MenuOptionHorizontal>().Select();
        base.OnPointerDown(eventData);
    }

    // Preview while dragging, then send a single projection to the whole session.
    public override void OnPointerUp(PointerEventData eventData) {
        base.OnPointerUp(eventData);
        if (IsInteractable() && eventData.button == PointerEventData.InputButton.Left) Commit((int)value);
    }

    // Consume the release so a drag cannot also advance the parent option.
    public void OnPointerClick(PointerEventData eventData) { }
}
