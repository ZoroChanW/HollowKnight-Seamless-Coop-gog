using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hkmp.Game.Client;
using Hkmp.Game.Client.Entity;
using Hkmp.Game.Client.Skin;
using Hkmp.Game.Server;
using Hkmp.Game.Settings;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Ui;
using Hkmp.Util;
using Modding.Menu;
using Modding.Menu.Config;
using UnityEngine;
using UnityEngine.UI;
using static Hkmp.Ui.UiManager;

namespace Hkmp.Menu;

internal class ModMenu {
    private const float SettingApplyDelay = 1.5f;
    private readonly ModSettings _modSettings;
    private readonly ClientManager _clientManager;
    private readonly ServerManager _serverManager;
    private readonly NetClient _netClient;
    private Action _refreshRules;
    private MenuScreen _hkmpMenu, _clientSettingsMenu, _signalMenu, _spectatorBindingsMenu, _serverSettingsMenu, _appearanceMenu;
    private ServerSettings _localServerSettings;
    private MenuOptionHorizontal _legacySkin;
    private byte[] _skinIds;
    private byte _skinId;
    private Coroutine _delayedApplyServerSettingsRoutine;

    public ModMenu(ModSettings modSettings, ClientManager clientManager, ServerManager serverManager, NetClient netClient) {
        _modSettings = modSettings;
        _clientManager = clientManager;
        _serverManager = serverManager;
        _netClient = netClient;
    }

    public void Initialize() {
#if HK_UNITY6
        _clientManager.ConnectEvent += EnableRebinding;
        void EnableRebinding() {
            _clientManager.ConnectEvent -= EnableRebinding;
            _modSettings.Keybinds.EnableKeyboardRebinding(() => _netClient.IsConnected);
        }
#endif
        _clientManager.ServerSettingsChangedEvent += RefreshServerSettings;
        _clientManager.SkinChangedEvent += RefreshLegacySkin;
        _netClient.DisconnectEvent += () => {
            CancelPendingChange();
            RefreshLegacySkin(0);
            RefreshServerSettings(_serverManager.InternalServerSettings);
        };
    }

    private void RefreshServerSettings(ServerSettings settings) {
        // Keep hidden compatibility fields in the server snapshot too.
        _localServerSettings?.SetAllProperties(settings);
        _refreshRules?.Invoke();
    }

    public MenuScreen CreateMenu(MenuScreen modListMenu) {
        var builder = MenuUtils.CreateMenuBuilderWithBackButton(Label("productTitle"), modListMenu, out var back);
        MenuScreen updates = null;
        MenuButton hosting = null, knockback = null, catchUp = null, travel = null;
        builder.AddContent(RegularGridLayout.CreateVerticalLayout(106f), c => {
            void Page(string name, string key, Func<MenuScreen> screen, out MenuButton button) =>
                c.AddMenuButton(name, new MenuButtonConfig {
                    Label = Label(key),
                    SubmitAction = _ => UIManager.instance.UIGoToDynamicMenu(screen()),
                    Proceed = true,
                    CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(modListMenu)
                }, out button);

            Page("Client Settings", "clientTitle", () => _clientSettingsMenu, out _);
            Page("Appearance", "appearance", () => _appearanceMenu, out _);
            if (UpdateClient.Enabled) Page("Updates", "updates", () => updates, out _);
            Page("Server Settings", "serverTitle", () => _serverSettingsMenu, out hosting);
            // These are campaign transactions. Never edit a template or
            // present a requested value as committed before the host replies.
            c.AddMenuButton("FriendlyKnockback", new MenuButtonConfig {
                SubmitAction = _ => ToggleKnockback(),
                CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(modListMenu)
            }, out knockback);
            c.AddMenuButton("MatchHostLevel", new MenuButtonConfig {
                SubmitAction = _ => ToggleCatchUp(),
                CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(modListMenu)
            }, out catchUp);
            c.AddMenuButton("PartnerTravel", new MenuButtonConfig {
                SubmitAction = _ => KnightCombat.Instance.ToggleTravel(),
                CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(modListMenu)
            }, out travel);
        });
        _hkmpMenu = builder.Build();
        if (UpdateClient.Enabled) {
            var prefs = MenuUtils.CreateMenuBuilderWithBackButton(Label("updates"), _hkmpMenu, out _);
            prefs.AddContent(RegularGridLayout.CreateVerticalLayout(124f), c => {
                Toggle(c, "AutoCheck", "updateAuto", () => _modSettings.AutoCheckUpdates,
                    value => _modSettings.AutoCheckUpdates = value);
                Toggle(c, "PreviewReleases", "updatePreview", () => _modSettings.PreviewReleases,
                    value => _modSettings.PreviewReleases = value);
                if (UpdateClient.HasMirror)
                    Toggle(c, "Mirror", "updateMirror", () => _modSettings.UseUpdateMirror,
                        value => _modSettings.UseUpdateMirror = value);
            });
            updates = prefs.Build();
            MenuLanguage.Bind(updates.gameObject);
        }
        _clientSettingsMenu = CreateClientSettingsMenu();
        _spectatorBindingsMenu = CreateBindingsMenu(false, out var refreshButtons);
        _signalMenu = CreateBindingsMenu(true, out var refreshSignals);
        _serverSettingsMenu = CreateServerSettingsMenu(out var refreshRules);
        _appearanceMenu = CreateAppearanceMenu(out var refreshSkin);

        foreach (var screen in new[] { _hkmpMenu, _clientSettingsMenu, _signalMenu, _spectatorBindingsMenu, _serverSettingsMenu, _appearanceMenu }) {
            // MenuUtils adds Back first. Start on the first content row.
            var selector = screen.GetComponent<Modding.Menu.Components.AutoSelector>();
            selector.Start = selector.Start.navigation.selectOnDown;
            MenuLanguage.Bind(screen.gameObject, screen == _appearanceMenu ? refreshSkin :
                screen == _serverSettingsMenu ? refreshRules :
                screen == _spectatorBindingsMenu ? refreshButtons : screen == _signalMenu ? refreshSignals : null);
        }
        _hkmpMenu.gameObject.AddComponent<CampaignOptions>().Bind(hosting, knockback, catchUp, travel, back);
        return _hkmpMenu;
    }

    private static void ToggleKnockback() {
        var combat = KnightCombat.Instance;
        if (combat.Supported && combat.Host) combat.ChangeMode();
    }

    private static void ToggleCatchUp() {
        if (SessionMenu.CatchUp is { Host: true } match) match.Toggle();
    }

    private void Back() => UIManager.instance.UIGoToDynamicMenu(_hkmpMenu);

    private MenuOptionHorizontal Toggle(ContentArea area, string name, string key, Func<bool> get, Action<bool> set, string hint = null, MenuScreen parent = null) {
        area.AddHorizontalOption(name, new HorizontalOptionConfig {
            Label = Label(key),
            Options = new[] { Switch(false), Switch(true) },
            ApplySetting = (_, i) => set(i == 1),
            RefreshSetting = (s, _) => s.optionList.SetOptionTo(get() ? 1 : 0),
            CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(parent ?? _hkmpMenu),
            Description = hint == null ? null : new DescriptionInfo { Text = Label(hint) }
        }, out var option);
        option.menuSetting.RefreshValueFromGameSettings();
        return option;
    }

    private MenuScreen CreateClientSettingsMenu() {
        var builder = MenuUtils.CreateMenuBuilderWithBackButton(Label("clientTitle"), _hkmpMenu, out _);
        var mine = _modSettings;
        builder.AddContent(RegularGridLayout.CreateVerticalLayout(78f), c => {
            Toggle(c, nameof(mine.DisplayPing), "showPing", () => mine.DisplayPing, on => mine.DisplayPing = on);
            Toggle(c, nameof(mine.ShowBossHealthBars), "bossBars", () => mine.ShowBossHealthBars,
                _clientManager.ShowBossBars, "bossBarsHelp");
            Toggle(c, nameof(mine.SelfMarker), "selfMarker", () => mine.SelfMarker, on => mine.SelfMarker = on);
            var transparency = AddPercentSlider(c, nameof(mine.TeammateTransparency), "teammateTransparency",
                0, 8, i => i * 10 + "%", () => mine.TeammateTransparency / 10,
                i => mine.TeammateTransparency = i * 10);
            transparency.menuSetting.RefreshValueFromGameSettings();
            Toggle(c, nameof(mine.TeammateArrows), "teammateArrows", () => mine.TeammateArrows, on => mine.TeammateArrows = on);
            c.AddMenuButton("Signals", new MenuButtonConfig {
                Label = Label("signals"),
                SubmitAction = _ => UIManager.instance.UIGoToDynamicMenu(_signalMenu),
                Proceed = true,
                CancelAction = _ => Back()
            });
            if (Store.HasSteam)
                Toggle(c, nameof(mine.SharePartySize), "steamPresence", () => mine.SharePartySize, on => mine.SharePartySize = on);
            c.AddKeybind("OpenChatKeybind", mine.Keybinds.OpenChat, new KeybindConfig {
                Label = Label("chatBind"),
                CancelAction = _ => Back()
            });
            c.AddMenuButton("Spectator Controls", new MenuButtonConfig {
                Label = Label("watchControls"),
                SubmitAction = _ => UIManager.instance.UIGoToDynamicMenu(_spectatorBindingsMenu),
                Proceed = true,
                CancelAction = _ => Back()
            });
        });
        return builder.Build();
    }

    // Keep HKMultiplayerMOD SessionMenu.ChangeCloak and the CustomKnight
    // folder chooser (MIT, Yesid Robayo) on the same local settings object.
    private MenuScreen CreateAppearanceMenu(out Action refresh) {
        var builder = MenuUtils.CreateMenuBuilderWithBackButton(Label("appearance"), _hkmpMenu, out var back);
        var layout = RegularGridLayout.CreateVerticalLayout(132f);
        var cloaks = ObservationClient.Instance.Cloaks;
        var skins = cloaks.Outfits;
        MenuOptionHorizontal color = null, shade = null, display = null;
        MenuButton choose = null;

        // Reuse the game's layout and navigation. The first row is always
        // present so AutoSelector never waits on a hidden control.
        var hasSkins = false;
        void Arrange() {
            if (!shade || !choose) return;
            Selectable previous = color;
            layout.Index = 1;
            Row(shade, cloaks.ColorIndex >= 0);
            Row(display, true);
            Row(choose, hasSkins);
            if (_legacySkin) Row(_legacySkin, _netClient.IsConnected && _clientManager.SkinsAllowed);
            Link(previous, back);

            void Row(Selectable row, bool visible) {
                row.gameObject.SetActive(visible);
                if (!visible) return;
                layout.ModifyNext((RectTransform) row.transform);
                Link(previous, row);
                previous = row;
            }
        }

        void RefreshSkin() {
            hasSkins = skins.Choice.Length > 0 || Skins.Next(string.Empty).Length > 0;
            Arrange();
            var name = skins.Choice;
            if (name.Length > 24) name = name.Substring(0, 23) + "…";
            var text = choose.transform.Find("Label").GetComponent<Text>();
            text.supportRichText = false;
            text.text = Label(skins.Missing ? "skinMissing" : "skinChoice",
                name.Length > 0 ? name : Label("cloak.original"));
        }
        refresh = RefreshSkin;
        builder.AddContent(layout, c => {
            c.AddHorizontalOption("CloakColor", new HorizontalOptionConfig {
                Label = Label("cloakName"),
                Options = CloakColors.All.Select(item => Label("cloak." + item.Id)).Prepend(Label("cloak.original")).ToArray(),
                ApplySetting = (_, i) => {
                    cloaks.SetColor(i - 1);
                    Arrange();
                },
                RefreshSetting = (s, _) => s.optionList.SetOptionTo(cloaks.ColorIndex + 1),
                CancelAction = _ => Back()
            }, out color);
            c.AddHorizontalOption("CloakShade", new HorizontalOptionConfig {
                Label = Label("shadeName"),
                Options = new[] { "1", "2", "3", "4", "5" },
                ApplySetting = (_, i) => cloaks.SetShade(i + CloakColors.MinShade),
                RefreshSetting = (s, _) => s.optionList.SetOptionTo(cloaks.Shade - CloakColors.MinShade),
                CancelAction = _ => Back()
            }, out shade);
            display = Toggle(c, "ShowCustomKnights", "teammateSkins", () => _modSettings.ShowCustomKnights,
                on => _modSettings.ShowCustomKnights = on);
            c.AddMenuButton("CustomKnight", new MenuButtonConfig {
                SubmitAction = _ => {
                    skins.Choose();
                    RefreshSkin();
                    if (!choose.gameObject.activeSelf) display.Select();
                },
                CancelAction = _ => Back()
            }, out choose);
            // Preserve installed HKMP numeric skins, without a list of 256
            // empty slots on computers using only original or CustomKnight art.
            _skinIds = _clientManager.LegacySkinIds.OrderBy(id => id).Prepend((byte) 0).ToArray();
            if (_skinIds.Length <= 1) return;
            c.AddHorizontalOption("SkinOption", new HorizontalOptionConfig {
                Label = Label("legacySkin"),
                Options = _skinIds.Select(id => id == 0 ? Label("cloak.original") : id.ToString()).ToArray(),
                ApplySetting = (_, i) => {
                    if (_netClient.IsConnected && _clientManager.SkinsAllowed)
                        _netClient.UpdateManager.AddPlayerSettingUpdate(skinId: _skinIds[i]);
                    else RefreshLegacySkin(_skinId);
                },
                RefreshSetting = (s, _) => s.optionList.SetOptionTo(System.Math.Max(0, Array.IndexOf(_skinIds, _skinId))),
                CancelAction = _ => Back()
            }, out _legacySkin);
        });
        return builder.Build();
    }

    private void RefreshLegacySkin(byte id) {
        _skinId = id;
        if (_legacySkin) _legacySkin.SetOptionTo(System.Math.Max(0, Array.IndexOf(_skinIds, id)));
    }

    private MenuScreen CreateBindingsMenu(bool signals, out Action refresh) {
        Action bindings = null;
        var builder = MenuUtils.CreateMenuBuilderWithBackButton(Label(signals ? "signals" : "watchControls"), _clientSettingsMenu, out _);
        var keys = _modSettings.Keybinds;
        builder.AddContent(RegularGridLayout.CreateVerticalLayout(90f), area => {
            if (signals) {
                var mine = _modSettings;
                Toggle(area, nameof(mine.QuickMessages), "sendSignals", () => mine.QuickMessages,
                    on => mine.QuickMessages = on, parent: _clientSettingsMenu);
                Toggle(area, nameof(mine.SignalSounds), "signalSounds", () => mine.SignalSounds,
                    on => mine.SignalSounds = on, parent: _clientSettingsMenu);
                BindSignal(keys.SignalRally, "signalRally");
                BindSignal(keys.SignalHeal, "signalHeal");
                BindSignal(keys.SignalAttack, "signalAttack");
                BindSignal(keys.SignalQuestion, "signalQuestion");
                AddButton(keys.SignalWheel, Label("signalWheel"));
                return;
            }

            void BindSignal(InControl.PlayerAction action, string key) {
                area.AddKeybind(action.Name, action, new KeybindConfig {
                    Label = Label(key),
                    CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(_clientSettingsMenu)
                }, out var binding);
                AlignSignal(binding);
            }

            // Match the option rows above. The native 650-unit binding row
            // overlaps long translated stick-click names and the action label.
            void AlignSignal(Component binding) {
                ((RectTransform) binding.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1000);
                MenuLanguage.FitRow(680, 24, binding.transform.Find("Text").GetComponent<Text>());
            }

            var previous = new KeybindConfig { Label = Label("watchPrev"), CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(_clientSettingsMenu) };
            var next = new KeybindConfig { Label = Label("watchNext"), CancelAction = previous.CancelAction };
            var exit = new KeybindConfig { Label = Label("watchExit"), CancelAction = previous.CancelAction };
            area.AddKeybind(nameof(keys.PreviousSpectatorKey), keys.PreviousSpectatorKey, previous);
            area.AddKeybind(nameof(keys.NextSpectatorKey), keys.NextSpectatorKey, next);
            area.AddKeybind(nameof(keys.ExitSpectatorKey), keys.ExitSpectatorKey, exit);
            AddButton(keys.PreviousSpectatorButton, previous.Label);
            AddButton(keys.NextSpectatorButton, next.Label);
            AddButton(keys.ExitSpectatorButton, exit.Label);

            void AddButton(InControl.PlayerAction action, string label) {
                area.AddButtonBind(action.Name, action, new ButtonBindConfig {
                    Label = label,
                    CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(_clientSettingsMenu)
                }, out var button);

                // The native skin has no stick-click icon. The API falls back to
                // the raw enum name. Retain every actual icon and listening prompt.
                if (signals) AlignSignal(button);
                var text = button.buttonmapText;
                text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 435);
                MenuLanguage.FitRow(420, 23, text);
                void RefreshStick() {
                    // Native keycaps append an alignment newline. Only localize
                    // these two button labels, never a pending rebind prompt.
                    var value = text.text.TrimEnd();
                    var key = value == nameof(InControl.InputControlType.LeftStickButton) ||
                        Array.IndexOf(CampaignText["watchLeftStick"], value) >= 0 ? "watchLeftStick" :
                        value == nameof(InControl.InputControlType.RightStickButton) ||
                        Array.IndexOf(CampaignText["watchStick"], value) >= 0 ? "watchStick" : null;
                    if (key == null) return;
                    var localized = Label(key);
                    if (localized != value) text.text = localized + text.text.Substring(value.Length);
                }
                text.RegisterDirtyVerticesCallback(RefreshStick);
                bindings += RefreshStick;
            }
        });
        var screen = builder.Build();
        refresh = () => bindings?.Invoke();
        return screen;
    }

    // MatchHostLevel is supplied by managed campaigns. Keep the standalone
    // HKMP server's administrator permission checks independent.
    private bool Guest => _netClient.IsConnected && SessionMenu.CatchUp is { Host: false };

    private bool CanSetBossBonus => !_netClient.IsConnected || _serverManager.Hosting;

    private MenuOptionHorizontal AddBossBonus(ContentArea area) {
        int Current() => CanSetBossBonus ? _modSettings.BossBonus :
            _netClient.UpdateManager.Population?.BossBonus ?? SessionPopulation.DefaultBossBonus;

        void Set(int value) {
            if (!CanSetBossBonus || value == _modSettings.BossBonus) return;
            _modSettings.BossBonus = value;
            _serverManager.RefreshBossBonus();
        }

        return AddPercentSlider(area, "BossBonus", "bossBonus",
            SessionPopulation.MinBossBonus, SessionPopulation.MaxBossBonus,
            n => Label("bossBonusValue", n), Current, Set, () => CanSetBossBonus);
    }

    // Use the same whole-number steps for the track and native left/right navigation.
    private MenuOptionHorizontal AddPercentSlider(ContentArea area, string name, string key,
        int min, int max, Func<int, string> format, Func<int> current, Action<int> set,
        Func<bool> canEdit = null) {
        BossHealthSlider slider = null;
        var language = Locale;
        string[] Values() => Enumerable.Range(min, max - min + 1).Select(format).ToArray();
        area.AddHorizontalOption(name, new HorizontalOptionConfig {
            Label = Label(key),
            Options = Values(),
            ApplySetting = (s, i) => {
                var value = min + i;
                // Native horizontal choices wrap. A slider stops at either end.
                if (System.Math.Abs(value - current()) != max - min) set(value);
                s.optionList.SetOptionTo(current() - min);
                if (slider) slider.SetValueWithoutNotify(current());
            },
            RefreshSetting = (s, _) => {
                if (language != Locale) {
                    language = Locale;
                    s.optionList.optionList = Values();
                }
                s.optionList.SetOptionTo(current() - min);
                if (!slider) return;
                slider.interactable = canEdit?.Invoke() ?? true;
                slider.SetValueWithoutNotify(current());
            },
            CancelAction = _ => Back()
        }, out var option);
        slider = BossHealthSlider.Attach(option, min, max);
        slider.onValueChanged.AddListener(value => option.SetOptionTo((int)value - min));
        slider.Commit = set;
        return option;
    }

    private MenuScreen CreateServerSettingsMenu(out Action refresh) {
        _localServerSettings = _serverManager.InternalServerSettings.GetCopy();
        var builder = MenuUtils.CreateMenuBuilderWithBackButton(Label("serverTitle"), _hkmpMenu, out var back);
        var rules = new List<MenuOptionHorizontal>();
        MenuOptionHorizontal nextHost = null;
        MenuOptionHorizontal bossBonus = null;
        builder.AddContent(RegularGridLayout.CreateVerticalLayout(133f), c => {
            nextHost = Toggle(c, "FullSynchronisation", "fullSync", () => _modSettings.FullSynchronisation,
                on => _modSettings.FullSynchronisation = on, "fullSyncHelp");
            rules.Add(bossBonus = AddBossBonus(c));
            c.AddHorizontalOption("TeammatePositions", new HorizontalOptionConfig {
                Label = Label("mapPlayers"),
                Options = Enumerable.Range(0, 3).Select(MapVisibilityLabel).ToArray(),
                ApplySetting = (_, i) => {
                    if (Guest) return;
                    _localServerSettings.MapVisibility = i;
                    HandleUpdateServerSettings();
                },
                RefreshSetting = (s, _) => s.optionList.SetOptionTo(_localServerSettings.MapVisibility),
                CancelAction = _ => Back()
            }, out var map);
            MenuLanguage.FitRow(915, 34, map.transform.Find("Label").GetComponent<Text>(), map.optionText);
            rules.Add(map);
            foreach (var prop in ServerSettings.EditableProperties()) {
                if (prop.Name == nameof(ServerSettings.TeamsEnabled)) continue;
                if (prop.Name is nameof(ServerSettings.AlwaysShowMapIcons) or
                    nameof(ServerSettings.OnlyBroadcastMapIconWithWaywardCompass)) continue;
                var setting = prop.GetCustomAttribute<ModMenuSettingAttribute>();
                rules.Add(Toggle(c, prop.Name, setting.Name, () => (bool) prop.GetValue(_localServerSettings),
                    value => {
                        if (Guest) return;
                        prop.SetValue(_localServerSettings, value);
                        HandleUpdateServerSettings();
                    }, setting.Description));
            }
        });
        refresh = () => {
            Selectable previous = nextHost;
            foreach (var rule in rules) {
                var edit = rule == bossBonus ? CanSetBossBonus : !Guest;
                rule.menuSetting.RefreshValueFromGameSettings();
                rule.interactable = edit;
                var tint = edit ? Color.white : new Color(.66f, .66f, .66f);
                rule.transform.Find("Label").GetComponent<Text>().color = tint;
                rule.optionText.color = tint;
                if (!edit) continue;
                Link(previous, rule);
                previous = rule;
            }
            Link(previous, back);
        };
        _refreshRules = refresh;
        return builder.Build();
    }

    internal static void Link(Selectable previous, Selectable next) {
        var prevNav = previous.navigation;
        var nextNav = next.navigation;
        prevNav.selectOnDown = next;
        nextNav.selectOnUp = previous;
        previous.navigation = prevNav;
        next.navigation = nextNav;
    }

    private void CancelPendingChange() {
        if (_delayedApplyServerSettingsRoutine == null) return;
        MonoBehaviourUtil.Instance.StopCoroutine(_delayedApplyServerSettingsRoutine);
        _delayedApplyServerSettingsRoutine = null;
    }

    private void HandleUpdateServerSettings() {
        if (!_netClient.IsConnected) {
            _serverManager.InternalServerSettings.SetAllProperties(_localServerSettings);
            return;
        }
        CancelPendingChange();
        _delayedApplyServerSettingsRoutine = MonoBehaviourUtil.Instance.StartCoroutine(ApplyAfterChanges());
    }

    private IEnumerator ApplyAfterChanges() {
        yield return new WaitForSecondsRealtime(SettingApplyDelay);
        _delayedApplyServerSettingsRoutine = null;
        if (_netClient.IsConnected && !Guest) _netClient.UpdateManager.SetServerSettingsUpdate(_localServerSettings);
    }
}

// The Modding API builds menus once at the title screen. Read the current
// campaign only while its menu is visible, including reconnects and host replies.
internal sealed class CampaignOptions : MonoBehaviour {
    private MenuButton _before, _push, _catchUp, _travel, _back;
    private Text _mode, _allowed, _travelLabel;
    private (int Language, int Mode, int Allowed, bool? Travel, bool PushHost, bool MatchHost)? _shown;

    internal void Bind(MenuButton before, MenuButton push, MenuButton catchUp, MenuButton travel, MenuButton back) {
        (_before, _push, _catchUp, _travel, _back) = (before, push, catchUp, travel, back);
        _travelLabel = travel.transform.Find("Label").GetComponent<Text>();
        _mode = push.transform.Find("Label").GetComponent<Text>();
        _allowed = catchUp.transform.Find("Label").GetComponent<Text>();
        Refresh();
    }

    private void OnEnable() {
        if (_push) Refresh();
    }

    private void Update() => Refresh();

    private void Refresh() {
        var combat = KnightCombat.Instance;
        var match = SessionMenu.CatchUp;
        var mode = combat.Supported ? (int) combat.Mode : -1;
        var allowed = match == null ? -1 : match.Allowed ? 1 : 0;
        var canPush = combat.Supported && combat.Host;
        var canMatch = match?.Host == true;
        var state = (Locale, mode, allowed, combat.TravelEnabled, canPush, canMatch);
        if (_shown == state) return;
        _shown = state;
        _mode.text = Label(mode switch {
            0 => "knockbackOff", 1 => "knockbackExplore", 2 => "knockbackOn", _ => "knockbackOffline"
        });
        _allowed.text = Label(allowed switch { 0 => "matchEnable", 1 => "matchDisable", _ => "matchOffline" });
        var muted = new Color(.66f, .66f, .66f);
        _mode.color = canPush ? Color.white : muted;
        _allowed.color = canMatch ? Color.white : muted;
        _push.interactable = canPush;
        _catchUp.interactable = canMatch;
        _travelLabel.text = Label(combat.TravelEnabled switch {
            true => "travelOn", false => "travelOff", _ => "travelOffline"
        });
        _travel.interactable = canPush && combat.TravelEnabled.HasValue;
        _travelLabel.color = _travel.interactable ? Color.white : muted;

        // Guests can see the host's choices. Keep disabled rows out of the
        // explicit keyboard/controller chain without moving the other rows.
        Selectable previous = _before;
        if (canPush) Link(_push);
        if (canMatch) Link(_catchUp);
        if (_travel.interactable) Link(_travel);
        Link(_back);
        void Link(Selectable next) {
            ModMenu.Link(previous, next);
            previous = next;
        }
    }
}
