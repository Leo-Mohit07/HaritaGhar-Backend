using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Users.Common;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.AdminLogin;

public sealed record AdminLoginCommand(string Email, string Password, string DeviceFingerprint, string IpAddress) : ICommand<AuthTokenResponse>;

internal sealed class AdminLoginCommandValidator : AbstractValidator<AdminLoginCommand>
{
    public AdminLoginCommandValidator()
    {
        RuleFor(command => command.Email).NotEmpty().EmailAddress().MaximumLength(Email.MaxLength);
        RuleFor(command => command.Password).NotEmpty().MaximumLength(128);
        RuleFor(command => command.DeviceFingerprint).ValidDeviceFingerprint();
    }
}

internal sealed class AdminLoginCommandHandler(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<AdminLoginCommand, AuthTokenResponse>
{
    public async Task<Result<AuthTokenResponse>> Handle(AdminLoginCommand command, CancellationToken cancellationToken)
    {
        var email = Email.Create(command.Email);
        if (email.IsFailure)
        {
            return UserErrors.InvalidCredentials;
        }

        var user = await userRepository.GetByEmailAsync(email.Value, cancellationToken);

        // The same error for "no such admin", "wrong password" and "not an admin" so the endpoint does
        // not reveal which admin email addresses exist.
        if (user is null || !user.IsAdmin || user.PasswordHash is null || !passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            return UserErrors.InvalidCredentials;
        }

        var canSignIn = user.EnsureCanSignIn();
        if (canSignIn.IsFailure)
        {
            return canSignIn.Error;
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var refreshToken = tokenService.GenerateRefreshToken();
        var session = user.StartSession(
            refreshToken.TokenHash,
            tokenService.GetRefreshTokenLifetime(user.Role),
            command.DeviceFingerprint,
            DevicePlatform.Web,
            pushToken: null,
            appVersion: null,
            command.IpAddress,
            nowUtc);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var accessToken = tokenService.CreateAccessToken(user);
        return new AuthTokenResponse(
            accessToken.Token, accessToken.ExpiresAtUtc, refreshToken.RawToken, session.ExpiresAtUtc, user.Id, user.Role.ToString(), IsNewUser: false);
    }
}
