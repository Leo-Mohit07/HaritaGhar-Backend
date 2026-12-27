namespace HaritaGhar.Application.Abstractions.Authentication;

// Secret is shown to the staff member once; ProtectedSecret is what we store.
public sealed record TotpSecret(string Secret, string ProtectedSecret);

// Time based codes as shown by Google Authenticator, Microsoft Authenticator and similar apps.
public interface ITotpService
{
    TotpSecret CreateSecret();

    string CreateSetupUri(string secret, string accountName);

    // Returns the time step the code belongs to, so the caller can refuse a code that was used before.
    long? FindStep(string protectedSecret, string code, DateTime nowUtc);
}
