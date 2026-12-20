using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Partners;
using HaritaGhar.Contracts.Partners;
using HaritaGhar.Domain.Partners;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/partners/me")]
[Authorize(Policy = AuthorizationPolicies.Partner)]
public sealed class PartnersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpPost]
    [ProducesResponseType<PartnerProfileResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterPartnerRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new RegisterPartnerCommand(request.FullName, ToCapabilities(request.Capabilities)), cancellationToken), "/api/v1/partners/me");

    [HttpGet]
    [ProducesResponseType<PartnerProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetMyPartnerProfileQuery(), cancellationToken));

    [HttpPut]
    [ProducesResponseType<PartnerProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(UpdatePartnerProfileRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(
            new UpdatePartnerProfileCommand(
                request.FullName,
                request.BusinessName,
                request.Description,
                request.Email,
                request.ProfilePhotoUrl,
                ToCapabilities(request.Capabilities),
                request.BaseLatitude,
                request.BaseLongitude,
                request.ServiceRadiusKm,
                request.CityId),
            cancellationToken));

    [HttpPost("documents")]
    [ProducesResponseType<PartnerDocumentResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitDocument(SubmitPartnerDocumentRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new SubmitPartnerDocumentCommand(ParseEnum<DocumentType>(request.DocumentType), request.FileUrl), cancellationToken),
            "/api/v1/partners/me");

    // Any unknown name collapses the whole value to None, which validation rejects, rather than
    // silently dropping the bad entry and saving a partner with fewer capabilities than they chose.
    internal static PartnerCapabilities ToCapabilities(IReadOnlyList<string>? names)
    {
        if (names is null || names.Count == 0)
        {
            return PartnerCapabilities.None;
        }

        var result = PartnerCapabilities.None;
        foreach (var name in names)
        {
            var flag = ParseEnum<PartnerCapabilities>(name);
            if (flag == PartnerCapabilities.None)
            {
                return PartnerCapabilities.None;
            }

            result |= flag;
        }

        return result;
    }
}
