using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Security;
using HaritaGhar.Application.Staff;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Logging;

namespace HaritaGhar.Application.Users.AdminLogin;

// The checks shared by signing in, changing a password and setting up an authenticator app, so none of the
// three can become an easier way to guess a password than the others.
internal sealed class StaffCredentialChecker(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    ITotpService totpService,
    IDataProtector dataProtector,
    TimeProvider timeProvider,
    ILogger<StaffCredentialChecker> logger)
{
    // A valid hash of a password nobody knows. Checking it for unknown emails costs the same quarter of a
    // second as a real check, so the reply time does not tell which emails belong to staff.
    private static string? _decoyHash;

    public async Task<Result<User>> CheckPasswordAsync(string rawEmail, string password, CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var email = Email.Create(rawEmail);
        var user = email.IsSuccess ? await userRepository.GetByEmailAsync(email.Value, cancellationToken) : null;
        var staff = user is { IsAdmin: true } ? user : null;

        _decoyHash ??= passwordHasher.Hash(Guid.NewGuid().ToString());
        var isCorrect = passwordHasher.Verify(password, staff?.PasswordHash ?? _decoyHash) && staff?.PasswordHash is not null;

        // A locked account gives the same answer even for the right password. Saying otherwise would let
        // someone keep guessing during the lock and learn when they hit it.
        if (staff is null || staff.IsLockedAt(nowUtc))
        {
            return UserErrors.InvalidCredentials;
        }

        if (!isCorrect)
        {
            return await FailAsync(staff, cancellationToken);
        }

        var canSignIn = staff.EnsureCanSignIn();
        if (canSignIn.IsFailure)
        {
            return canSignIn.Error;
        }

        return staff.TemporaryPasswordExpiresAtUtc <= nowUtc ? UserErrors.TemporaryPasswordExpired : staff;
    }

    // Changes the user (the code counts as used), so the caller has to save.
    public async Task<Result> CheckCodeAsync(User staff, string? code, CancellationToken cancellationToken)
    {
        if (staff.ProtectedTotpSecret is null)
        {
            return UserErrors.MfaSetupRequired;
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return staff.IsMfaEnabled ? UserErrors.MfaCodeRequired : UserErrors.MfaSetupRequired;
        }

        var normalised = SecretCodes.Normalise(code);
        var step = totpService.FindStep(staff.ProtectedTotpSecret, normalised, timeProvider.GetUtcNow().UtcDateTime);
        var isAccepted = step is { } value ? staff.AcceptTotpStep(value) : staff.UseRecoveryCode(dataProtector.Fingerprint(normalised));
        if (!isAccepted)
        {
            return (await FailAsync(staff, cancellationToken)).Error;
        }

        staff.ClearFailedSignIns();
        return Result.Success();
    }

    private async Task<Result<User>> FailAsync(User staff, CancellationToken cancellationToken)
    {
        await userRepository.RecordFailedSignInAsync(staff.Id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        logger.LogWarning("Failed staff sign-in for {UserId}, {FailedSignInCount} before this one", staff.Id, staff.FailedSignInCount);
        return UserErrors.InvalidCredentials;
    }
}
