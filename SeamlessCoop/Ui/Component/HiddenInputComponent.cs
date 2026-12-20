using Hkmp.Ui.Resources;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hkmp.Ui.Component;

/// <summary>
/// An input component that is hidden until the user clicks on it.
/// </summary>
internal class HiddenInputComponent : InputComponent {
    /// <summary>
    /// The text that appears when the input is hidden.
    /// </summary>
    private static string HiddenText => UiManager.Label("hidden");

    /// <summary>
    /// String that stores the current input if it is not displayed.
    /// </summary>
    private string _currentInput;

    /// <summary>
    /// Whether the input is hidden.
    /// </summary>
    private bool _isHidden;

    protected HiddenInputComponent(
        ComponentGroup componentGroup,
        Vector2 position,
        string defaultValue,
        string placeholderText,
        int fontSize,
        InputField.CharacterValidation characterValidation = InputField.CharacterValidation.None
    ) : this(
        componentGroup,
        position,
        new Vector2(DefaultWidth, DefaultHeight),
        defaultValue,
        placeholderText,
        TextureManager.InputFieldBg,
        Hkmp.Ui.Resources.FontManager.UIFontRegular,
        fontSize,
        characterValidation
    ) {
    }

    private HiddenInputComponent(
        ComponentGroup componentGroup,
        Vector2 position,
        Vector2 size,
        string defaultValue,
        string placeholderText,
        MultiStateSprite bgSprite,
        Font font,
        int fontSize,
        InputField.CharacterValidation characterValidation = InputField.CharacterValidation.None
    ) : base(
        componentGroup,
        position,
        size,
        defaultValue,
        placeholderText,
        bgSprite,
        font,
        fontSize,
        0,
        characterValidation
    ) {
        _isHidden = true;
        SetInput(defaultValue);
        var events = GameObject.GetComponent<EventTrigger>();
        events.triggers.Clear();
        void Edit(BaseEventData _) {
            if (!Interactable || !_isHidden) return;
            _isHidden = false;
            InputField.text = _currentInput;
            SetTextAlpha(1f);
        }

        AddEventTrigger(events, EventTriggerType.PointerDown, Edit);
        AddEventTrigger(events, EventTriggerType.Submit, Edit);
        AddEventTrigger(events, EventTriggerType.Deselect, _ => Conceal());
        InputField.onEndEdit.AddListener(_ => Conceal());
    }

    private void Conceal() {
        if (_isHidden) return;
        _currentInput = InputField.text;
        _isHidden = true;
        RefreshMask();
    }

    internal void RefreshMask() {
        if (!_isHidden) return;
        InputField.text = string.IsNullOrEmpty(_currentInput) ? string.Empty : HiddenText;
        SetTextAlpha(NotInteractableOpacity);
    }

    public override void SetInput(string input) {
        _currentInput = input ?? string.Empty;
        if (_isHidden) RefreshMask();
        else InputField.text = _currentInput;
    }

    public override string GetInput() {
        return _isHidden ? _currentInput : InputField.text;
    }
}
