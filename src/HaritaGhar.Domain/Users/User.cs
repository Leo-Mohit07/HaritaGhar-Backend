using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

// The login identity. Customer and Partner profiles live in their own aggregates and point back
// here by UserId, so authentication rules (sessions, suspension, devices) never get tangled with
// marketplace data such as addresses or KYC documents.
public sealed class User : AggregateRoot
{
    private readonly List<RefreshToken> _refreshTokens = [];
    private readonly List<Device> _devices = [];

    private User(Guid id, PhoneNumber? phoneNumber, Email? email, UserRole role, DateTime nowUtc)
        : base(id)
    {
        PhoneNumber = phoneNumber;
        Email = email;
        Role = role;
        Status = UserStatus.PendingVerification;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    private User()
    {
    }

    public PhoneNumber? PhoneNumber { get; private set; }

    public Email? Email { get; private set; }

    public string? PasswordHash { get; private set; }

    public UserRole Role { get; private set; }

    public UserStatus Status { get; private set; }

    public bool IsPhoneVerified { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public DateTime? LastSignInAtUtc { get; private set; }

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    public IReadOnlyCollection<Device> Devices => _devices.AsReadOnly();

    public bool IsAdmin => Role is UserRole.Admin or UserRole.SuperAdmin;

    // Phone sign up is only for the marketplace roles. Admin accounts are created deliberately with
    // an email and password so a leaked OTP can never produce an admin.
    public static Result<User> RegisterWithVerifiedPhone(PhoneNumber phoneNumber, UserRole role, DateTime nowUtc)
    {
        if (role is not (UserRole.Customer or UserRole.Partner))
        {
            return UserErrors.RoleNotAllowedForPhoneSignUp;
        }

        // The caller only reaches this after a successful OTP check, so the account starts active.
        var user = new User(Guid.CreateVersion7(), phoneNumber, null, role, nowUtc)
        {
            IsPhoneVerified = true,
            Status = UserStatus.Active
        };

        user.RaiseDomainEvent(new UserRegisteredDomainEvent(user.Id, role));
        return user;
    }

    public static User CreateAdmin(Email email, string passwordHash, UserRole role, DateTime nowUtc)
    {
        if (role is not (UserRole.Admin or UserRole.SuperAdmin))
        {
            throw new InvalidOperationException("CreateAdmin only accepts Admin or SuperAdmin roles.");
        }

        var user = new User(Guid.CreateVersion7(), null, email, role, nowUtc)
        {
            PasswordHash = passwordHash,
            Status = UserStatus.Active
        };

        user.RaiseDomainEvent(new UserRegisteredDomainEvent(user.Id, role));
        return user;
    }

    public Result EnsureCanSignIn() => Status switch
    {
        UserStatus.Active => Result.Success(),
        UserStatus.Suspended => UserErrors.AccountSuspended,
        UserStatus.Deleted => UserErrors.AccountDeleted,
        _ => UserErrors.AccountNotVerified
    };

    // Starts a new session on a device. Partners are limited to one active device because they act on
    // jobs and payouts; letting an old phone stay signed in is how accounts get shared or hijacked.
    public RefreshToken StartSession(
        string refreshTokenHash,
        TimeSpan refreshLifetime,
        string deviceFingerprint,
        DevicePlatform platform,
        string? pushToken,
        string? appVersion,
        string ipAddress,
        DateTime nowUtc)
    {
        UpsertDevice(deviceFingerprint, platform, pushToken, appVersion, nowUtc);

        if (Role == UserRole.Partner)
        {
            foreach (var token in _refreshTokens.Where(t => t.IsActiveAt(nowUtc) && t.DeviceFingerprint != deviceFingerprint))
            {
                token.Revoke(nowUtc);
            }
        }

        var refreshToken = new RefreshToken(Id, refreshTokenHash, nowUtc.Add(refreshLifetime), deviceFingerprint, ipAddress, nowUtc);
        _refreshTokens.Add(refreshToken);

        LastSignInAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
        return refreshToken;
    }

    // Refresh token rotation: every refresh swaps the old token for a new one. If a token that was
    // already rotated shows up again, somebody has a copy of it, so we end every session for safety.
    public Result<RefreshToken> RotateRefreshToken(
        string presentedTokenHash,
        string newTokenHash,
        TimeSpan refreshLifetime,
        string deviceFingerprint,
        string ipAddress,
        DateTime nowUtc)
    {
        var existing = _refreshTokens.FirstOrDefault(t => t.TokenHash == presentedTokenHash);

        if (existing is null)
        {
            return UserErrors.RefreshTokenInvalid;
        }

        if (existing.IsRevoked)
        {
            RevokeAllSessions("Refresh token reuse detected.", nowUtc);
            RaiseDomainEvent(new SuspiciousTokenReuseDetectedDomainEvent(Id, ipAddress, deviceFingerprint));
            return UserErrors.SuspiciousActivity;
        }

        if (existing.IsExpiredAt(nowUtc))
        {
            return UserErrors.RefreshTokenExpired;
        }

        var canSignIn = EnsureCanSignIn();
        if (canSignIn.IsFailure)
        {
            return canSignIn.Error;
        }

        var replacement = new RefreshToken(Id, newTokenHash, nowUtc.Add(refreshLifetime), deviceFingerprint, ipAddress, nowUtc);
        existing.Revoke(nowUtc, replacement.Id);
        _refreshTokens.Add(replacement);

        UpdatedAtUtc = nowUtc;
        return replacement;
    }

    public void RevokeSession(string tokenHash, DateTime nowUtc)
    {
        _refreshTokens.FirstOrDefault(t => t.TokenHash == tokenHash)?.Revoke(nowUtc);
        UpdatedAtUtc = nowUtc;
    }

    public void RevokeAllSessions(string reason, DateTime nowUtc)
    {
        foreach (var token in _refreshTokens.Where(t => t.IsActiveAt(nowUtc)))
        {
            token.Revoke(nowUtc);
        }

        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new AllSessionsRevokedDomainEvent(Id, reason));
    }

    public Result DeactivateDevice(Guid deviceId, DateTime nowUtc)
    {
        var device = _devices.FirstOrDefault(d => d.Id == deviceId);

        if (device is null)
        {
            return UserErrors.DeviceNotFound;
        }

        device.Deactivate();

        foreach (var token in _refreshTokens.Where(t => t.IsActiveAt(nowUtc) && t.DeviceFingerprint == device.Fingerprint))
        {
            token.Revoke(nowUtc);
        }

        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    public Result Suspend(string reason, Guid suspendedBy, DateTime nowUtc)
    {
        if (Status == UserStatus.Deleted)
        {
            return UserErrors.AccountDeleted;
        }

        Status = UserStatus.Suspended;
        RevokeAllSessions($"Account suspended: {reason}", nowUtc);
        RaiseDomainEvent(new UserSuspendedDomainEvent(Id, reason, suspendedBy));
        return Result.Success();
    }

    public Result Reactivate(DateTime nowUtc)
    {
        if (Status != UserStatus.Suspended)
        {
            return UserErrors.NotSuspended;
        }

        Status = UserStatus.Active;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    private void UpsertDevice(string fingerprint, DevicePlatform platform, string? pushToken, string? appVersion, DateTime nowUtc)
    {
        var existing = _devices.FirstOrDefault(d => d.Fingerprint == fingerprint);

        if (existing is not null)
        {
            existing.RecordSignIn(platform, pushToken, appVersion, nowUtc);
            return;
        }

        _devices.Add(new Device(Id, fingerprint, platform, pushToken, appVersion, nowUtc));
    }
}
