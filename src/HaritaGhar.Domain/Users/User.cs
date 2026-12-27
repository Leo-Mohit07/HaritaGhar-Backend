using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

// The login identity. Customer and Partner profiles live in their own aggregates and point back
// here by UserId, so authentication rules (sessions, suspension, devices) never get tangled with
// marketplace data such as addresses or KYC documents.
public sealed class User : AggregateRoot
{
    public const int StaffNameMaxLength = 100;
    public const int MaxFailedSignIns = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    // Long enough to reach a new colleague over a weekend, short enough that a forgotten one is harmless.
    public static readonly TimeSpan TemporaryPasswordLifetime = TimeSpan.FromDays(3);

    private readonly List<RefreshToken> _refreshTokens = [];
    private readonly List<Device> _devices = [];

    private User(Guid id, PhoneNumber? phoneNumber, Email? email, UserRole role, DateTime nowUtc)
        : base(id)
    {
        PhoneNumber = phoneNumber;
        Email = email;
        Roles = [role];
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

    // Set only while the password is one an admin handed out. Until it is replaced it cannot open a session.
    public DateTime? TemporaryPasswordExpiresAtUtc { get; private set; }

    public string? StaffName { get; private set; }

    // What an Admin may do. Null for everyone else: a SuperAdmin may do everything, others hold no permissions.
    public Guid? StaffRoleId { get; private set; }

    public int FailedSignInCount { get; private set; }

    public DateTime? LockedUntilUtc { get; private set; }

    // Encrypted before it gets here. Present but not enabled means the phone app was not confirmed yet.
    public string? ProtectedTotpSecret { get; private set; }

    public bool IsMfaEnabled { get; private set; }

    // The time step of the last accepted code, so a code seen over someone's shoulder cannot be used again.
    public long? LastTotpStep { get; private set; }

    public List<string> RecoveryCodeHashes { get; private set; } = [];

    // Access tokens issued before this moment no longer work for staff.
    public DateTime? SessionsRevokedAtUtc { get; private set; }

    // Customer, Partner or both; or a single staff role. Never a mix, so a phone code can never open an admin account.
    public List<UserRole> Roles { get; private set; } = [];

    public UserStatus Status { get; private set; }

    public bool IsPhoneVerified { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public DateTime? LastSignInAtUtc { get; private set; }

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    public IReadOnlyCollection<Device> Devices => _devices.AsReadOnly();

    public bool IsAdmin => Has(UserRole.Admin) || IsSuperAdmin;

    public bool IsSuperAdmin => Has(UserRole.SuperAdmin);

    public bool Has(UserRole role) => Roles.Contains(role);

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

    // The first owner of a new installation, whose password comes from the server's own configuration.
    public static User CreateSuperAdmin(Email email, string passwordHash, DateTime nowUtc)
    {
        var user = new User(Guid.CreateVersion7(), null, email, UserRole.SuperAdmin, nowUtc)
        {
            PasswordHash = passwordHash,
            Status = UserStatus.Active
        };

        user.RaiseDomainEvent(new UserRegisteredDomainEvent(user.Id, UserRole.SuperAdmin));
        return user;
    }

    // No role means a SuperAdmin. The password is temporary because whoever created the account has seen it.
    public static User CreateStaff(string name, Email email, Guid? staffRoleId, string temporaryPasswordHash, DateTime nowUtc)
    {
        var user = CreateSuperAdmin(email, temporaryPasswordHash, nowUtc);
        var role = StaffRoleFor(staffRoleId);
        user.Roles = [role];
        user.ClearDomainEvents();
        user.RaiseDomainEvent(new UserRegisteredDomainEvent(user.Id, role));
        user.StaffName = name.Trim();
        user.StaffRoleId = staffRoleId;
        user.TemporaryPasswordExpiresAtUtc = nowUtc.Add(TemporaryPasswordLifetime);
        return user;
    }

    private static UserRole StaffRoleFor(Guid? staffRoleId) => staffRoleId is null ? UserRole.SuperAdmin : UserRole.Admin;

    public bool IsLockedAt(DateTime nowUtc) => LockedUntilUtc > nowUtc;

    // Everything about the old role ends now, so nobody keeps working with rights they no longer have.
    public Result ChangeStaffRole(Guid? staffRoleId, DateTime nowUtc)
    {
        if (!IsAdmin)
        {
            return UserErrors.NotStaff;
        }

        StaffRoleId = staffRoleId;
        Roles = [StaffRoleFor(staffRoleId)];
        RevokeAllSessions("Staff role changed.", nowUtc);
        return Result.Success();
    }

    public Result ResetPassword(string temporaryPasswordHash, DateTime nowUtc)
    {
        if (!IsAdmin)
        {
            return UserErrors.NotStaff;
        }

        PasswordHash = temporaryPasswordHash;
        TemporaryPasswordExpiresAtUtc = nowUtc.Add(TemporaryPasswordLifetime);
        ClearFailedSignIns();
        RevokeAllSessions("Password was reset by an admin.", nowUtc);
        return Result.Success();
    }

    public void ChangePassword(string passwordHash, DateTime nowUtc)
    {
        PasswordHash = passwordHash;
        TemporaryPasswordExpiresAtUtc = null;
        ClearFailedSignIns();
        RevokeAllSessions("Password was changed.", nowUtc);
    }

    // Starting again replaces an unconfirmed secret, for someone who closed the page before scanning the code.
    // An enabled one stays: otherwise a stolen password alone would be enough to move it to another phone.
    public Result BeginMfaSetup(string protectedTotpSecret, IEnumerable<string> recoveryCodeHashes, DateTime nowUtc)
    {
        if (IsMfaEnabled)
        {
            return UserErrors.MfaAlreadyEnabled;
        }

        ProtectedTotpSecret = protectedTotpSecret;
        RecoveryCodeHashes = [.. recoveryCodeHashes];
        LastTotpStep = null;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    // The first accepted code also proves the phone app is set up, which is what switches it on.
    public bool AcceptTotpStep(long step)
    {
        if (step <= LastTotpStep)
        {
            return false;
        }

        LastTotpStep = step;
        IsMfaEnabled = true;
        return true;
    }

    public bool UseRecoveryCode(string codeHash)
    {
        if (!IsMfaEnabled || !RecoveryCodeHashes.Contains(codeHash))
        {
            return false;
        }

        RecoveryCodeHashes = [.. RecoveryCodeHashes.Where(hash => hash != codeHash)];
        return true;
    }

    // For a lost phone. The next sign-in has to set up a new one.
    public Result ResetMfa(DateTime nowUtc)
    {
        if (!IsAdmin)
        {
            return UserErrors.NotStaff;
        }

        ProtectedTotpSecret = null;
        IsMfaEnabled = false;
        LastTotpStep = null;
        RecoveryCodeHashes = [];
        ClearFailedSignIns();
        RevokeAllSessions("Second factor was reset by an admin.", nowUtc);
        return Result.Success();
    }

    public void ClearFailedSignIns()
    {
        FailedSignInCount = 0;
        LockedUntilUtc = null;
    }

    public Result EnsureCanSignIn() => Status switch
    {
        UserStatus.Active => Result.Success(),
        UserStatus.Suspended => UserErrors.AccountSuspended,
        UserStatus.Deleted => UserErrors.AccountDeleted,
        _ => UserErrors.AccountNotVerified
    };

    // Lets someone who only sold start buying. Their sessions stay, they just gain the customer side.
    public Result BecomeCustomer(DateTime nowUtc) => AddRole(UserRole.Customer, nowUtc);

    // Lets a customer start selling. From here on the account can act on jobs and payouts, so the one device
    // rule for partners applies at once: every device except the one asking is signed out.
    public Result BecomePartner(Guid? currentSessionId, DateTime nowUtc)
    {
        if (Has(UserRole.Partner))
        {
            return Result.Success();
        }

        var added = AddRole(UserRole.Partner, nowUtc);
        if (added.IsSuccess)
        {
            // The session may have been refreshed since the access token was issued, but the device is the same.
            var currentDevice = _refreshTokens.FirstOrDefault(token => token.Id == currentSessionId)?.DeviceFingerprint;
            EndSessionsOnOtherDevices(currentDevice, nowUtc);
        }

        return added;
    }

    private Result AddRole(UserRole role, DateTime nowUtc)
    {
        if (IsAdmin)
        {
            return UserErrors.StaffCannotTrade;
        }

        // A suspended person can hold a working access token for a few more minutes. It must not gain them anything.
        var canSignIn = EnsureCanSignIn();
        if (canSignIn.IsFailure)
        {
            return canSignIn;
        }

        if (Has(role))
        {
            return Result.Success();
        }

        Roles = [.. Roles.Append(role).Order()];
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new UserRoleAddedDomainEvent(Id, role));
        return Result.Success();
    }

    private void EndSessionsOnOtherDevices(string? deviceFingerprint, DateTime nowUtc)
    {
        foreach (var token in _refreshTokens.Where(token => token.IsActiveAt(nowUtc) && token.DeviceFingerprint != deviceFingerprint))
        {
            token.Revoke(nowUtc);
        }
    }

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

        if (Has(UserRole.Partner))
        {
            EndSessionsOnOtherDevices(deviceFingerprint, nowUtc);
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

        // Ended by us, not swapped for a new one: a signed-out phone that has not noticed yet. Treating it as
        // theft would let a partner's old phone sign out the new one.
        if (existing is { IsRevoked: true, ReplacedByTokenId: null })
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

        SessionsRevokedAtUtc = nowUtc;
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
