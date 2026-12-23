using HaritaGhar.Application.Abstractions.Authentication;

namespace HaritaGhar.Infrastructure.Authentication;

// Work factor 12 takes roughly 250 ms per hash on a typical server: unnoticeable for an admin login,
// expensive enough to make offline cracking of a leaked hash impractical.
internal sealed class BCryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 12;

    public string Hash(string password) => BCrypt.Net.BCrypt.EnhancedHashPassword(password, WorkFactor);

    public bool Verify(string password, string passwordHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.EnhancedVerify(password, passwordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            // A malformed hash in the database should read as "wrong password", not crash the login.
            return false;
        }
    }
}
