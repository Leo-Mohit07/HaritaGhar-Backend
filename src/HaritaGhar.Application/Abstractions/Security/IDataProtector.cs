namespace HaritaGhar.Application.Abstractions.Security;

// Encrypts the few things that must stay secret even if someone copies the database: KYC files and
// authenticator secrets. The key lives in configuration, never in the database.
public interface IDataProtector
{
    // The purpose is bound to the result, so an encrypted value moved to another record does not decrypt there.
    byte[] Protect(ReadOnlySpan<byte> data, string purpose);

    byte[] Unprotect(ReadOnlySpan<byte> protectedData, string purpose);

    // A keyed hash for short secrets such as recovery codes, which a plain hash would leave guessable.
    string Fingerprint(string value);
}
