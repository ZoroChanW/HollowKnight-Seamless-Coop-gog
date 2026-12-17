// Adapted from HKMultiplayerMOD (MIT, Yesid Robayo, 70c71082). See THIRD_PARTY.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GlobalEnums;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hkmp.Ui;

internal abstract class GameStyledMenu : MonoBehaviour {
    protected MenuScreen Screen;
    protected Font TitleFont;
    private GameObject _buttonTemplate;
    private RectTransform _content;
    private readonly Dictionary<int, GameObject> _pages = new();
    protected int CurrentPage { get; private set; }
    protected bool Busy { get; set; }

    protected static readonly System.Reflection.MethodInfo SetMenuState = typeof(UIManager).GetMethod(
        "SetMenuState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    protected static T CreateScreen<T>(UIManager ui, string name, string title) where T : GameStyledMenu {
        var extras = ui.extrasMenuScreen;
        var screenObject = Instantiate(extras.gameObject, extras.transform.parent);
        screenObject.name = name;
        screenObject.SetActive(false);
        var menu = screenObject.AddComponent<T>();
        menu.Screen = screenObject.GetComponent<MenuScreen>();
        menu.TitleFont = ui.mainMenuButtons.startButton.GetComponentInChildren<Text>(true).font;
        menu.Prepare(title);
        return menu;
    }

    private void Prepare(string title) {
        RemoveLocalization(gameObject);
        var cheat = transform.Find("CheatCodeListener");
        if (cheat != null) {
            Destroy(cheat.gameObject);
        }

        Screen.title.GetComponent<Text>().text = title;
        _content = (RectTransform) Screen.content.transform;
        var template = _content.GetComponentsInChildren<MenuButton>(true).First(b => b.name == "CreditsButton");
        _buttonTemplate = Instantiate(template.gameObject, transform);
        _buttonTemplate.SetActive(false);
        foreach (Transform child in _content) {
            Destroy(child.gameObject);
        }

        ConfigureVertical(_content.GetComponent<VerticalLayoutGroup>());
        // This clone owns per-page navigation. Discard the Extras list's delayed
        // restoration of the previously selected Back button on re-enable.
        if (TryGetComponent<MenuButtonList>(out var extrasList)) DestroyImmediate(extrasList);

        var back = Screen.controls.GetComponentInChildren<MenuButton>(true);
        BackButton = back;
        MakeCustom(back, UiManager.Label("back"), OnBack);
        back.cancelAction = CancelAction.CustomCancelAction;
        back.customCancelAction = _ => OnBack();
    }

    protected abstract void OnBack();

    protected GameObject NewPage(int page) {
        var pageObject = new GameObject($"Page{page}", typeof(RectTransform), typeof(VerticalLayoutGroup));
        pageObject.transform.SetParent(_content, false);
        ConfigureVertical(pageObject.GetComponent<VerticalLayoutGroup>());
        _pages[page] = pageObject;
        return pageObject;
    }

    protected void ShowPage(int page, bool instant = false) {
        if (instant || !gameObject.activeInHierarchy) {
            SwitchTo(page);
            return;
        }

        UIManager.instance.StartCoroutine(SwitchRoutine(page));
    }

    protected virtual void OnPageShowing(int page) {
    }

    private IEnumerator SwitchRoutine(int page) {
        Busy = true;
        var ui = UIManager.instance;
        yield return ui.StartCoroutine(ui.FadeOutCanvasGroup(Screen.content));
        SwitchTo(page);
        yield return ui.StartCoroutine(ui.FadeInCanvasGroup(Screen.content));
        Busy = false;
        SelectFirst();
    }

    protected MenuButton BackButton { get; private set; }

    private float _nextNavigationCheck;

    private void LateUpdate() {
        if (Time.unscaledTime < _nextNavigationCheck || Screen == null || !Screen.gameObject.activeInHierarchy) {
            return;
        }

        _nextNavigationCheck = Time.unscaledTime + 0.5f;
        UpdateNavigation();
    }

    private void UpdateNavigation() {
        if (!_pages.TryGetValue(CurrentPage, out var pageObject) || pageObject == null || !pageObject.activeInHierarchy) {
            return;
        }

        var items = pageObject.GetComponentsInChildren<Selectable>(false)
            .Where(item => item.IsInteractable() && item.transform is RectTransform)
            .Select(item => (Item: item, Center: CenterOf(item), Height: HeightOf(item)))
            .OrderByDescending(entry => entry.Center.y)
            .ToList();
        var rows = new List<List<(Selectable Item, Vector3 Center, float Height)>>();
        foreach (var entry in items) {
            var row = rows.Count > 0 ? rows[rows.Count - 1] : null;
            if (row != null && Mathf.Abs(row[0].Center.y - entry.Center.y) < Mathf.Max(row[0].Height, entry.Height) * 0.5f) {
                row.Add(entry);
            } else {
                rows.Add(new List<(Selectable, Vector3, float)> { entry });
            }
        }

        foreach (var row in rows) {
            row.Sort((a, b) => a.Center.x.CompareTo(b.Center.x));
        }

        var back = BackButton != null && BackButton.gameObject.activeInHierarchy && BackButton.IsInteractable() ? BackButton : null;
        for (var r = 0; r < rows.Count; r++) {
            var row = rows[r];
            for (var i = 0; i < row.Count; i++) {
                var x = row[i].Center.x;
                row[i].Item.navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i > 0 ? row[i - 1].Item : null,
                    selectOnRight = i < row.Count - 1 ? row[i + 1].Item : null,
                    selectOnUp = r > 0 ? Nearest(rows[r - 1], x) : null,
                    selectOnDown = r < rows.Count - 1 ? Nearest(rows[r + 1], x) : back
                };
            }
        }

        if (back != null) {
            back.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = rows.Count > 0 ? Nearest(rows[rows.Count - 1], CenterOf(back).x) : null
            };
        }
    }

    private static Selectable Nearest(List<(Selectable Item, Vector3 Center, float Height)> row, float x) {
        var best = row[0];
        foreach (var entry in row) {
            if (Mathf.Abs(entry.Center.x - x) < Mathf.Abs(best.Center.x - x)) {
                best = entry;
            }
        }

        return best.Item;
    }

    private static Vector3 CenterOf(Selectable item) {
        var rect = (RectTransform) item.transform;
        return rect.TransformPoint(rect.rect.center);
    }

    private static float HeightOf(Selectable item) {
        var rect = (RectTransform) item.transform;
        return Mathf.Abs(rect.rect.height * rect.lossyScale.y);
    }

    private void SwitchTo(int page) {
        CurrentPage = page;
        OnPageShowing(page);
        foreach (var pair in _pages) {
            pair.Value.SetActive(pair.Key == page);
        }

        Screen.defaultHighlight = FirstSelectable(page);
        if (Screen.gameObject.activeInHierarchy) {
            UpdateNavigation();
        }

        SelectFirst();
    }

    private Selectable FirstSelectable(int page) {
        if (!_pages.TryGetValue(page, out var pageObject)) {
            return null;
        }

        var all = pageObject.GetComponentsInChildren<Selectable>(false);
        // A reopened native canvas may still be fading in. Keep the upstream
        // first-row fallback during that transition. Only an empty roster uses Back.
        return all.FirstOrDefault(s => s.IsInteractable()) ?? all.FirstOrDefault() ?? BackButton;
    }

    protected void SelectFirst() {
        var first = FirstSelectable(CurrentPage);
        if (gameObject.activeInHierarchy && first != null && EventSystem.current != null) {
            EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
    }

    protected MenuButton AddButton(GameObject parent, string text, Action action, int fontSize = 0, float width = 0) {
        var buttonObject = Instantiate(_buttonTemplate, parent.transform, false);
        buttonObject.name = text;
        buttonObject.SetActive(true);
        var button = buttonObject.GetComponent<MenuButton>();
        MakeCustom(button, text, action);
        button.cancelAction = CancelAction.CustomCancelAction;
        button.customCancelAction = _ => OnBack();
        var nav = button.navigation;
        nav.mode = Navigation.Mode.Automatic;
        button.navigation = nav;
        if (fontSize > 0) {
            var label = buttonObject.GetComponentInChildren<Text>(true);
            label.fontSize = fontSize;
            if (width > 0) MenuLanguage.FitRow(width - 115, Mathf.Min(25, fontSize), label);
        }

        var element = buttonObject.AddComponent<LayoutElement>();
        element.preferredHeight = 84;
        if (width > 0) {
            element.preferredWidth = width;
        }

        return button;
    }

    protected static void SetButtonText(MenuButton button, string text) {
        var label = button.GetComponentInChildren<Text>(true);
        if (label != null) {
            label.supportRichText = false;
            label.text = text;
        }
    }

    protected Text AddText(GameObject parent, string text, int size) {
        var textObject = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        textObject.transform.SetParent(parent.transform, false);
        var label = textObject.GetComponent<Text>();
        label.supportRichText = false;
        label.font = TitleFont;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(1f, 1f, 1f, 0.9f);
        label.text = text;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        textObject.GetComponent<LayoutElement>().preferredHeight = size * 1.6f;
        return label;
    }

    protected static GameObject AddRow(GameObject parent, string name, float height, float spacing = 30) {
        var row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(parent.transform, false);
        row.GetComponent<LayoutElement>().preferredHeight = height;
        var layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = spacing;
        return row;
    }

    private static MenuOptionHorizontal _option;
    private static Action<int> _changed;

    private static bool _optionHooked;

    protected MenuOptionHorizontal AddOption(GameObject parent, string label, string[] values, int index,
        Action<int> changed) {
        var template = OptionTemplate();
        if (template == null) {
            MenuButton cycle = null;
            cycle = AddButton(parent, values[index], Cycle);
            void Cycle() {
                index = (index + 1) % values.Length;
                SetButtonText(cycle, values[index]);
                changed(index);
            }
            return null;
        }

        HookOptions();
        var wrapper = Instantiate(template.transform.parent.gameObject, parent.transform, false);
        wrapper.name = label;
        wrapper.SetActive(true);
        RemoveLocalization(wrapper);
        var element = wrapper.GetComponent<LayoutElement>() ?? wrapper.AddComponent<LayoutElement>();
        element.preferredHeight = 72;

        var option = wrapper.GetComponentInChildren<MenuOptionHorizontal>(true);
        foreach (var setting in option.GetComponents<MenuSetting>()) {
            DestroyImmediate(setting);
        }

        option.menuSetting = null;
        option.refreshListOnChange = null;
        option.localizeText = false;
        option.optionList = values;
        option.selectedOptionIndex = Mathf.Clamp(index, 0, values.Length - 1);
        option.cancelAction = CancelAction.CustomCancelAction;
        option.customCancelAction = _ => OnBack();
        var nav = option.navigation;
        nav.mode = Navigation.Mode.Automatic;
        option.navigation = nav;
        option.interactable = true;

        foreach (var text in option.GetComponentsInChildren<Text>(true)) {
            switch (text.name) {
                case "Label":
                    text.text = label;
                    break;
                case "Description":
                    text.text = string.Empty;
                    break;
            }
        }

        if (option.optionText != null) {
            option.optionText.text = values[option.selectedOptionIndex];
        }

        _option = option;
        _changed = changed;
        return option;
    }

    private static MenuOptionHorizontal _optionTemplate;

    private static MenuOptionHorizontal OptionTemplate() {
        if (_optionTemplate != null) {
            return _optionTemplate;
        }

        var screen = UIManager.instance != null ? UIManager.instance.gameOptionsMenuScreen : null;
        if (screen == null) {
            return null;
        }

        _optionTemplate = screen.GetComponentsInChildren<MenuOptionHorizontal>(true)
                              .FirstOrDefault(o => o.name == "CamShakePopupOption") ??
                          screen.GetComponentsInChildren<MenuOptionHorizontal>(true).FirstOrDefault();
        return _optionTemplate;
    }

    private static void HookOptions() {
        if (_optionHooked) {
            return;
        }

        _optionHooked = true;
        On.UnityEngine.UI.MenuOptionHorizontal.UpdateSetting += (orig, self) => {
            if (self == _option) {
                _changed(self.selectedOptionIndex);
                return;
            }

            orig(self);
        };
    }

    protected static void MakeCustom(MenuButton button, string text, Action action) {
        RemoveLocalization(button.gameObject);
        foreach (var trigger in button.GetComponents<EventTrigger>()) {
            DestroyImmediate(trigger);
        }

        button.buttonType = MenuButton.MenuButtonType.CustomSubmit;
        button.proceed = false;
        button.submitAction = _ => action();
        SetButtonText(button, text);
    }

    protected static void RemoveLocalization(GameObject root) {
        foreach (var localize in root.GetComponentsInChildren<AutoLocalizeTextUI>(true)) {
            DestroyImmediate(localize);
        }
    }

    private static void ConfigureVertical(VerticalLayoutGroup layout) {
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = 0f;
    }
}
