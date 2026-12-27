using System.Security.Cryptography;
using System.Text;
using HaritaGhar.Application.Abstractions.Security;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Security;

// AES-256-GCM, which also detects tampering. Layout: version byte, 12 byte nonce, 16 byte tag, ciphertext.
// The version leaves room to change the key or algorithm later without guessing how old rows were written.
internal sealed class AesDataProtector(IOptions<EncryptionOptions> options) : IDataProtector
{
    private const byte Version = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int HeaderSize = 1 + NonceSize + TagSize;

    // Separate keys per use, so a weakness in one never helps with the other.
    private readonly byte[] _encryptionKey = DeriveKey(options.Value.Key, "encryption");
    private readonly byte[] _fingerprintKey = DeriveKey(options.Value.Key, "fingerprint");

    public byte[] Protect(ReadOnlySpan<byte> data, string purpose)
    {
        var output = new byte[HeaderSize + data.Length];
        output[0] = Version;
        var nonce = output.AsSpan(1, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_encryptionKey, TagSize);
        aes.Encrypt(nonce, data, output.AsSpan(HeaderSize), output.AsSpan(1 + NonceSize, TagSize), Encoding.UTF8.GetBytes(purpose));
        return output;
    }

    public byte[] Unprotect(ReadOnlySpan<byte> protectedData, string purpose)
    {
        if (protectedData.Length < HeaderSize || protectedData[0] != Version)
        {
            throw new CryptographicException("The protected data has an unknown format.");
        }

        var data = new byte[protectedData.Length - HeaderSize];
        using var aes = new AesGcm(_encryptionKey, TagSize);
        aes.Decrypt(
            protectedData.Slice(1, NonceSize),
            protectedData[HeaderSize..],
            protectedData.Slice(1 + NonceSize, TagSize),
            data,
            Encoding.UTF8.GetBytes(purpose));
        return data;
    }

    public string Fingerprint(string value) => Convert.ToHexStringLower(HMACSHA256.HashData(_fingerprintKey, Encoding.UTF8.GetBytes(value)));

    private static byte[] DeriveKey(string secret, string use) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret), 32, info: Encoding.UTF8.GetBytes($"haritaghar:{use}"));
}
