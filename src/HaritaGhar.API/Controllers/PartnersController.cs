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

    // The extra room is for the form around the file; the handler checks the exact size of the file itself.
    [HttpPost("documents")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PartnerDocument.MaxFileBytes + 64 * 1024)]
    [ProducesResponseType<PartnerDocumentResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitDocument([FromForm] string? documentType, IFormFile? file, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream();
        if (file is not null)
        {
            await file.CopyToAsync(content, cancellationToken);
        }

        return Created(await Sender.Send(new SubmitPartnerDocumentCommand(ParseEnum<DocumentType>(documentType), content.ToArray()), cancellationToken),
            "/api/v1/partners/me");
    }

    [HttpPut("availability")]
    [ProducesResponseType<PartnerProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetAvailability(SetPartnerAvailabilityRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(
            new SetPartnerAvailabilityCommand(request.AcceptingWork, [.. (request.WorkingHours ?? []).Select(ToWorkingHours)]),
            cancellationToken));

    // Bad input is mapped to values the validator rejects (an undefined day, or an end before the start)
    // instead of throwing, so the partner app gets the usual 400 with field errors.
    private static WorkingHoursInput ToWorkingHours(WorkingHoursRequest block)
    {
        var day = Enum.TryParse<DayOfWeek>(block.Day, ignoreCase: true, out var parsedDay) && Enum.IsDefined(parsedDay) ? parsedDay : (DayOfWeek)(-1);
        var start = TimeOnly.TryParseExact(block.Start, "HH:mm", out var parsedStart) ? parsedStart : TimeOnly.MaxValue;
        var end = TimeOnly.TryParseExact(block.End, "HH:mm", out var parsedEnd) ? parsedEnd : TimeOnly.MinValue;
        return new WorkingHoursInput(day, start, end);
    }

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

// Separate from the rest because the caller may not have the Partner role yet: creating this profile is how an
// account starts selling. The new role is in the access token after the next refresh.
[Route("api/v1/partners/me")]
[Tags("Partners")]
[Authorize(Policy = AuthorizationPolicies.CustomerOrPartner)]
public sealed class PartnerRegistrationController(ISender sender) : ApiControllerBase(sender)
{
    [HttpPost]
    [ProducesResponseType<PartnerProfileResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterPartnerRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new RegisterPartnerCommand(request.FullName, PartnersController.ToCapabilities(request.Capabilities)), cancellationToken), "/api/v1/partners/me");
}
