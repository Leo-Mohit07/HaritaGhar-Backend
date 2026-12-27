using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Users.Common;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.RefreshSession;

internal sealed class RefreshSessionCommandHandler(
    IUserRepository userRepository,
    ITokenService tokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<RefreshSessionCommand, AuthTokenResponse>
{
    public async Task<Result<AuthTokenResponse>> Handle(RefreshSessionCommand command, CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var presentedHash = tokenService.HashRefreshToken(command.RefreshToken);

        var user = await userRepository.GetByRefreshTokenHashAsync(presentedHash, cancellationToken);
        if (user is null)
        {
            return UserErrors.RefreshTokenInvalid;
        }

        var replacement = tokenService.GenerateRefreshToken();
        var rotation = user.RotateRefreshToken(
            presentedHash,
            replacement.TokenHash,
            tokenService.GetRefreshTokenLifetime(user),
            command.DeviceFingerprint,
            command.IpAddress,
            nowUtc);

        // Saved even on failure: when reuse is detected the aggregate has just revoked every session,
        // and that revocation is the whole point of the check.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (rotation.IsFailure)
        {
            return rotation.Error;
        }

        var accessToken = tokenService.CreateAccessToken(user, rotation.Value);

        return new AuthTokenResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            replacement.RawToken,
            rotation.Value.ExpiresAtUtc,
            user.Id,
            [.. user.Roles.Select(role => role.ToString())],
            IsNewUser: false);
    }
}
