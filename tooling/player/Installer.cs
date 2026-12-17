using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using static SeamlessCoop.Setup.GameFiles;
using static SeamlessCoop.Setup.Transaction;

namespace SeamlessCoop.Setup;

internal sealed class Plan {
    public Dictionary<string, string> files { get; set; }
    public Dictionary<string, string> vanilla { get; set; }
    public string[] hooks { get; set; }
    public bool manual { get; set; }
    public string unity { get; set; }
    public string version { get; set; }

    internal static T Read<T>(string resource) {
        using var stream = typeof(Plan).Assembly.GetManifestResourceStream(resource);
        using var reader = new StreamReader(stream);
        return new JavaScriptSerializer().Deserialize<T>(reader.ReadToEnd());
    }
}

// Adapted from HKMultiplayerMOD af1e0ef0 Installer.cs (MIT, Yesid Robayo).
// Pin the input set, save originals once and track each installed digest.
// Only generated destinations from the embedded plan can enter the transaction.
internal sealed class Installer {
    internal const string Backup = "SeamlessCoop-Backup";
    private const string Core = "Assembly-CSharp.dll";
    private const string Lang = "TeamCherry.Localization.dll";
    private readonly Plan _plan = Plan.Read<Plan>("plan");
    private readonly string _game, _managed, _backup, _receipt, _profile, _vanilla;
    private readonly string _package = AppDomain.CurrentDomain.BaseDirectory;

    internal Installer(string game, string local, string low) {
        _game = ToGameDir(game) ?? throw new Failure("choose");
        _managed = Path.Combine(_game, @"hollow_knight_Data\Managed");
        _backup = Path.Combine(_game, Backup);
        _receipt = Path.Combine(_backup, "installed.json");
        _profile = Path.Combine(local, PlatformBuild.Profile);
        _vanilla = Path.Combine(low, @"Team Cherry\Hollow Knight");
    }

    private string Target(string name) => Path.Combine(_managed, name);
    private string Original(string name) => Path.Combine(_backup, name);
    internal bool Installed => File.Exists(_receipt);
    internal bool PrepareOnly => _plan.manual && !Installed;

    private static IEnumerable<string> Files(string dir) {
        CheckPath(dir);
        if (!Directory.Exists(dir)) yield break;
        foreach (var file in Directory.GetFiles(dir)) {
            CheckPath(file);
            yield return file;
        }
        foreach (var child in Directory.GetDirectories(dir))
        foreach (var file in Files(child)) yield return file;
    }

    private string Inventory() {
        CheckPath(_vanilla);
        if (!Directory.Exists(_vanilla)) return "";
        return string.Join("\n", Directory.GetFiles(_vanilla).OrderBy(p => p).Where(p =>
            Path.GetFileName(p).StartsWith("user", StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(p).IndexOf(".dat", StringComparison.OrdinalIgnoreCase) >= 0)
            .Select(p => Path.GetFileName(p) + "|" + Sha256(p)));
    }

    private void PrepareProfile() {
        Directory.CreateDirectory(_profile);
        var settings = Path.Combine(_profile, "HkmpMod.GlobalSettings.json");
        if (File.Exists(settings)) return;
        if (Directory.EnumerateFileSystemEntries(_profile).Any()) throw new Failure("profile");
        using (var writer = new StreamWriter(new FileStream(settings, FileMode.CreateNew, FileAccess.Write)))
            writer.Write("{\"FullSynchronisation\":true,\"ConnectPort\":-1}");
        using var marker = File.Open(Path.Combine(_profile, "configured"), FileMode.CreateNew);
    }

    private void CheckMods(bool installed) {
        var mods = Target("Mods");
        if (!Directory.Exists(mods)) return;
        foreach (var path in Files(mods)) {
            if (path.StartsWith(Path.Combine(mods, "Disabled") + "\\", StringComparison.OrdinalIgnoreCase) ||
                !path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            if (installed && path.Equals(Target(PlatformBuild.ModDir + "HKMP.dll"), StringComparison.OrdinalIgnoreCase)) continue;
            if (PlatformBuild.Conflicts(path)) throw new Failure("conflict", Path.GetFileName(path));
        }
    }

    private HashSet<string> Names() {
        var names = new HashSet<string> { Core, Lang };
        foreach (var key in _plan.files.Keys) {
            if (key.StartsWith("Runtime/")) names.Add(Path.GetFileName(key));
            if (key.StartsWith("Mod/")) names.Add(PlatformBuild.ModDir + Path.GetFileName(key));
        }
        foreach (var name in _plan.hooks) names.Add("MMHOOK_" + name);
        return names;
    }

    internal void Run(bool remove) => Exclusive(() => Apply(remove));

    private void Apply(bool remove) {
        if (GameProcesses(_game) > 0) throw new Failure("close");
        CheckPath(_managed);
        CheckPath(_backup);
        CheckPath(_receipt);
        if (!Directory.Exists(_managed) || !File.Exists(Path.Combine(_game, @"hollow_knight_Data\Plugins\x86_64\steam_api64.dll")))
            throw new Failure("choose");
        var names = Names();
        const string updater = PlatformBuild.ModDir + "SeamlessUpdate.exe";
        var allowed = names.Concat(new[] { PlatformBuild.Views, updater }).Select(Target)
            .Concat(new[] { Original(Core), Original(Lang), _receipt });
        var transaction = new Transaction(_game, allowed);
        var wasRecovering = transaction.Pending;
        transaction.Recover();
        if (wasRecovering) RemoveEmpty();
        var before = Inventory();
        var installed = Installed;
        if (!installed && (remove || Directory.Exists(_backup))) throw new Failure("receipt");
        var json = new JavaScriptSerializer();
        if (installed) {
            var old = json.Deserialize<Dictionary<string, string>>(File.ReadAllText(_receipt));
            if (old == null) throw new Failure("receipt");
            if (old.ContainsKey(updater) && !names.Contains(updater) && !remove) throw new Failure("receipt");
            if (!old.ContainsKey(updater)) names.Remove(updater);
            else names.Add(updater);
            if (old.ContainsKey(PlatformBuild.Views)) names.Add(PlatformBuild.Views);
            if (!names.SetEquals(old.Keys)) throw new Failure("receipt");
            foreach (var file in new[] { Core, Lang }) {
                CheckPath(Original(file));
                if (!File.Exists(Original(file)) || Sha256(Original(file)) != _plan.vanilla[file])
                    throw new Failure("receipt");
            }
            foreach (var name in names) {
                var file = Target(name);
                CheckPath(file);
                if (!File.Exists(file) && (name.StartsWith(PlatformBuild.ModDir) ||
                    !remove && name != Core && name != Lang && name != PlatformBuild.Views)) continue;
                if (!File.Exists(file) || Sha256(file) != old[name]) throw new Failure("changed", name);
                if (!remove && name == PlatformBuild.ModDir + "HKMP.dll") {
                    var current = System.Diagnostics.FileVersionInfo.GetVersionInfo(file).ProductVersion;
                    try {
                        if (ReleaseVersion.Compare(current, _plan.version) > 0) throw new Failure("newer");
                    } catch (FormatException) {
                        throw new Failure("receipt");
                    }
                }
            }
        } else {
            foreach (var name in names) {
                CheckPath(Target(name));
                if (name != Core && name != Lang && Exists(Target(name))) throw new Failure("conflict", name);
            }
        }
        if (!remove && _plan.files.ContainsKey("Mod/SeamlessUpdate.exe") && names.Add(updater)) {
            CheckPath(Target(updater));
            if (Exists(Target(updater))) throw new Failure("conflict", updater);
        }
        if (!remove && names.Add(PlatformBuild.Views)) {
            CheckPath(Target(PlatformBuild.Views));
            if (Exists(Target(PlatformBuild.Views))) throw new Failure("conflict", PlatformBuild.Views);
        }
        if (!remove) {
            CheckMods(installed);
            if (Sha256(Path.Combine(_game, "UnityPlayer.dll")) != _plan.unity) throw new Failure("version", "UnityPlayer.dll");
            foreach (var file in Files(_profile)) CheckPath(file);
        }
        // A unique staging directory on the game's volume permits atomic replacements.
        var work = Path.Combine(_game, "SeamlessCoop-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try {
            var files = remove ? null : PlatformBuild.Prepare(_package, _plan, work,
                name => installed && (name == Core || name == Lang) ? Original(name) : Target(name));
            if (!remove && !names.SetEquals(files.Keys)) throw new Failure("payload");
            if (GameProcesses(_game) > 0) throw new Failure("close");
            if (!remove) PrepareProfile();
            var changes = new List<KeyValuePair<string, string>>();
            void Replace(string path, string source) => changes.Add(new KeyValuePair<string, string>(path, source));
            if (!installed) {
                foreach (var name in new[] { Core, Lang }) Replace(Original(name), Target(name));
            }
            bool Pending(string name) => name.StartsWith(PlatformBuild.ModDir) &&
                (PrepareOnly || (remove && !File.Exists(Target(name))));
            // Enable the redirected assembly last. Restore the stock entry point first.
            foreach (var name in names.OrderBy(n => n == Core ? (remove ? -1 : 1) : 0)) {
                if (Pending(name)) continue;
                Replace(Target(name), !remove ? files[name] : name == Core || name == Lang ? Original(name) : null);
            }
            if (!remove) {
                var record = Path.Combine(work, "installed.json");
                var hashes = names.ToDictionary(n => n, n => Sha256(files[n]));
                File.WriteAllText(record, json.Serialize(hashes));
                Replace(_receipt, record);
            } else {
                foreach (var name in new[] { Core, Lang }) Replace(Original(name), null);
                Replace(_receipt, null);
            }
            if (GameProcesses(_game) > 0) throw new Failure("close");
            transaction.Write(changes, () => {
                if (Inventory() != before) throw new Failure("inventory");
                if (remove && new[] { Core, Lang }.Any(n => Sha256(Target(n)) != _plan.vanilla[n]))
                    throw new Failure("receipt");
            });
        } finally {
            if (!transaction.Pending && (remove || !installed)) RemoveEmpty();
            foreach (var file in Directory.GetFiles(work)) File.Delete(file);
            if (!Directory.EnumerateFileSystemEntries(work).Any()) Directory.Delete(work);
        }
    }

    private void RemoveEmpty() {
        foreach (var path in new[] { _backup, Target(PlatformBuild.ModDir), Target("Mods") }) {
            CheckPath(path);
            if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
        }
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);
}
