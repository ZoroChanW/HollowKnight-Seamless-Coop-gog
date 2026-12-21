using Hkmp.Menu;
using Hkmp.Ui.Component;
using InControl;
using Modding;
using UnityEngine;

namespace Hkmp.Ui;

internal sealed class SpectatorHud {
    private readonly Keybinds _keys;
    private TextComponent _label;
    private string _shown;
    private int _locale;
    private bool _living;

    internal SpectatorHud(Keybinds keys) {
        _keys = keys;
    }

    internal bool Visible => _shown != null;

    internal bool ExitPressed => _keys.ExitSpectatorKey.WasPressed || _keys.ExitSpectatorButton.WasPressed;

    internal int ReadDirection() {
        var previous = _keys.PreviousSpectatorKey.WasPressed || _keys.PreviousSpectatorButton.WasPressed;
        var next = _keys.NextSpectatorKey.WasPressed || _keys.NextSpectatorButton.WasPressed;
        return previous == next ? 0 : previous ? -1 : 1;
    }

    private static string Keyboard(PlayerAction action) {
        var binding = action.GetKeyOrMouseBinding();
        if (binding.Key != Key.None) {
            // Use the same keycap as the native rebind menu (e.g. punctuation).
            // Arrow-only sprites and other unlabelled keys use the input name.
            var symbol = global::UIManager.instance.uiButtonSkins.GetKeyboardSkinFor(action).symbol;
            return string.IsNullOrEmpty(symbol) ? InputManager.KeyboardProvider.GetNameForKey(binding.Key) : symbol;
        }
        return binding.Mouse switch {
            Mouse.None => UiManager.Label("watchUnbound"),
            Mouse.LeftButton => UiManager.Label("watchMouseLeft"),
            Mouse.RightButton => UiManager.Label("watchMouseRight"),
            Mouse.MiddleButton => UiManager.Label("watchMouseMiddle"),
            Mouse.PositiveScrollWheel => UiManager.Label("watchWheelUp"),
            Mouse.NegativeScrollWheel => UiManager.Label("watchWheelDown"),
            >= Mouse.Button4 and <= Mouse.Button9 => UiManager.Label("watchMouseButton", binding.Mouse - Mouse.Button4 + 4),
            _ => UiManager.Label("watchUnbound")
        };
    }

    private static string Button(PlayerAction action) {
        var button = action.GetControllerButtonBinding();
        switch (button) {
            case InputControlType.None: return UiManager.Label("watchUnbound");
            case InputControlType.DPadLeft: return UiManager.Label("watchLeft");
            case InputControlType.DPadRight: return UiManager.Label("watchRight");
            case InputControlType.DPadUp: return UiManager.Label("watchUp");
            case InputControlType.DPadDown: return UiManager.Label("watchDown");
            case InputControlType.LeftStickButton: return UiManager.Label("watchLeftStick");
            case InputControlType.RightStickButton: return UiManager.Label("watchStick");
        }

        // Use the controller's own face / shoulder legends when it is present.
        var control = InputManager.ActiveDevice?.GetControl(button);
        if (control != InputControl.Null && !string.IsNullOrEmpty(control?.Handle)) return control.Handle;
        return button switch {
            InputControlType.LeftBumper => UiManager.Label("watchLB"),
            InputControlType.RightBumper => UiManager.Label("watchRB"),
            InputControlType.LeftTrigger => UiManager.Label("watchLT"),
            InputControlType.RightTrigger => UiManager.Label("watchRT"),
            >= InputControlType.Action1 and <= InputControlType.Action12 =>
                UiManager.Label("watchButton", button - InputControlType.Action1 + 1),
            _ => button.ToString()
        };
    }

    internal void Show(string username, bool living = false) {
        if (_shown == username && _locale == UiManager.Locale && _living == living) return;
        _locale = UiManager.Locale;
        _living = living;

        _label ??= new TextComponent(new ComponentGroup(), new Vector2(960f, 96f), new Vector2(950f, 56f),
            string.Empty, 26);
        _label.UsePlainText();
        var text = UiManager.Label("watchHud", username,
            Keyboard(_keys.PreviousSpectatorKey), Button(_keys.PreviousSpectatorButton),
            Keyboard(_keys.NextSpectatorKey), Button(_keys.NextSpectatorButton));
        if (living) text += "\n" + UiManager.Label("watchExitHint",
            Keyboard(_keys.ExitSpectatorKey), Button(_keys.ExitSpectatorButton));
        _label.SetText(text);
        _label.SetActive(true);
        _shown = username;
    }

    internal void Hide() {
        _label?.SetActive(false);
        _shown = null;
    }
}
