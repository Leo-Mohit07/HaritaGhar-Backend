using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Contracts.Authorization;
using HaritaGhar.Domain.Authorization;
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

    [HttpPost]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateRoleRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new CreateRoleCommand(request.Name, request.Description, request.Permissions ?? []), cancellationToken), "/api/v1/admin/roles");

    [HttpPut("{roleId:guid}")]
    public async Task<IActionResult> Update(Guid roleId, UpdateRoleRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new UpdateRoleCommand(roleId, request.Name, request.Description), cancellationToken));

    [HttpDelete("{roleId:guid}")]
    public async Task<IActionResult> Delete(Guid roleId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new DeleteRoleCommand(roleId), cancellationToken));

    [HttpPost("{roleId:guid}/permissions")]
    public async Task<IActionResult> Grant(Guid roleId, ChangeRolePermissionRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ChangeRolePermissionCommand(roleId, request.Permission, Grant: true), cancellationToken));

    [HttpDelete("{roleId:guid}/permissions/{permission}")]
    public async Task<IActionResult> Revoke(Guid roleId, string permission, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ChangeRolePermissionCommand(roleId, permission, Grant: false), cancellationToken));
}
