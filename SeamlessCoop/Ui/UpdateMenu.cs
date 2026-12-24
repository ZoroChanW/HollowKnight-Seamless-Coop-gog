using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Hkmp.Networking.Client;
using UnityEngine;
using UnityEngine.UI;

namespace Hkmp.Ui;

// The companion is a local build dependency. No pin means no process, no
// update network or picker, even if a file with this name is placed nearby.
internal static class UpdateClient {
    private static readonly string[] Pin = LoadPin();
    // The official updater companion only understands the Steam layout.
    internal static bool Enabled => Pin.Length == 2 && Hkmp.Util.Store.HasSteam;
    internal static bool HasMirror => Enabled && Pin[1] == "1";
    internal static bool Available { get; set; }
    internal static string Version => typeof(UpdateClient).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];

    private static string[] LoadPin() {
        using var stream = typeof(UpdateClient).Assembly.GetManifestResourceStream("SeamlessCoop.UpdatePin");
        if (stream == null) return Array.Empty<string>();
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim().Split(' ');
    }

    internal sealed class Request {
        internal volatile int Percent;
        internal string Id, Target, Notes, Error;
        internal int Bytes;
        internal bool Waiting, Cancelled;

        internal Task Start(string mode, bool preview, bool mirror, int locale, string id) {
            var file = Path.Combine(Path.GetDirectoryName(typeof(UpdateClient).Assembly.Location), "SeamlessUpdate.exe");
            using var game = Process.GetCurrentProcess();
            var args = $"{mode} {(preview ? "preview" : "stable")} {(mirror ? 1 : 0)} {locale} {id ?? "-"} {game.Id}";
            return Task.Run(() => {
                try {
                    if (!Enabled || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException();
                    using var bytes = File.OpenRead(file);
                    using var sha = SHA256.Create();
                    if (string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2"))) != Pin[0])
                        throw new IOException();
                    using var process = Process.Start(new ProcessStartInfo(file, args) {
                        UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
                        WorkingDirectory = Path.GetDirectoryName(file)
                    });
                    string line;
                    while ((line = process.StandardOutput.ReadLine()) != null) {
                        var parts = line.Split(' ');
                        switch (parts[0]) {
                            case "progress": Percent = int.Parse(parts[1]); break;
                            case "waiting": Waiting = true; return;
                            case "cancel": Cancelled = true; return;
                            case "error": Error = parts[1]; return;
                            case "offer":
                                Id = parts[1];
                                Target = parts[2];
                                Bytes = int.Parse(parts[3]);
                                Notes = Encoding.UTF8.GetString(Convert.FromBase64String(parts[4]));
                                return;
                        }
                    }
                    Error = "failed";
                } catch (Exception) {
                    // A blocked, missing or unavailable helper never blocks the title screen.
                    Error = "failed";
                }
            });
        }
    }
}

internal partial class UiManager {
    private UpdateClient.Request _offer, _job;
    private Task _work;
    private string _jobMode;
    private bool _preview, _mirror, _staged, _announced;
    private int _noticeLanguage;
    private float _titleSince = -1;
    private MenuScreen _progressPage;
    private AutoLocalizeTextUI _coopEntry;
    private MenuButton _updates;

    private static string UpdateHighlight() => "<color=#FFDE69><b>" + Label("updateNew") + "</b></color>";

    private void RefreshUpdateLabel() {
        if (!_updates) return;
        var text = _updates.GetComponentInChildren<Text>(true);
        text.supportRichText = true;
        text.text = UpdateClient.Available ? UpdateHighlight() : Label("updates");
    }

    private bool AtTitle() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Menu_Title" && GM && !GM.IsInSceneTransition &&
        _netClient.ConnectionStatus == ClientConnectionStatus.NotConnected &&
        !_connectInterface.Connecting && Steam?.Busy != true && Steam?.Client == null;

    // Adapted from HKMultiplayerMOD UpdateCheck.Begin / Update (09e8ae3, MIT).
    // One quiet check after settling on the title. Completion never steals focus.
    private void PollUpdates() {
        if (_work != null && _work.IsCompleted) {
            var showing = _progressPage && _campaignMenu == _progressPage &&
                UM.currentDynamicMenu == _progressPage && AtTitle();
            _work = null;
            _progressPage = null;
            if (_job.Waiting) {
                if (showing) Application.Quit();
                return;
            }
            if (_job.Error != null && _job.Error != "current")
                Logging.Logger.Info(_job.Error switch {
                    "expired" => "[Support] update-expired",
                    "platform" => "[Support] update-platform",
                    "network" => "[Support] update-network",
                    "hash" or "signature" or "size" or "invalid" => "[Support] update-invalid",
                    _ => "[Support] update-failed"
                });
            if (_job.Id != null) {
                _offer = _job;
                _staged = _jobMode != "check";
            }
            if (showing) {
                if (_job.Cancelled) ReturnFromSteam();
                else OpenUpdates(_job.Error);
            }
        }
        if (!AtTitle()) {
            _titleSince = -1;
            return;
        }
        if (_titleSince < 0) _titleSince = Time.unscaledTime;
        if (_work == null && (_preview != _modSettings.PreviewReleases ||
            _mirror != _modSettings.UseUpdateMirror || _noticeLanguage != Locale)) {
            _offer = null;
            _staged = false;
            _preview = _modSettings.PreviewReleases;
            _mirror = _modSettings.UseUpdateMirror;
            _noticeLanguage = Locale;
            _announced = false;
        }
        var notice = _offer != null;
        if (UpdateClient.Available != notice) {
            UpdateClient.Available = notice;
            if (_coopEntry) _coopEntry.RefreshTextFromLocalization();
            RefreshUpdateLabel();
        }
        if (_work != null) {
            if (_progressPage && _jobMode == "fetch")
                _progressPage.title.GetComponent<Text>().text = Label("updateFetching", _job.Percent);
            return;
        }
        if (_announced || !_modSettings.AutoCheckUpdates || Time.unscaledTime - _titleSince < 2f ||
            UM.menuState != GlobalEnums.MainMenuState.MAIN_MENU || UM.IsAnimatingMenus || UM.IsFadingMenu) return;
        BeginUpdate("check", false);
    }

    private void BeginUpdate(string mode, bool show = true) {
        if (!AtTitle() || _work != null) return;
        _announced = true;
        _job = new UpdateClient.Request();
        _jobMode = mode;
        void Start() {
            if (!AtTitle()) return;
            _work = _job.Start(mode, _preview, _mirror, Locale, mode == "check" || mode == "offline" ? null : _offer.Id);
            if (show) _progressPage = _campaignMenu;
        }
        if (!show) { Start(); return; }
        var installing = mode is "restart" or "apply";
        void Back() {
            if (installing) return;
            _progressPage = null;
            ReturnFromSteam();
        }
        ShowCampaignChoices(Label(installing ? "updateApplying" : "updateChecking"), new(), Back, shown: Start,
            addBack: !installing);
    }

    private void OpenUpdates(string error = null) {
        if (!AtTitle()) return;
        _connectGroup.SetActive(false);
        void Back() => ReturnFromSteam();
        if (_work != null) {
            ShowCampaignChoices(Label("updateChecking"), new(), Back, shown: () => _progressPage = _campaignMenu);
            return;
        }
        var actions = new List<(string, Action)>();
        var details = new List<string>();
        var version = UpdateClient.Version;
        var title = Label("updates");
        if (error != null) {
            details.Add(Label(error switch {
                "current" => "updateCurrent",
                "signature" or "hash" or "size" or "invalid" => "updateInvalid",
                "expired" => "updateExpired",
                "platform" => "updatePlatform",
                "network" => "updateNetwork",
                _ => "updateUnavailable"
            }));
            _offer = null;
            _staged = false;
        }
        if (_offer != null) {
            title = Label("updateNew");
            details.Add(Label("updateSize", version, _offer.Target, (_offer.Bytes / 1048576d).ToString("0.00")));
            var rest = _offer.Notes;
            while (rest.Length > 40) {
                var last = rest.LastIndexOf(' ', 40);
                if (last < 24) last = char.IsHighSurrogate(rest[39]) ? 39 : 40;
                details.Add(rest.Substring(0, last));
                rest = rest.Substring(last).TrimStart();
            }
            details.Add(rest);
            if (_staged) {
                details.Add(Label("updateReady"));
                actions.Add((Label("updateExit"), () => BeginUpdate("apply")));
                if (Steam?.Online == true && Environment.GetEnvironmentVariable("SteamAppId") == "367520")
                    actions.Add((Label("updateRestart"), () => BeginUpdate("restart")));
            } else actions.Add((Label("updateFetch"), () => BeginUpdate("fetch")));
            actions.Add((Label("updateLater"), () => { _offer = null; Back(); }));
        } else {
            details.Add(Label("verLine", Label("productTitle"), version));
            actions.Add((Label("updateCheck"), () => BeginUpdate("check")));
            actions.Add((Label("updateOffline"), () => BeginUpdate("offline")));
        }
        ShowCampaignChoices(title, actions, Back, details, addBack: _offer == null);
    }
}
