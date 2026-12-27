using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Auditing;
using HaritaGhar.Application.Users.Common;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.AdminLogin;

public sealed record AdminLoginCommand(string Email, string Password, string? Code, string DeviceFingerprint, string IpAddress) : ICommand<AuthTokenResponse>;

internal sealed class AdminLoginCommandValidator : AbstractValidator<AdminLoginCommand>
{
    public AdminLoginCommandValidator()
    {
        RuleFor(command => command.Email).NotEmpty().EmailAddress().MaximumLength(Email.MaxLength);
        RuleFor(command => command.Password).NotEmpty().MaximumLength(128);
        RuleFor(command => command.Code).MaximumLength(20);
        RuleFor(command => command.DeviceFingerprint).ValidDeviceFingerprint();
    }
}

internal sealed class AdminLoginCommandHandler(
    StaffCredentialChecker credentialChecker,
    ITokenService tokenService,
    StaffActivity activity,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<AdminLoginCommand, AuthTokenResponse>
{
    public async Task<Result<AuthTokenResponse>> Handle(AdminLoginCommand command, CancellationToken cancellationToken)
    {
        var check = await credentialChecker.CheckPasswordAsync(command.Email, command.Password, cancellationToken);
        if (check.IsFailure)
        {
            return check.Error;
        }

        var user = check.Value;
        if (user.TemporaryPasswordExpiresAtUtc is not null)
        {
            return UserErrors.PasswordChangeRequired;
        }

        var code = await credentialChecker.CheckCodeAsync(user, command.Code, cancellationToken);
        if (code.IsFailure)
        {
            return code.Error;
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var refreshToken = tokenService.GenerateRefreshToken();
        var session = user.StartSession(
            refreshToken.TokenHash,
            tokenService.GetRefreshTokenLifetime(user),
            command.DeviceFingerprint,
            DevicePlatform.Web,
            pushToken: null,
            appVersion: null,
            command.IpAddress,
            nowUtc);

        activity.Record(user, "SignIn", command.IpAddress);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var accessToken = tokenService.CreateAccessToken(user, session);
        return new AuthTokenResponse(
            accessToken.Token, accessToken.ExpiresAtUtc, refreshToken.RawToken, session.ExpiresAtUtc, user.Id, [.. user.Roles.Select(role => role.ToString())], IsNewUser: false);
    }
}
