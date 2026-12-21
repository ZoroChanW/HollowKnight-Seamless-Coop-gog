using System.Collections.Generic;
using InControl;
using MonoMod.Cil;

namespace Hkmp.Menu;

/// <summary>
/// Class that stores keybinds for HKMP, to allow them to be (de)serialized to the settings file.
/// </summary>
internal class Keybinds : PlayerActionSet {
    /// <summary>
    /// Keybind to open the chat.
    /// </summary>
    public PlayerAction OpenChat { get; }

    public PlayerAction PreviousSpectatorKey { get; }
    public PlayerAction NextSpectatorKey { get; }
    public PlayerAction PreviousSpectatorButton { get; }
    public PlayerAction NextSpectatorButton { get; }
    public PlayerAction ExitSpectatorKey { get; }
    public PlayerAction ExitSpectatorButton { get; }

    public PlayerAction SignalRally { get; }
    public PlayerAction SignalHeal { get; }
    public PlayerAction SignalAttack { get; }
    public PlayerAction SignalQuestion { get; }
    public PlayerAction SignalWheel { get; }

    public Keybinds() {
        OpenChat = CreatePlayerAction("OpenChat");
        OpenChat.AddDefaultBinding(Key.T);

        SignalRally = CreatePlayerAction(nameof(SignalRally));
        SignalRally.AddDefaultBinding(Key.Key1);
        SignalHeal = CreatePlayerAction(nameof(SignalHeal));
        SignalHeal.AddDefaultBinding(Key.Key2);
        SignalAttack = CreatePlayerAction(nameof(SignalAttack));
        SignalAttack.AddDefaultBinding(Key.Key3);
        SignalQuestion = CreatePlayerAction(nameof(SignalQuestion));
        SignalQuestion.AddDefaultBinding(Key.Key4);
        SignalWheel = CreatePlayerAction(nameof(SignalWheel));
        SignalWheel.AddDefaultBinding(InputControlType.LeftStickButton);


        PreviousSpectatorKey = CreatePlayerAction(nameof(PreviousSpectatorKey));
        NextSpectatorKey = CreatePlayerAction(nameof(NextSpectatorKey));
        PreviousSpectatorButton = CreatePlayerAction(nameof(PreviousSpectatorButton));
        NextSpectatorButton = CreatePlayerAction(nameof(NextSpectatorButton));
        ExitSpectatorKey = CreatePlayerAction(nameof(ExitSpectatorKey));
        ExitSpectatorButton = CreatePlayerAction(nameof(ExitSpectatorButton));
        PreviousSpectatorKey.AddDefaultBinding(Key.PageUp);
        NextSpectatorKey.AddDefaultBinding(Key.PageDown);
        PreviousSpectatorButton.AddDefaultBinding(InputControlType.DPadLeft);
        NextSpectatorButton.AddDefaultBinding(InputControlType.DPadRight);
        ExitSpectatorKey.AddDefaultBinding(Key.End);
        ExitSpectatorButton.AddDefaultBinding(InputControlType.RightStickButton);
    }

#if HK_UNITY6
    // InControl waits for an empty scan before accepting the next press and release.
    // A key held across an invite can otherwise block even the title's keyboard menu.
    private readonly HashSet<Key> _held = new();
    private MappableKey _row;

    internal void EnableKeyboardRebinding(System.Func<bool> connected) {
        On.MappableKey.ListenForNewButton += (orig, row) => {
            _held.Clear();
            _row = null;
            var ui = UIManager.instance;
            if (ui && ui.menuState == GlobalEnums.MainMenuState.KEYBOARD_MENU &&
                (connected() || !GameManager.instance.IsGameplayScene()) &&
                InputManager.KeyboardProvider is { } keyboard) {
                _row = row;
                for (var key = Key.LeftShift; key <= Key.QuestionMark; key++)
                    if (keyboard.GetKeyIsPressed(key)) _held.Add(key);
            }
            orig(row);
        };

        // Only the binding listener. Don't reset the keyboard or change gameplay/AnyKey.
        IL.InControl.KeyBindingSourceListener.Listen += il => {
            var cursor = new ILCursor(il);
            if (!cursor.TryGotoNext(i => i.MatchCall<KeyCombo>(nameof(KeyCombo.Detect)))) return;
            cursor.Remove();
            cursor.EmitDelegate<System.Func<bool, KeyCombo>>(DetectBinding);
        };
    }

    private KeyCombo DetectBinding(bool modifiers) {
        var detected = KeyCombo.Detect(modifiers);
        if (!modifiers || _held.Count == 0 || !_row || UIManager.instance.uiButtonSkins.listeningKey != _row ||
            InputManager.KeyboardProvider is not { } keyboard) return detected;

        _held.RemoveWhere(key => !keyboard.GetKeyIsPressed(key));
        if (detected.IncludeCount == 0 || !_held.Contains(detected.GetInclude(0))) return detected;

        // Match Detect(true)'s individual modifiers and first-key order.
        detected.Clear();
        for (var key = Key.LeftShift; key <= Key.QuestionMark; key++) {
            if (_held.Contains(key) || !keyboard.GetKeyIsPressed(key)) continue;
            detected.AddInclude(key);
            break;
        }
        return detected;
    }
#endif
}
