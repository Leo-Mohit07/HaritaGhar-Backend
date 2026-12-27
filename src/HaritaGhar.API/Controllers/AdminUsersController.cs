using HaritaGhar.Domain.Authorization;
using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Users.Administration;
using HaritaGhar.Application.Users.Suspension;
using HaritaGhar.Domain.Users;
using HaritaGhar.Contracts.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/users")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
public sealed class AdminUsersController(ISender sender) : ApiControllerBase(sender)
{
    [HasPermission(Permissions.UsersRead)]
    [HttpGet]
    [ProducesResponseType<PagedResponse<UserSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? role,
        [FromQuery] string? status,
        [FromQuery] string? phoneNumber,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        UserRole? parsedRole = string.IsNullOrWhiteSpace(role) ? null : ParseEnum<UserRole>(role);
        UserStatus? parsedStatus = string.IsNullOrWhiteSpace(status) ? null : ParseEnum<UserStatus>(status);
        return FromResult(await Sender.Send(new ListUsersQuery(parsedRole, parsedStatus, phoneNumber, page, pageSize), cancellationToken));
    }

    [HasPermission(Permissions.UsersRead)]
    [HttpGet("{userId:guid}")]
    [ProducesResponseType<UserDetailResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid userId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetUserQuery(userId), cancellationToken));

    [HasPermission(Permissions.UsersSuspend)]
    [HttpPost("{userId:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid userId, SuspendUserRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SuspendUserCommand(userId, request.Reason), cancellationToken));

    [HasPermission(Permissions.UsersSuspend)]
    [HttpPost("{userId:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid userId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ReactivateUserCommand(userId), cancellationToken));
}
