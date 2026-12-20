using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.GetCurrentUser;

public sealed record GetCurrentUserQuery : IQuery<CurrentUserResponse>;

public sealed record DeviceResponse(Guid Id, string Platform, string? AppVersion, bool IsActive, DateTime LastSeenAtUtc);

public sealed record CurrentUserResponse(
    Guid Id,
    string? PhoneNumber,
    string? Email,
    string Role,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? LastSignInAtUtc,
    IReadOnlyList<DeviceResponse> Devices);

internal sealed class GetCurrentUserQueryHandler(IUserRepository userRepository, ICurrentUser currentUser)
    : IQueryHandler<GetCurrentUserQuery, CurrentUserResponse>
{
    public async Task<Result<CurrentUserResponse>> Handle(GetCurrentUserQuery query, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(currentUser.UserId, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        return new CurrentUserResponse(
            user.Id,
            user.PhoneNumber?.Value,
            user.Email?.Value,
            user.Role.ToString(),
            user.Status.ToString(),
            user.CreatedAtUtc,
            user.LastSignInAtUtc,
            [.. user.Devices
                .OrderByDescending(device => device.LastSeenAtUtc)
                .Select(device => new DeviceResponse(device.Id, device.Platform.ToString(), device.AppVersion, device.IsActive, device.LastSeenAtUtc))]);
    }
}
