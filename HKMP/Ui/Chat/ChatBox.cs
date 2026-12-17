using System;
using GlobalEnums;
using Hkmp.Api.Client;
using Hkmp.Game.Client.Entity;
using Hkmp.Game.Settings;
using Hkmp.Imports;
using Hkmp.Ui.Component;
using Hkmp.Ui.Resources;
using Hkmp.Util;
using UnityEngine;
using UnityEngine.UI;
using Logger = Hkmp.Logging.Logger;
using Object = UnityEngine.Object;

namespace Hkmp.Ui.Chat;

/// <summary>
/// The message box in the bottom left of the screen that shows information related to HKMP.
/// </summary>
internal class ChatBox : IChatBox {
    /// <summary>
    /// The maximum number of retained chat lines.
    /// </summary>
    private const int MaxMessages = 20;

    /// <summary>
    /// The maximum number of messages shown when chat is opened.
    /// </summary>
    private const int MaxShownMessages = 5;
    private float _dialogueOffset;

    /// <summary>
    /// The maximum width of the chat input and chat box.
    /// </summary>
    private const float ChatWidth = 500f;

    /// <summary>
    /// Margin for text to make sure it fits within the box and doesn't get cut off by Unity.
    /// </summary>
    private const float TextMargin = 10f;

    /// <summary>
    /// The height of messages.
    /// </summary>
    private const float MessageHeight = 25f;

    /// <summary>
    /// The margin of the chat box with the bottom of the screen.
    /// </summary>
    private const float BoxInputMargin = 30f;

    /// <summary>
    /// The height of the chat input.
    /// </summary>
    private const float InputHeight = 30f;

    /// <summary>
    /// The margin of the chat input with the bottom of the screen.
    /// </summary>
    private const float InputMarginBottom = 20f;

    /// <summary>
    /// The margin of the chat with the left side of the screen.
    /// </summary>
    private const float MarginLeft = 25f;

    /// <summary>
    /// The size of new message added to the chat box.
    /// </summary>
    public static Vector2 MessageSize;

    /// <summary>
    /// Text generation settings used to figure out the width of to-be created text.
    /// </summary>
    private static TextGenerationSettings _textGenSettings;

    /// <summary>
    /// The component group of this chat box and all messages in it.
    /// </summary>
    private readonly ComponentGroup _chatBoxGroup;
    private readonly ComponentGroup _history;

    /// <summary>
    /// Text generator used to figure out the width of to-be created text.
    /// </summary>
    private readonly TextGenerator _textGenerator;

    /// <summary>
    /// Array containing the latest messages.
    /// </summary>
    private readonly ChatMessage[] _messages;

    /// <summary>
    /// The chat input component.
    /// </summary>
    private readonly ChatInputComponent _chatInput;

    /// <summary>
    /// Whether the chat is currently open.
    /// </summary>
    private bool _isOpen;
    internal bool IsOpen => _isOpen;
    internal bool HoldsMovement => _watching || _isOpen;

    /// <summary>
    /// Event that is called when the user submits a message in the chat input.
    /// </summary>
    public event Action<string> ChatInputEvent;

    /// <summary>
    /// Construct the chat box in the given group and with the given mod settings.
    /// </summary>
    /// <param name="chatBoxGroup">The component group it should be in.</param>
    /// <param name="modSettings">The current mod settings.</param>
    public ChatBox(ComponentGroup chatBoxGroup, ModSettings modSettings) {
        _chatBoxGroup = chatBoxGroup;
        _history = new ComponentGroup(true, chatBoxGroup);

        _textGenerator = new TextGenerator();

        _messages = new ChatMessage[MaxMessages];

        _chatInput = new ChatInputComponent(
            chatBoxGroup,
            new Vector2(ChatWidth / 2f + MarginLeft, InputMarginBottom + InputHeight / 2f),
            new Vector2(ChatWidth, InputHeight),
            UiManager.ChatFontSize
        );
        _chatInput.SetActive(false);
        _chatInput.OnSubmit += chatInput => {
            if (chatInput.Length > 0) {
                ChatInputEvent?.Invoke(chatInput);
            }

            HideChatInput();
        };

        _isOpen = false;

        // Calculate these values beforehand so we can use them for each message
        MessageSize = new Vector2(ChatWidth + TextMargin, MessageHeight);
        _textGenSettings = new TextGenerationSettings {
            font = Hkmp.Ui.Resources.FontManager.UIFontRegular,
            color = Color.white,
            fontSize = UiManager.ChatFontSize,
            lineSpacing = 1,
            richText = false,
            scaleFactor = 1,
            fontStyle = FontStyle.Normal,
            textAnchor = TextAnchor.LowerLeft,
            alignByGeometry = false,
            resizeTextForBestFit = false,
            resizeTextMinSize = 10,
            resizeTextMaxSize = 40,
            updateBounds = false,
            verticalOverflow = VerticalWrapMode.Overflow,
            horizontalOverflow = HorizontalWrapMode.Wrap,
            generationExtents = MessageSize,
            pivot = new Vector2(0.5f, 0.5f),
            generateOutOfBounds = false
        };

        // Register the update event so we can check key binds
        MonoBehaviourUtil.Instance.OnUpdateEvent += () => CheckKeyBinds(modSettings);
    }

    // Adapted from PartyChat.CanType, HKMultiplayerMOD 999e9563 (MIT, Yesid Robayo).
    private static bool CanType() {
        var hero = HeroController.instance;
        var gm = GameManager.instance;
        var pd = PlayerData.instance;
        var sitting = pd != null && pd.atBench && hero != null && hero.controlReqlinquished;
        return hero != null && gm != null && !gm.isPaused && !hero.cState.transitioning && !hero.cState.dead &&
               gm.gameState == GameState.PLAYING && (sitting || hero.acceptingInput && !hero.controlReqlinquished);
    }

    private void CheckKeyBinds(ModSettings modSettings) {
        if (!_chatBoxGroup.IsActive()) {
            HideChatInput();
            return;
        }

        // The native speaker name occupies the lower left. Move only the
        // transient lines, including any that arrived before the first page.
        var gm = GameManager.instance;
        var showHistory = !gm || !gm.isPaused;
        if (_history.IsActive() != showHistory) _history.SetActive(showHistory);

        var offset = ObservationClient.Instance?.Partners.LocalDialogueVisible == true ? 108f : 0f;
        if (_dialogueOffset != offset) {
            var move = Vector2.up * (offset - _dialogueOffset);
            foreach (var message in _messages) message?.Move(move);
            _dialogueOffset = offset;
        }

        if (_isOpen) {
            var cancel = InputHandler.Instance.inputActions.pause.WasPressed || Input.GetKeyDown(KeyCode.Escape);
            if (!CanType() || cancel && !_chatInput.Composing) {
                HideChatInput();
            }
        } else if (modSettings.Keybinds.OpenChat.WasPressed && CanType()) {
            var uiManager = UIManager.instance;
            if (uiManager == null) {
                Logger.Debug("Could not open chat, UIM is null");
                return;
            }

            var uiState = uiManager.uiState;
            if (uiState != UIState.PLAYING && uiState != UIState.MAIN_MENU_HOME) {
                Logger.Debug($"Could not open chat, UI state is incorrect: {uiState}");
                return;
            }
            
            var heroController = HeroController.instance;
            if (heroController != null && heroController.cState.nailCharging) {
                Logger.Debug("Could not open chat, player is charging nail");
                return;
            }

            if (IsInventoryOpen()) {
                Logger.Debug("Could not open chat, inventory is open");
                return;
            }
            
            if (IsGodHomeMenuOpen()) {
                Logger.Debug("Could not open chat, GodHome menu is open");
                return;
            }
            
            foreach (var selectable in Selectable.allSelectablesArray) {
                var inputField = selectable.gameObject.GetComponent<InputField>();
                if (inputField && inputField.isFocused) {
                    Logger.Debug("Could not open chat, another input field is focused currently");
                    return;
                }
            }

            _isOpen = true;

            for (var i = 0; i < MaxMessages; i++) {
                _messages[i]?.OnChatToggle(true);
            }

            _chatInput.SetActive(true);
            _chatInput.Focus();

            InputHandler.Instance.StopMouseInput();
            InputHandler.Instance.PreventPause();
            UpdateHeroActions();
            DebugMod.SetLockKeyBinds(true);
        }
    }

    /// <summary>
    /// Hide the chat input component.
    /// </summary>
    internal void HideChatInput() {
        if (!_isOpen) return;
        _isOpen = false;
        _chatInput.ClearFocus();

        for (var i = 0; i < MaxMessages; i++) {
            _messages[i]?.OnChatToggle(false);
        }

        _chatInput.SetActive(false);

        InputHandler.Instance.EnableMouseInput();
        // In case we were using keys in chat that also correspond to input actions
        InputHandler.Instance.inputActions.pause.ClearInputState();
        InputHandler.Instance.AllowPause();
        UpdateHeroActions();
        DebugMod.SetLockKeyBinds(false);
    }

    /// <inheritdoc />
    public void AddMessage(string messageText) {
        // Split only at text element boundaries, including surrogate pairs
        // and combining marks in nicknames and international chat.
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(messageText);
        // Keep track of the index of the last space character so we know where to split the message
        var lastSpaceIndex = 0;

        while (elements.MoveNext()) {
            var i = elements.ElementIndex;
            if (messageText[i] == ' ') {
                lastSpaceIndex = i;
            }

            // Get the substring of text up until this index and calculate the width
            var text = messageText.Substring(0, i + elements.GetTextElement().Length);
            var textWidth = _textGenerator.GetPreferredWidth(text, _textGenSettings);

            // Check whether we have exceeded the width of the chat box with this substring
            if (i > 0 && textWidth > ChatWidth) {
                if (lastSpaceIndex != 0) {
                    // Add the part until the last space as a message
                    AddTrimmedMessage(messageText.Substring(0, lastSpaceIndex));

                    // Recursively parse the rest of the text without the space
                    AddMessage(messageText.Substring(lastSpaceIndex + 1));
                } else {
                    // There wasn't a last space to split the message on, so we split on the previous character
                    AddTrimmedMessage(messageText.Substring(0, i));

                    // Recursively parse the rest of the text
                    AddMessage(messageText.Substring(i));
                }

                return;
            }
        }

        // The message did not get split up, so we add it in its entirety
        AddTrimmedMessage(messageText);
    }

    /// <summary>
    /// Add a message to the chat box that is trimmed to the length that fits on a single line.
    /// </summary>
    /// <param name="messageText">The trimmed message string.</param>
    private void AddTrimmedMessage(string messageText) {
        // Conditionally destroy the oldest message
        _messages[MaxMessages - 1]?.Destroy();

        for (var i = MaxMessages - 2; i >= 0; i--) {
            var message = _messages[i];

            if (message == null) {
                continue;
            }

            // Move the message object to its new position
            message.Move(new Vector2(0, MessageHeight));

            if (i >= MaxShownMessages - 1) {
                // If this message should no longer be shown without chat open we deactivate it
                message.Hide();
            }

            // Move the message in the message array
            _messages[i + 1] = message;
        }

        // Create new message object at the lowest position in the chat box
        var newMessage = new ChatMessage(
            _history,
            new Vector2(MessageSize.x / 2f + MarginLeft, InputMarginBottom + InputHeight + BoxInputMargin + _dialogueOffset),
            messageText
        );
        newMessage.Display(_isOpen);

        // Assign it at the start of the array
        _messages[0] = newMessage;
    }

    private readonly System.Collections.Generic.List<InControl.PlayerAction> _disabled = new();

    private bool _watching;

    // Chat and the living camera share one set of suppressed native actions.
    // Closing either must not return control while the other still owns input.
    internal void SetWatching(bool watching) {
        if (_watching == watching) return;
        _watching = watching;
        UpdateHeroActions();
    }

    private void UpdateHeroActions() {
        if (!HoldsMovement) {
            foreach (var action in _disabled) action.Enabled = true;
            _disabled.Clear();
            return;
        }
        var actions = InputHandler.Instance.inputActions;
        foreach (var action in new[] {
            actions.left, actions.right, actions.up, actions.down,
            actions.menuSubmit, actions.menuCancel, actions.rs_up, actions.rs_down,
            actions.rs_left, actions.rs_right, actions.jump, actions.evade,
            actions.dash, actions.superDash, actions.dreamNail, actions.attack,
            actions.cast, actions.focus, actions.quickMap, actions.quickCast,
            actions.textSpeedup, actions.skipCutscene, actions.openInventory, actions.paneRight,
            actions.paneLeft,
        }) {
            if (!action.Enabled) continue;
            _disabled.Add(action);
            action.ClearInputState();
            action.Enabled = false;
        }
    }

    /// <summary>
    /// Checks whether the inventory is open.
    /// </summary>
    /// <returns>true if the inventory is open; otherwise false.</returns>
    private static bool IsInventoryOpen() {
        var gameManager = GameManager.instance;
        if (gameManager == null) {
            return false;
        }

        var inventoryFsm = gameManager.inventoryFSM;
        var stateName = inventoryFsm.ActiveStateName;
        return stateName != "Closed" && stateName != "Can Open Inventory?";
    }

    /// <summary>
    /// Checks whether either a pantheon challenge UI or a boss challenge UI from Godhome is open. 
    /// </summary>
    /// <returns>true if either challenge UI from pantheons or bosses is open; otherwise false.</returns>
    private static bool IsGodHomeMenuOpen() {
        var bossChallengeUi = Object.FindObjectsOfType<BossChallengeUI>();
        var bossDoorChallengeUi = Object.FindObjectsOfType<BossDoorChallengeUI>();

        return bossChallengeUi.Length != 0 || bossDoorChallengeUi.Length != 0;
    }
}
