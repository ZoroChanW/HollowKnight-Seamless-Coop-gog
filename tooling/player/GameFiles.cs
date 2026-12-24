using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// Steam discovery, game process detection and hashing adapted from HKMultiplayerMOD
// tools/installer/launcher/Common.cs af1e0ef0, MIT, Yesid Robayo.
namespace SeamlessCoop.Setup;

internal static class GameFiles {
    // Steam ships hollow_knight.exe; GOG ships "Hollow Knight.exe". Each has a matching _Data folder.
    internal static readonly string[] ExeNames = { "hollow_knight", "Hollow Knight" };

    private static string ExeName(string game) =>
        ExeNames.FirstOrDefault(name => File.Exists(Path.Combine(game, name + ".exe")));

    internal static string DataDir(string game) => Path.Combine(game, (ExeName(game) ?? ExeNames[0]) + "_Data");

    internal static bool HasStoreLibrary(string game) =>
        new[] { "steam_api64.dll", "Galaxy64.dll" }.Any(dll =>
            File.Exists(Path.Combine(DataDir(game), @"Plugins\x86_64", dll)));

    internal static string ToGameDir(string path) {
        try {
            if (string.IsNullOrWhiteSpace(path)) {
                return null;
            }

            path = path.Trim().Trim('"').Trim().TrimEnd('\\', '/');
            if (path.Length == 0) {
                return null;
            }

            if (path.EndsWith(":", StringComparison.Ordinal)) {
                path += "\\";
            }

            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) {
                path = Path.GetDirectoryName(path);
            }

            for (var i = 0; i < 3 && !string.IsNullOrEmpty(path); i++) {
                if (ExeName(path) != null) {
                    return Path.GetFullPath(path);
                }

                path = Path.GetDirectoryName(path);
            }
        } catch (ArgumentException) {

        } catch (NotSupportedException) {
        } catch (IOException) {
        }

        return null;
    }

    private static List<string> SteamLibraries() {
        var roots = new List<string>();
        AddRegistryValue(roots, RegistryHive.CurrentUser, @"Software\Valve\Steam", "SteamPath");
        AddRegistryValue(roots, RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
        AddRegistryValue(roots, RegistryHive.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"));

        var libraries = new List<string>();
        foreach (var root in roots) {
            libraries.Add(root);
            var vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
            try {
                if (!File.Exists(vdf)) {
                    continue;
                }

                foreach (var line in File.ReadAllLines(vdf, Encoding.UTF8)) {
                    var match = Regex.Match(line, "\"path\"\\s+\"([^\"]+)\"");
                    if (match.Success) {
                        libraries.Add(match.Groups[1].Value.Replace(@"\\", @"\"));
                    }
                }
            } catch (IOException) {
            } catch (UnauthorizedAccessException) {
            }
        }

        return libraries;
    }

    private static void AddRegistryValue(List<string> list, RegistryHive hive, string keyPath, string name) {
        try {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.OpenSubKey(keyPath);
            if (key?.GetValue(name) is string value && value.Length > 0) {
                list.Add(value.Replace('/', '\\'));
            }
        } catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) {
        }
    }

    internal static List<string> FindGameDirs() {
        var candidates = SteamLibraries().Select(library => Path.Combine(library, @"steamapps\common\Hollow Knight")).ToList();
        AddRegistryValue(candidates, RegistryHive.LocalMachine,
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 367520", "InstallLocation");
        AddRegistryValue(candidates, RegistryHive.LocalMachine,
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 367520", "InstallLocation");

        foreach (var key in new[] { @"SOFTWARE\WOW6432Node\GOG.com\Games\1308320804", @"SOFTWARE\GOG.com\Games\1308320804" }) {
            AddRegistryValue(candidates, RegistryHive.LocalMachine, key, "path");
        }

        string[] relatives = {
            @"SteamLibrary\steamapps\common\Hollow Knight", @"Steam\steamapps\common\Hollow Knight",
            @"Games\Steam\steamapps\common\Hollow Knight", @"Juegos\Steam\steamapps\common\Hollow Knight",
            @"Program Files (x86)\Steam\steamapps\common\Hollow Knight", @"GOG Games\Hollow Knight",
            @"Program Files (x86)\GOG Galaxy\Games\Hollow Knight", @"Games\Hollow Knight", @"Juegos\Hollow Knight"
        };
        foreach (var drive in DriveInfo.GetDrives()) {
            try {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) {
                    continue;
                }
            } catch (IOException) {
                continue;
            }

            candidates.AddRange(relatives.Select(relative => Path.Combine(drive.RootDirectory.FullName, relative)));
        }

        var found = new List<string>();
        foreach (var candidate in candidates) {
            var game = ToGameDir(candidate);
            if (game != null && HasStoreLibrary(game)
                && !found.Any(dir => string.Equals(dir, game, StringComparison.OrdinalIgnoreCase))) {
                found.Add(game);
            }
        }

        return found;
    }





    internal static int GameProcesses(string gameDir) {
        var prefix = gameDir.TrimEnd('\\') + "\\";
        var count = 0;
        foreach (var process in ExeNames.SelectMany(Process.GetProcessesByName)) {
            using (process) {
                string path = null;
                try {
                    path = process.MainModule?.FileName;
                } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) {
                }

                if (string.IsNullOrEmpty(path) || path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) {
                    count++;
                }
            }
        }

        return count;
    }

    internal static string Sha256(string file) {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(file);
        return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
    }
}
