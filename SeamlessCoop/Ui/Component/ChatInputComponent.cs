using System;
using Hkmp.Networking.Packet.Data;
using Hkmp.Ui.Resources;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hkmp.Ui.Component;

/// <summary>
/// An input component specifically for the chat.
/// </summary>
internal class ChatInputComponent : InputComponent {
    internal bool Composing => ((ChatInputField) InputField).Composing;

    /// <summary>
    /// Action that is executed when the user submits the input field.
    /// </summary>
    public event Action<string> OnSubmit;

    public ChatInputComponent(
        ComponentGroup componentGroup,
        Vector2 position,
        Vector2 size,
        int fontSize
    ) : base(
        componentGroup,
        position,
        size,
        "",
        "",
        TextureManager.InputFieldBg,
        Hkmp.Ui.Resources.FontManager.UIFontRegular,
        fontSize,
        ChatMessage.MaxMessageLength,
        createField: root => root.AddComponent<ChatInputField>()
    ) {
        // The native CJK font's line can exceed the 30-unit chat background.
        // With no generated line uGUI skips both caret and IME window placement.
        // SingleLine keeps horizontal scrolling in InputField.UpdateLabel.
        Text.alignment = TextAnchor.MiddleLeft;
        Text.verticalOverflow = VerticalWrapMode.Overflow;
        Text.horizontalOverflow = HorizontalWrapMode.Overflow;
        InputField.lineType = InputField.LineType.SingleLine;
        InputField.customCaretColor = true;
        InputField.caretColor = Color.white;
        InputField.caretWidth = 2;
        InputField.caretBlinkRate = 0;
        InputField.selectionColor = new Color(1, 1, 1, .25f);
        InputField.onValidateInput += (_, _, value) => char.IsControl(value) ? '\0' : value;
        InputField.onSubmit.AddListener(value => OnSubmit?.Invoke(value));
    }

    // PartyChat.Close, HKMultiplayerMOD 999e9563 (MIT, Yesid Robayo).
    internal void ClearFocus() {
        InputField.DeactivateInputField();
        InputField.text = string.Empty;
        var events = EventSystem.current;
        if (events != null && events.currentSelectedGameObject == InputField.gameObject)
            events.SetSelectedGameObject(null);
    }

    /// <summary>
    /// Focus the input field.
    /// </summary>
    public void Focus() {
        InputField.ActivateInputField();
    }
}

/// <summary>
/// Keep native editing, scrolling and caret projection. While the IME owns
/// navigation and confirmation, only committed character events edit chat.
/// </summary>
internal sealed class ChatInputField : InputField {
    private readonly Event _key = new();
    private string _composition = string.Empty;
    private bool _holdingConfirmation;

    // Windows can clear the composition and deliver Return before or after
    // the committed characters in the very same frame. Sample through LateUpdate
    // so both the event system and ChatBox see the same transition.
    internal bool Composing => _holdingConfirmation || !string.IsNullOrEmpty(_composition) ||
                               !string.IsNullOrEmpty(Input.compositionString);

    public override void OnUpdateSelected(BaseEventData eventData) {
        if (!isFocused || !Composing) {
            base.OnUpdateSelected(eventData);
            return;
        }

        // KeyPressed would submit on Return or revert the whole draft on Esc.
        // Drain the same uGUI queue once. Never append the preedit string.
        var composition = Input.compositionString;
        var changed = _composition != composition;
        while (Event.PopEvent(_key)) {
            var value = _key.character;
            if (_key.rawType != EventType.KeyDown || char.IsControl(value) || char.IsSurrogate(value)) continue;

            if (string.IsNullOrEmpty(composition)) {
                Append(value);
            } else {
                // A Korean syllable can commit while the next is already being
                // composed. uGUI's public selection includes the preedit length,
                // so only the underlying indices are valid in the saved draft.
                var start = System.Math.Min(m_CaretPosition, m_CaretSelectPosition);
                var end = System.Math.Max(m_CaretPosition, m_CaretSelectPosition);
                if (start == end && text.Length >= characterLimit) continue;
                text = text.Remove(start, end - start).Insert(start, value.ToString());
                m_CaretPosition = m_CaretSelectPosition = start + 1;
            }

            changed = true;
        }

        if (changed) UpdateLabel();
        eventData.Use();
    }

    protected override void LateUpdate() {
        // PartyChat.Update, HKMultiplayerMOD 09e8ae30 (MIT, Yesid Robayo).
        // Recover a click outside the field without taking another menu's focus
        // or letting SelectAll replace the player's draft on the next key.
        var events = EventSystem.current;
        var restore = !isFocused && Application.isFocused && events != null &&
                      (events.currentSelectedGameObject == null || events.currentSelectedGameObject == gameObject);
        if (restore) ActivateInputField();
        base.LateUpdate();
        if (!isFocused) return;
        if (restore && text.Length > 0) MoveTextEnd(false);

        _holdingConfirmation = Composing &&
            (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Escape));
        _composition = Input.compositionString;
    }

    public override void Rebuild(CanvasUpdate update) {
        base.Rebuild(update);
        if (update != CanvasUpdate.LatePreRender || !isFocused || !Application.isFocused ||
            Application.platform != RuntimePlatform.WindowsPlayer) return;

        // The Windows candidate popup can open above the bottom-of-line
        // position from GenerateCaret, covering the preedit. Keep its actual
        // scrolling X, but anchor above this overlay's input line.
        var field = textComponent.rectTransform;
        var top = field.TransformPoint(new Vector3(0, field.rect.yMax)).y;
        var cursor = Input.compositionCursorPos;
        cursor.y = Screen.height - top - field.rect.height * 0.5f;
        Input.compositionCursorPos = cursor;
    }

    protected override void OnDisable() {
        _holdingConfirmation = false;
        _composition = string.Empty;
        base.OnDisable();
    }
}
