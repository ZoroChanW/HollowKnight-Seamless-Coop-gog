using System.Collections.Generic;
using Hkmp.Game.Server.Save;
using Hkmp.Game.Settings;
using Hkmp.Logging;
using Hkmp.Menu;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using Modding;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp;

/// <summary>
/// Mod class for the HKMP mod.
/// </summary>
internal class HkmpMod : Mod, IGlobalSettings<ModSettings>, ILocalSettings<ModSaveFile>, ICustomMenuMod {
    /// <summary>
    /// Dictionary containing preloaded objects by scene name and object path.
    /// </summary>
    public static Dictionary<string, Dictionary<string, GameObject>> PreloadedObjects;
    
    /// <summary>
    /// Statically create Settings object, so it can be accessed early.
    /// </summary>
    private ModSettings _modSettings = new ModSettings();

    /// <summary>
    /// The game manager instance.
    /// </summary>
    private Game.GameManager _gameManager;

    /// <summary>
    /// The HKMP mod menu.
    /// </summary>
    private ModMenu _modMenu;

    /// <summary>
    /// Construct the HKMP mod.
    /// </summary>
    public HkmpMod() : base("HKMP") {
    }

    // The loader uses GetName() as the vanilla sidecar dictionary key.
    public override string GetMenuButtonText() => Ui.UiManager.Label("productTitle");

    /// <inheritdoc />
    public override string GetVersion() {
        return System.Reflection.CustomAttributeExtensions
            .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(HkmpMod).Assembly)
            ?.InformationalVersion ?? Version.String;
    }

    /// <inheritdoc />
    public override List<(string, string)> GetPreloadNames() {
        // Modding API returns from additive preloads via Quit_To_Menu.
        // The native scene list omits that transition, so LevelActivated
        // otherwise looks for a Knight and HeroLight before a save exists.
        On.GameManager.IsNonGameplayScene += PreloadTransition;
        return [
            ("Fungus1_04_boss", "Dreamer Scene 1")
        ];
    }

    private static bool PreloadTransition(On.GameManager.orig_IsNonGameplayScene orig, GameManager game) =>
        orig(game) || game.sceneName == "Quit_To_Menu";

    /// <inheritdoc />
    public override void Initialize(Dictionary<string, Dictionary<string, GameObject>> preloadedObjects) {
        On.GameManager.IsNonGameplayScene -= PreloadTransition;
        PreloadedObjects = preloadedObjects;
        // GetName() remains the API save/settings key. Change only our line after
        // the loader has built its list, including rebuilds after toggling other mods.
        ModHooks.FinishedLoadingModsHook += () => {
#if HK_UNITY6
            var overlay = Object.FindFirstObjectByType<ModVersionDraw>();
#else
            var overlay = Object.FindObjectOfType<ModVersionDraw>();
#endif
            if (!overlay) return;
            string last = null;
            var language = -1;
            var announced = false;
            var original = GetName() + " : " + GetVersion();
            var display = original;
            void Refresh() {
                if (!overlay || overlay.drawString == null) return;
                var current = Ui.UiManager.Locale;
                var notice = Ui.UpdateClient.Available &&
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Menu_Title";
                if (overlay.drawString == last && current == language && notice == announced) return;
                announced = notice;
                language = current;
                var label = Ui.UiManager.Label("verLine", Ui.UiManager.Label("productTitle"), GetVersion());
                if (notice) label += "  ·  " + Ui.UiManager.Label("updateNew");
                var lines = overlay.drawString.Split('\n');
                for (var i = 0; i < lines.Length; i++) {
                    var line = lines[i].TrimEnd('\r');
                    if (line == original || line == display) lines[i] = label;
                }
                display = label;
                last = overlay.drawString = string.Join("\n", lines);
            }
            Refresh();
            MonoBehaviourUtil.Instance.OnUpdateEvent += Refresh;
        };
        On.CameraController.ReleaseLock += ReleaseExistingLock;
        
        // Add the logger that logs to the ModLog
        Logger.AddLogger(new ModLogger());

        Logger.Info($"Initializing {Ui.UiManager.Label("productTitle")} v{GetVersion()}");
        AdmissionProfile.SupportedGame = typeof(Constants).GetField(nameof(Constants.GAME_VERSION))
            ?.GetRawConstantValue() as string == Constants.GAME_VERSION;
        Logger.Info($"[Seamless Phase0] game={Constants.GAME_VERSION}; unity={Application.unityVersion}; " +
                    $"modMvid={typeof(HkmpMod).Assembly.ManifestModule.ModuleVersionId}; " +
                    $"apiMvid={typeof(Mod).Assembly.ManifestModule.ModuleVersionId}; gameplayVerified=false");

        // Create a persistent gameObject where we can add the MonoBehaviourUtil to
        var gameObject = new GameObject("SeamlessCoop Persistent GameObject");
        Object.DontDestroyOnLoad(gameObject);
        gameObject.AddComponent<MonoBehaviourUtil>();

        _modSettings.EnsureIdentity(SaveGlobalSettings);
        _gameManager = new Game.GameManager(_modSettings);

        _modMenu = new ModMenu(
            _modSettings,
            _gameManager.ClientManager,
            _gameManager.ServerManager,
            _gameManager.NetClient
        );
        _modMenu.Initialize();
    }

    // Native trigger exits can occur after a multiplayer disconnect or while the game shuts down.
    private static void ReleaseExistingLock(On.CameraController.orig_ReleaseLock orig, CameraController camera, CameraLockArea area) {
        if (camera) orig(camera, area);
    }

    /// <inheritdoc />
    public void OnLoadGlobal(ModSettings modSettings) {
        _modSettings = modSettings ?? new ModSettings();
    }

    /// <inheritdoc />
    public ModSettings OnSaveGlobal() {
        return _modSettings;
    }

    /// <inheritdoc />
    public void OnLoadLocal(ModSaveFile modSaveFile) {
        _gameManager?.ServerManager?.OnLoadLocal(modSaveFile);
    }
    
    /// <inheritdoc />
    public ModSaveFile OnSaveLocal() {
        return _gameManager.ServerManager.OnSaveLocal();
    }

    /// <inheritdoc />
    public MenuScreen GetMenuScreen(MenuScreen modListMenu, ModToggleDelegates? toggleDelegates) {
        return _modMenu.CreateMenu(modListMenu);
    }

    /// <inheritdoc />
    public bool ToggleButtonInsideMenu => true;
}
