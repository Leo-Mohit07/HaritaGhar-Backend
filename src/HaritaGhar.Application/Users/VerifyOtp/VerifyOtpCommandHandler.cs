using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Users.Common;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Application.Users.VerifyOtp;

internal sealed class VerifyOtpCommandHandler(
    IOtpRequestRepository otpRequestRepository,
    IUserRepository userRepository,
    ITokenService tokenService,
    IUnitOfWork unitOfWork,
    IOptions<OtpOptions> otpOptions,
    TimeProvider timeProvider)
    : ICommandHandler<VerifyOtpCommand, AuthTokenResponse>
{
    public async Task<Result<AuthTokenResponse>> Handle(VerifyOtpCommand command, CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var otpRequest = await otpRequestRepository.GetByIdAsync(command.OtpRequestId, cancellationToken);
        if (otpRequest is null)
        {
            return UserErrors.OtpRequestNotFound;
        }

        var verification = otpRequest.Verify(command.Code, otpOptions.Value.Pepper, nowUtc);
        if (verification.IsFailure)
        {
            // The failed attempt must be persisted, otherwise the three-attempt limit could be bypassed
            // by simply retrying forever.
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return verification.Error;
        }

        var user = await userRepository.GetByPhoneAsync(otpRequest.PhoneNumber, cancellationToken);
        var isNewUser = user is null;

        if (user is null)
        {
            var registration = User.RegisterWithVerifiedPhone(otpRequest.PhoneNumber, command.Role, nowUtc);
            if (registration.IsFailure)
            {
                return registration.Error;
            }

            user = registration.Value;
            userRepository.Add(user);
        }
        else
        {
            var canSignIn = user.EnsureCanSignIn();
            if (canSignIn.IsFailure)
            {
                return canSignIn.Error;
            }
        }

        var refreshToken = tokenService.GenerateRefreshToken();
        var session = user.StartSession(
            refreshToken.TokenHash,
            tokenService.GetRefreshTokenLifetime(user),
            command.DeviceFingerprint,
            command.Platform,
            command.PushToken,
            command.AppVersion,
            command.IpAddress,
            nowUtc);

        // One SaveChanges commits the used OTP, the new user (if any) and the session together, so a
        // crash in between cannot leave a consumed code without a usable session.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var accessToken = tokenService.CreateAccessToken(user, session);

        return new AuthTokenResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            refreshToken.RawToken,
            session.ExpiresAtUtc,
            user.Id,
            [.. user.Roles.Select(role => role.ToString())],
            isNewUser);
    }
}
