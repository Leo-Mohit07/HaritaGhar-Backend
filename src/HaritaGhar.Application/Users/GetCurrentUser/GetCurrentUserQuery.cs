using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.GetCurrentUser;

public sealed record GetCurrentUserQuery : IQuery<CurrentUserResponse>;

public sealed record DeviceResponse(Guid Id, string Platform, string? AppVersion, bool IsActive, DateTime LastSeenAtUtc);

public sealed record CurrentUserResponse(
    Guid Id,
    string? PhoneNumber,
    string? Email,
    IReadOnlyList<string> Roles,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? LastSignInAtUtc,
    IReadOnlyList<DeviceResponse> Devices,
    string? Name,

    // For staff, so the admin panel can hide what they cannot use. The API checks again on every call.
    IReadOnlyList<string> Permissions);

internal sealed class GetCurrentUserQueryHandler(IUserRepository userRepository, ICurrentUser currentUser, IStaffAccessProvider accessProvider)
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
            [.. user.Roles.Select(role => role.ToString())],
            user.Status.ToString(),
            user.CreatedAtUtc,
            user.LastSignInAtUtc,
            [.. user.Devices
                .OrderByDescending(device => device.LastSeenAtUtc)
                .Select(device => new DeviceResponse(device.Id, device.Platform.ToString(), device.AppVersion, device.IsActive, device.LastSeenAtUtc))],
            user.StaffName,
            user.IsAdmin ? (await accessProvider.GetAsync(user.Id, cancellationToken)).Permissions : []);
    }
}
