using HaritaGhar.Domain.Authorization;
using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Users.Suspension;
using HaritaGhar.Contracts.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/users")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.UsersSuspend)]
public sealed class AdminUsersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpPost("{userId:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid userId, SuspendUserRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SuspendUserCommand(userId, request.Reason), cancellationToken));

    [HttpPost("{userId:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid userId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ReactivateUserCommand(userId), cancellationToken));
}
