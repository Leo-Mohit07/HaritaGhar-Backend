using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Security;

namespace HaritaGhar.Infrastructure.Authentication;

// RFC 6238 with the settings every authenticator app supports: SHA-1, six digits, 30 seconds. SHA-1's known
// weaknesses do not affect this use, and several popular apps silently ignore a request for anything else.
internal sealed class TotpService(IDataProtector dataProtector) : ITotpService
{
    private const string Purpose = "totp";
    private const string Issuer = "HaritaGhar";
    private const int SecretBytes = 20;
    private const int Digits = 6;
    private const int StepSeconds = 30;

    // One step either way covers a phone clock that is slightly off and codes typed at the last second.
    private const int AllowedDrift = 1;

    public TotpSecret CreateSecret()
    {
        var secret = RandomNumberGenerator.GetBytes(SecretBytes);
        return new TotpSecret(ToBase32(secret), Convert.ToBase64String(dataProtector.Protect(secret, Purpose)));
    }

    public string CreateSetupUri(string secret, string accountName) =>
        $"otpauth://totp/{Issuer}:{Uri.EscapeDataString(accountName)}?secret={secret}&issuer={Issuer}&digits={Digits}&period={StepSeconds}";

    public long? FindStep(string protectedSecret, string code, DateTime nowUtc)
    {
        if (code.Length != Digits)
        {
            return null;
        }

        var secret = dataProtector.Unprotect(Convert.FromBase64String(protectedSecret), Purpose);
        var current = new DateTimeOffset(nowUtc, TimeSpan.Zero).ToUnixTimeSeconds() / StepSeconds;
        long? match = null;

        // Checks every candidate even after a match, so timing says nothing about which one it was.
        for (var step = current - AllowedDrift; step <= current + AllowedDrift; step++)
        {
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(ComputeCode(secret, step)), Encoding.ASCII.GetBytes(code)))
            {
                match = step;
            }
        }

        return match;
    }

    internal static string ComputeCode(byte[] secret, long step)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(secret, counter);

        var offset = hash[^1] & 0x0F;
        var number = (BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset)) & int.MaxValue) % 1_000_000;
        return number.ToString("D6", CultureInfo.InvariantCulture);
    }

    private static string ToBase32(byte[] data)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new StringBuilder(data.Length * 8 / 5);
        var buffer = 0;
        var bits = 0;

        // 20 bytes divide evenly into 5 bit groups, so there is never a remainder to pad.
        foreach (var value in data)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                result.Append(alphabet[(buffer >> bits) & 31]);
            }
        }

        return result.ToString();
    }
}
