using System.Text;
using Org.BouncyCastle.Security;

namespace Hkmp.Networking;

// RoomCode from HKMultiplayerMOD 999e9563 (Yesid Robayo, MIT). See THIRD_PARTY.md.
// Used only for admission inside HKMP's encrypted login.
internal static class RoomCode {
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public const int Length = 8;

    public static string Generate() {
        var random = new SecureRandom();
        var builder = new StringBuilder(Length + 1);
        for (var i = 0; i < Length; i++) {
            if (i == Length / 2) {
                builder.Append('-');
            }

            builder.Append(Alphabet[random.Next(Alphabet.Length)]);
        }

        return builder.ToString();
    }

    public static string Normalize(string input) {
        if (string.IsNullOrEmpty(input)) {
            return string.Empty;
        }

        var builder = new StringBuilder(input.Length);
        foreach (var c in input) {
            if (c == '-' || char.IsWhiteSpace(c)) {
                continue;
            }

            builder.Append(char.ToUpperInvariant(c));
        }

        return builder.ToString();
    }

    public static bool IsValid(string normalized) {
        if (normalized == null || normalized.Length != Length) {
            return false;
        }

        foreach (var c in normalized) {
            if (Alphabet.IndexOf(c) < 0) {
                return false;
            }
        }

        return true;
    }
}
