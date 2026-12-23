using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Contracts.Authorization;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/roles")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.RolesManage)]
public sealed class AdminRolesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<RolesAndPermissionsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListRolesQuery(), cancellationToken));

    [HttpPost("{role}/permissions")]
    public async Task<IActionResult> Grant(string role, ChangeRolePermissionRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ChangeRolePermissionCommand(ParseEnum<UserRole>(role), request.Permission, Grant: true), cancellationToken));

    [HttpDelete("{role}/permissions/{permission}")]
    public async Task<IActionResult> Revoke(string role, string permission, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ChangeRolePermissionCommand(ParseEnum<UserRole>(role), permission, Grant: false), cancellationToken));
}
