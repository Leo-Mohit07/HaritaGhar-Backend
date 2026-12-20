using System.Security.Cryptography;
using System.Text;
using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

// OTP codes are stored only as an HMAC so a database leak does not hand out working codes. A plain
// hash is not enough because a six digit code has only a million possibilities; the server-side
// pepper makes brute forcing the stored value useless without also stealing the configuration.
public sealed class HashedSecret : ValueObject
{
    private HashedSecret(string hash) => Hash = hash;

    public string Hash { get; }

    public static HashedSecret Create(string plaintext, string pepper)
    {
        var hashBytes = HMACSHA256.HashData(Encoding.UTF8.GetBytes(pepper), Encoding.UTF8.GetBytes(plaintext));
        return new HashedSecret(Convert.ToHexStringLower(hashBytes));
    }

    public static HashedSecret FromPersisted(string hash) => new(hash);

    // Constant time comparison so response timing cannot be used to guess the code digit by digit.
    public bool Matches(string candidatePlaintext, string pepper) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Hash),
            Encoding.UTF8.GetBytes(Create(candidatePlaintext, pepper).Hash));

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return Hash;
    }

    public override string ToString() => "[protected]";
}
