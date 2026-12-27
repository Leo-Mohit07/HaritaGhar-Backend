using HaritaGhar.Domain.Authorization;
using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Partners;
using HaritaGhar.Contracts.Partners;
using HaritaGhar.Domain.Partners;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/partners")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.PartnersRead)]
public sealed class AdminPartnersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<PartnerSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        PartnerStatus? parsedStatus = string.IsNullOrWhiteSpace(status) ? null : ParseEnum<PartnerStatus>(status);
        return FromResult(await Sender.Send(new ListPartnersQuery(parsedStatus, page, pageSize), cancellationToken));
    }

    [HttpGet("{partnerId:guid}")]
    [ProducesResponseType<PartnerProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid partnerId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetPartnerQuery(partnerId), cancellationToken));

    // Always a download, never shown inside the page, because the file comes from a stranger.
    [HasPermission(Permissions.PartnersKyc)]
    [HttpGet("{partnerId:guid}/documents/{documentId:guid}/file")]
    [Produces("image/jpeg", "image/png", "application/pdf")]
    public async Task<IActionResult> DownloadDocument(Guid partnerId, Guid documentId, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new GetPartnerDocumentFileQuery(partnerId, documentId), cancellationToken);
        if (result.IsFailure)
        {
            return Problem(result.Error);
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HasPermission(Permissions.PartnersReview)]
    [HttpPost("{partnerId:guid}/documents/{documentId:guid}/review")]
    public async Task<IActionResult> ReviewDocument(Guid partnerId, Guid documentId, ReviewPartnerDocumentRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ReviewPartnerDocumentCommand(partnerId, documentId, request.Approve, request.RejectionReason), cancellationToken));

    [HasPermission(Permissions.PartnersReview)]
    [HttpPost("{partnerId:guid}/activate")]
    public async Task<IActionResult> Activate(Guid partnerId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ActivatePartnerCommand(partnerId), cancellationToken));

    [HasPermission(Permissions.PartnersReview)]
    [HttpPost("{partnerId:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid partnerId, SuspendPartnerRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SuspendPartnerCommand(partnerId, request.Reason), cancellationToken));

    [HasPermission(Permissions.PartnersReview)]
    [HttpPost("{partnerId:guid}/reinstate")]
    public async Task<IActionResult> Reinstate(Guid partnerId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ReinstatePartnerCommand(partnerId), cancellationToken));
}
