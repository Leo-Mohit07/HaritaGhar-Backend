using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

// Long-lived session credential owned by a User. Only the SHA-256 hash of the token is stored, so a
// database read does not let anyone impersonate a signed-in user.
public sealed class RefreshToken : Entity
{
    internal RefreshToken(Guid userId, string tokenHash, DateTime expiresAtUtc, string deviceFingerprint, string ipAddress, DateTime nowUtc)
        : base(Guid.CreateVersion7())
    {
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAtUtc = expiresAtUtc;
        DeviceFingerprint = deviceFingerprint;
        IpAddress = ipAddress;
        CreatedAtUtc = nowUtc;
    }

    private RefreshToken()
    {
    }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    // Points at the token that replaced this one during rotation, which is what lets us tell a normal
    // refresh apart from someone replaying an old, stolen token.
    public Guid? ReplacedByTokenId { get; private set; }

    public string DeviceFingerprint { get; private set; } = string.Empty;

    public string IpAddress { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public bool IsRevoked => RevokedAtUtc.HasValue;

    public bool IsExpiredAt(DateTime nowUtc) => nowUtc >= ExpiresAtUtc;

    public bool IsActiveAt(DateTime nowUtc) => !IsRevoked && !IsExpiredAt(nowUtc);

    internal void Revoke(DateTime nowUtc, Guid? replacedByTokenId = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAtUtc = nowUtc;
        ReplacedByTokenId = replacedByTokenId;
    }
}
