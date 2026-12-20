// HKMultiplayerMOD, MIT, Yesid Robayo. See THIRD_PARTY.md.
using System.IO;
using System.Text;

namespace Hkmp.Game.Server.Save;

/// <summary>
/// Guardado que aguanta un cierre de golpe o un corte de luz (issue #19). El texto se escribe en un <c>.tmp</c>, se fuerza
/// al disco y solo entonces sustituye al archivo, cuya versión anterior queda como <c>.bak</c>. Sin forzarlo, Windows
/// puede renombrar el archivo antes de escribir su contenido, y tras un apagón queda vacío o lleno de ceros.
/// </summary>
internal static class SafeFile {
    private static readonly UTF8Encoding Utf8 = new(false);

    public static void Write(string path, string text) => Publish(path, text, true);

    private static void Flush(string temp, string text) {
        var bytes = Utf8.GetBytes(text);
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096,
                   FileOptions.WriteThrough)) {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
    }

    // An empty-slot preview grants no permission to replace a concurrent save.
    // Each writer must publish only its own flushed bytes.
    internal static void PublishNew(string path, string text) {
        var temp = path + "." + Path.GetRandomFileName() + ".tmp";
        try {
            Flush(temp, text);
            File.Move(temp, path);
        } finally {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    internal static void Publish(string path, string text, bool rotate) {
        var temp = path + ".tmp";
        Flush(temp, text);

        // Keep the current primary available until data and backup are published together.
        if (File.Exists(path)) {
            File.Replace(temp, path, rotate ? path + ".bak" : null);
        } else {
            File.Move(temp, path);
        }
    }

    // A temporary file has not crossed the publication boundary.
    public static string[] Candidates(string path) => new[] { path, path + ".bak" };
}
