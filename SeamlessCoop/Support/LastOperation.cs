using System;
using System.IO;
using System.Text;

namespace Hkmp.Support;

// Single local result code from an explicit install/repair action. A missing
// marker never blocks Setup. Paths, messages and configuration never enter it.
internal static class LastOperation {
    private static readonly string[] Reasons = {
        "success", "removed", "prepared", "busy", "choose", "permission", "link", "isolation", "version",
        "payload", "build", "close", "conflict", "profile", "receipt", "changed", "inventory", "failed",
        "newer", "platform", "signature", "invalid", "hash", "size", "expired", "network"
    };

    private static string Name(string root, bool update) => Path.Combine(root, update ? "update.result" : "setup.result");

#if INSTALL_TOOL
    internal static void Write(bool update, string value) {
        try {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return;
            Store(local, update, value);
        } catch (Exception) { /* No diagnostic dependency on writes. */ }
    }

    private static void Store(string local, bool update, string value) {
        var root = Path.Combine(local, "SeamlessCoopSteam");
        SeamlessCoop.Setup.Transaction.CheckPath(root);
        Directory.CreateDirectory(root);
        var target = Name(root, update);
        SeamlessCoop.Setup.Transaction.CheckPath(target);
        var temp = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
        try {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) {
                var bytes = Encoding.ASCII.GetBytes(Array.IndexOf(Reasons, value) >= 0 ? value : "failed");
                stream.Write(bytes, 0, bytes.Length);
            }
            if (File.Exists(target)) File.Replace(temp, target, null);
            else File.Move(temp, target);
        } finally { File.Delete(temp); }
    }
#else
    internal static string Read(string home, bool update) {
        var file = Name(home, update);
        if (!File.Exists(file) || new FileInfo(file).Length > 32) return "unknown";
        Report.NoLinks(file);
        var reason = File.ReadAllText(file, Encoding.ASCII);
        return Array.IndexOf(Reasons, reason) >= 0 ? reason : "unknown";
    }
#endif
}
