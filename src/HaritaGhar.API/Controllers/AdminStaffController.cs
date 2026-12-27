using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Staff;
using HaritaGhar.Application.Users.Suspension;
using HaritaGhar.Contracts.Auth;
using HaritaGhar.Contracts.Staff;
using HaritaGhar.Domain.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/staff")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.StaffManage)]
public sealed class AdminStaffController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<StaffResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListStaffQuery(), cancellationToken));

    [HttpPost]
    [ProducesResponseType<TemporaryPasswordResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Add(AddStaffRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new AddStaffCommand(request.Name, request.Email, request.RoleId, request.IsSuperAdmin), cancellationToken), "/api/v1/admin/staff");

    [HttpPut("{staffId:guid}/role")]
    public async Task<IActionResult> ChangeRole(Guid staffId, ChangeStaffRoleRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ChangeStaffRoleCommand(staffId, request.RoleId, request.IsSuperAdmin), cancellationToken));

    [HttpPost("{staffId:guid}/reset-password")]
    [ProducesResponseType<TemporaryPasswordResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ResetPassword(Guid staffId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ResetStaffPasswordCommand(staffId), cancellationToken));

    [HttpPost("{staffId:guid}/reset-mfa")]
    public async Task<IActionResult> ResetMfa(Guid staffId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ResetStaffMfaCommand(staffId), cancellationToken));

    [HttpPost("{staffId:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid staffId, SuspendUserRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SuspendUserCommand(staffId, request.Reason), cancellationToken));

    [HttpPost("{staffId:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid staffId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ReactivateUserCommand(staffId), cancellationToken));
}
