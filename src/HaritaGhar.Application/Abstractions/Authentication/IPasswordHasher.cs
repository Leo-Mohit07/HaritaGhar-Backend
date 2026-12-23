namespace HaritaGhar.Application.Abstractions.Authentication;

// Only admins use passwords; customers and partners sign in with OTP.
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}
