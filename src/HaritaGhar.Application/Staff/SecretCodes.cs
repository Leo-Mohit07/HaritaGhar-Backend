using System.Security.Cryptography;

namespace HaritaGhar.Application.Staff;

internal static class SecretCodes
{
    // No 0, O, 1, I or L, because these get read out over the phone.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string TemporaryPassword() => RandomNumberGenerator.GetString(Alphabet, 16);

    public static string RecoveryCode() => RandomNumberGenerator.GetString(Alphabet, 10);

    // People type them in lower case and with the spaces or dashes they wrote down.
    public static string Normalise(string code) => new([.. code.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant)]);
}
