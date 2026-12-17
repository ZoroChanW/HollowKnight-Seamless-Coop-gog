using System;
using Hkmp.Ui.Resources;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hkmp.Ui.Component;

/// <inheritdoc cref="IInputComponent" />
internal class InputComponent : Component, IInputComponent {
    /// <summary>
    /// The default width of the component.
    /// </summary>
    protected const float DefaultWidth = 544f;

    /// <summary>
    /// The default height of the component.
    /// </summary>
    public const float DefaultHeight = 56f;

    /// <summary>
    /// The margin of the text with the borders of the component.
    /// </summary>
    private const float TextMargin = 5f;

    /// <summary>
    /// The background sprites.
    /// </summary>
    private readonly MultiStateSprite _bgSprite;

    /// <summary>
    /// The Unity InputField component. 
    /// </summary>
    protected readonly InputField InputField;

    internal Action Cancel;
    internal InputField Field => InputField;

    // HKMultiplayerMOD GameStyledMenu.AddInput and CancelToBack, MIT, Yesid Robayo.
    // Leave the separately sized in-game chat and its submit path alone.
    internal void StyleMenuField() {
        Image.sprite = null;
        Image.type = UnityEngine.UI.Image.Type.Simple;
        Image.color = new Color(0, 0, 0, .45f);
        Text.fontSize = 30;
        Text.alignment = TextAnchor.MiddleCenter;
        InputField.caretColor = Color.white;
        InputField.selectionColor = new Color(1, 1, 1, .25f);

        var underline = new GameObject("Underline", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform) underline.transform;
        rect.SetParent(GameObject.transform, false);
        rect.anchorMin = rect.pivot = Vector2.zero;
        rect.anchorMax = Vector2.right;
        rect.sizeDelta = new Vector2(0, 2f);
        var line = underline.GetComponent<Image>();
        line.raycastTarget = false;
        var idle = new Color(1, 1, 1, .48f);
        line.color = idle;
        var events = GameObject.GetComponent<EventTrigger>();
        events.triggers.RemoveAll(e => e.eventID is EventTriggerType.PointerEnter or EventTriggerType.PointerExit);
        AddEventTrigger(events, EventTriggerType.Cancel, data => {
            if (!InputField.isFocused) Cancel?.Invoke();
        });
        AddEventTrigger(events, EventTriggerType.Select, _ => line.color = Color.white);
        AddEventTrigger(events, EventTriggerType.Deselect, _ => line.color = idle);
        AddEventTrigger(events, EventTriggerType.PointerEnter, _ => line.color = Color.white);
        AddEventTrigger(events, EventTriggerType.PointerExit, _ => {
            if (EventSystem.current.currentSelectedGameObject != GameObject) line.color = idle;
        });
    }

    internal void MaskInput() => InputField.inputType = UnityEngine.UI.InputField.InputType.Password;

    /// <summary>
    /// The Unity Text component.
    /// </summary>
    protected readonly Text Text;

    /// <summary>
    /// The Unity Image component.
    /// </summary>
    protected readonly Image Image;

    /// <summary>
    /// Whether this input field is interactable.
    /// </summary>
    protected bool Interactable;

    /// <summary>
    /// The action to execute when the input changes.
    /// </summary>
    private Action<string> _onChange;

    public InputComponent(
        ComponentGroup componentGroup,
        Vector2 position,
        string defaultValue,
        string placeholderText,
        int characterLimit = 0,
        InputField.CharacterValidation characterValidation = InputField.CharacterValidation.None,
        InputField.OnValidateInput onValidateInput = null
    ) : this(
        componentGroup,
        position,
        new Vector2(DefaultWidth, DefaultHeight),
        defaultValue,
        placeholderText,
        TextureManager.InputFieldBg,
        Hkmp.Ui.Resources.FontManager.UIFontRegular,
        UiManager.NormalFontSize,
        characterLimit,
        characterValidation,
        onValidateInput
    ) {
    }

    public InputComponent(
        ComponentGroup componentGroup,
        Vector2 position,
        Vector2 size,
        string defaultValue,
        string placeholderText,
        MultiStateSprite bgSprite,
        Font font,
        int fontSize,
        int characterLimit = 0,
        InputField.CharacterValidation characterValidation = InputField.CharacterValidation.None,
        InputField.OnValidateInput onValidateInput = null,
        Func<GameObject, InputField> createField = null
    ) : base(componentGroup, position, size) {
        _bgSprite = bgSprite;

        Interactable = true;

        // Create background image
        Image = GameObject.AddComponent<Image>();
        Image.sprite = bgSprite.Neutral;
        Image.type = Image.Type.Sliced;

        var placeholder = new GameObject();
        placeholder.AddComponent<RectTransform>().sizeDelta = size;
        var placeholderTextComponent = placeholder.AddComponent<Text>();
        placeholderTextComponent.text = placeholderText;
        placeholderTextComponent.font = font;
        placeholderTextComponent.fontSize = fontSize;
        placeholderTextComponent.alignment = TextAnchor.MiddleCenter;
        // Make the color white with opacity so it is clearly different from inputted text
        placeholderTextComponent.color = new Color(1f, 1f, 1f, 0.5f);

        // Set the transform parent to the InputComponent gameObject
        placeholder.transform.SetParent(GameObject.transform, false);
        Object.DontDestroyOnLoad(placeholder);

        var textObject = new GameObject();
        textObject.AddComponent<RectTransform>().sizeDelta = size - new Vector2(TextMargin * 2f, 0f);
        Text = textObject.AddComponent<Text>();
        Text.supportRichText = false;
        Text.text = defaultValue;
        Text.font = font;
        Text.fontSize = fontSize;
        Text.alignment = TextAnchor.MiddleCenter;
        Text.color = Color.white;

        // Set the transform parent to the InputComponent gameObject
        textObject.transform.SetParent(GameObject.transform, false);

        Object.DontDestroyOnLoad(textObject);

        // Create the actual inputField component
        InputField = createField == null ? GameObject.AddComponent<InputField>() : createField(GameObject);
        InputField.targetGraphic = Image;
        InputField.placeholder = placeholderTextComponent;
        InputField.textComponent = Text;
        InputField.text = defaultValue;
        InputField.characterValidation = characterValidation;
        InputField.characterLimit = characterLimit;

        if (onValidateInput != null) {
            InputField.onValidateInput += onValidateInput;
        }

        InputField.shouldActivateOnSelect = false;
        InputField.onValueChanged.AddListener(value => { _onChange?.Invoke(value); });

        var eventTrigger = GameObject.AddComponent<EventTrigger>();

        AddEventTrigger(eventTrigger, EventTriggerType.PointerEnter, data => {
            if (Interactable) {
                Image.sprite = bgSprite.Hover;
            }
        });
        AddEventTrigger(eventTrigger, EventTriggerType.PointerExit, data => {
            if (Interactable) {
                Image.sprite = bgSprite.Neutral;
            }
        });
        AddEventTrigger(eventTrigger, EventTriggerType.PointerDown, data => {
            if (Interactable) {
                if (Image.type == UnityEngine.UI.Image.Type.Sliced) Image.sprite = bgSprite.Active;
            }
        });
    }

    /// <summary>
    /// Sets the alpha value of the text.
    /// </summary>
    /// <param name="alpha">The float alpha.</param>
    protected void SetTextAlpha(float alpha) {
        var color = Text.color;
        color.a = alpha;
        Text.color = color;
    }

    /// <inheritdoc />
    public void SetInteractable(bool interactable) {
        Interactable = interactable;

        InputField.interactable = interactable;

        if (interactable) {
            Image.sprite = _bgSprite.Neutral;
            SetTextAlpha(1f);
        } else {
            Image.sprite = _bgSprite.Disabled;
            SetTextAlpha(NotInteractableOpacity);
        }
    }

    /// <inheritdoc />
    public virtual void SetInput(string input) {
        InputField.text = input;
    }

    /// <inheritdoc />
    public virtual string GetInput() {
        return InputField.text;
    }

    /// <inheritdoc />
    public void SetOnChange(Action<string> onChange) {
        _onChange = onChange;
    }
}
