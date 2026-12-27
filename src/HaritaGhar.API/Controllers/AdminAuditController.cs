using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Auditing;
using HaritaGhar.Domain.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/audit-log")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.AuditRead)]
public sealed class AdminAuditController(ISender sender) : ApiControllerBase(sender)
{
    // DateTimeOffset, because a plain time without a zone cannot be compared with what is stored.
    [HttpGet]
    [ProducesResponseType<PagedResponse<AuditEntryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? actorId,
        [FromQuery] Guid? subjectId,
        [FromQuery] string? action,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        FromResult(await Sender.Send(
            new ListAuditLogQuery(actorId, subjectId, action, from?.UtcDateTime, to?.UtcDateTime, page, pageSize), cancellationToken));
}
