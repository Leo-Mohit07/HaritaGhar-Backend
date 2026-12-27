using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Partners;
using HaritaGhar.Contracts.Partners;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Partners;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/kyc-requirements")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.KycManage)]
public sealed class AdminKycRequirementsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<KycRequirementResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListKycRequirementsQuery(), cancellationToken));

    [HttpPut("{partnerType}")]
    public async Task<IActionResult> Set(string partnerType, SetKycRequirementsRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(
            new SetKycRequirementsCommand(
                ParseEnum<PartnerCapabilities>(partnerType), [.. (request.Documents ?? []).Select(ParseEnum<DocumentType>)]),
            cancellationToken));
}
