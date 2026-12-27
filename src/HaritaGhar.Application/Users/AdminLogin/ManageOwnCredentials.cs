using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Abstractions.Security;
using HaritaGhar.Application.Auditing;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Application.Staff;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.AdminLogin;

// Both commands take the email and password instead of a session, because a new staff member has to do
// them before they are allowed to have one.
public sealed record ChangeStaffPasswordCommand(string Email, string CurrentPassword, string NewPassword, string? Code, string IpAddress) : ICommand;

public sealed record SetUpMfaCommand(string Email, string Password, string IpAddress) : ICommand<MfaSetupResponse>;

// Shown once. The recovery codes each work one time, for signing in without the phone.
public sealed record MfaSetupResponse(string Secret, string SetupUri, IReadOnlyList<string> RecoveryCodes);

internal sealed class ChangeStaffPasswordCommandValidator : AbstractValidator<ChangeStaffPasswordCommand>
{
    public const int MinimumLength = 12;

    public ChangeStaffPasswordCommandValidator()
    {
        RuleFor(command => command.Email).NotEmpty().MaximumLength(Email.MaxLength);
        RuleFor(command => command.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(command => command.NewPassword).NotEmpty().MinimumLength(MinimumLength).MaximumLength(128);
        RuleFor(command => command.Code).MaximumLength(20);
    }
}

internal sealed class SetUpMfaCommandValidator : AbstractValidator<SetUpMfaCommand>
{
    public SetUpMfaCommandValidator()
    {
        RuleFor(command => command.Email).NotEmpty().MaximumLength(Email.MaxLength);
        RuleFor(command => command.Password).NotEmpty().MaximumLength(128);
    }
}

internal sealed class ManageOwnCredentialsHandlers(
    StaffCredentialChecker credentialChecker,
    IPasswordHasher passwordHasher,
    ITotpService totpService,
    IDataProtector dataProtector,
    IStaffAccessProvider accessProvider,
    StaffActivity activity,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<ChangeStaffPasswordCommand>,
      ICommandHandler<SetUpMfaCommand, MfaSetupResponse>
{
    private const int RecoveryCodeCount = 8;

    public async Task<Result> Handle(ChangeStaffPasswordCommand command, CancellationToken cancellationToken)
    {
        var check = await credentialChecker.CheckPasswordAsync(command.Email, command.CurrentPassword, cancellationToken);
        if (check.IsFailure)
        {
            return check.Error;
        }

        var staff = check.Value;
        if (staff.IsMfaEnabled)
        {
            var code = await credentialChecker.CheckCodeAsync(staff, command.Code, cancellationToken);
            if (code.IsFailure)
            {
                return code;
            }
        }

        if (command.NewPassword == command.CurrentPassword)
        {
            return UserErrors.SamePassword;
        }

        staff.ChangePassword(passwordHasher.Hash(command.NewPassword), timeProvider.GetUtcNow().UtcDateTime);
        activity.Record(staff, "ChangeOwnPassword", command.IpAddress);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await accessProvider.ForgetAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<MfaSetupResponse>> Handle(SetUpMfaCommand command, CancellationToken cancellationToken)
    {
        var check = await credentialChecker.CheckPasswordAsync(command.Email, command.Password, cancellationToken);
        if (check.IsFailure)
        {
            return check.Error;
        }

        // Whoever handed out the temporary password still knows it, and must not be able to set up the phone.
        var staff = check.Value;
        if (staff.TemporaryPasswordExpiresAtUtc is not null)
        {
            return UserErrors.PasswordChangeRequired;
        }

        var secret = totpService.CreateSecret();
        string[] recoveryCodes = [.. Enumerable.Range(0, RecoveryCodeCount).Select(_ => SecretCodes.RecoveryCode())];

        var setup = staff.BeginMfaSetup(secret.ProtectedSecret, recoveryCodes.Select(dataProtector.Fingerprint), timeProvider.GetUtcNow().UtcDateTime);
        if (setup.IsFailure)
        {
            return setup.Error;
        }

        activity.Record(staff, "SetUpAuthenticator", command.IpAddress);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new MfaSetupResponse(secret.Secret, totpService.CreateSetupUri(secret.Secret, staff.Email!.Value), recoveryCodes);
    }
}
