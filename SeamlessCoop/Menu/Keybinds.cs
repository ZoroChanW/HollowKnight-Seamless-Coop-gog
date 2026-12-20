using InControl;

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
}
