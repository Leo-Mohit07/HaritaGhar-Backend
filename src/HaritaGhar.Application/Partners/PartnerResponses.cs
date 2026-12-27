using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Partners;

public sealed record PartnerDocumentResponse(
    Guid Id,
    string DocumentType,
    string ContentType,
    int SizeBytes,
    string Status,
    string? RejectionReason,
    DateTime SubmittedAtUtc,
    DateTime? ReviewedAtUtc)
{
    public static PartnerDocumentResponse From(PartnerDocument document) => new(
        document.Id,
        document.DocumentType.ToString(),
        document.ContentType,
        document.SizeBytes,
        document.Status.ToString(),
        document.RejectionReason,
        document.SubmittedAtUtc,
        document.ReviewedAtUtc);
}

public sealed record WorkingHoursResponse(string Day, string Start, string End);

public sealed record PartnerProfileResponse(
    Guid Id,
    Guid UserId,
    string FullName,
    string PhoneNumber,
    string? BusinessName,
    string? Description,
    string? Email,
    string? ProfilePhotoUrl,
    IReadOnlyList<string> Capabilities,
    decimal? BaseLatitude,
    decimal? BaseLongitude,
    decimal? ServiceRadiusKm,
    Guid? CityId,
    string Status,
    string? ReviewReason,
    bool IsAcceptingWork,
    IReadOnlyList<WorkingHoursResponse> WorkingHours,
    bool IsKycComplete,
    IReadOnlyList<string> MissingDocuments,
    IReadOnlyList<PartnerDocumentResponse> Documents,
    DateTime CreatedAtUtc)
{
    public static PartnerProfileResponse From(Partner partner, KycPolicy policy) => new(
        partner.Id,
        partner.UserId,
        partner.FullName,
        partner.PhoneNumber.Value,
        partner.BusinessName,
        partner.Description,
        partner.Email?.Value,
        partner.ProfilePhotoUrl,
        [.. Enum.GetValues<PartnerCapabilities>()
            .Where(flag => flag != PartnerCapabilities.None && partner.Capabilities.HasFlag(flag))
            .Select(flag => flag.ToString())],
        partner.BaseLocation?.Latitude,
        partner.BaseLocation?.Longitude,
        partner.ServiceRadiusKm,
        partner.CityId,
        partner.Status.ToString(),
        partner.ReviewReason,
        partner.IsAcceptingWork,
        [.. partner.WorkingHours.Select(block => new WorkingHoursResponse(block.Day.ToString(), block.Start.ToString("HH:mm"), block.End.ToString("HH:mm")))],
        partner.IsKycComplete(policy),
        // Lets the app show a checklist of what is still needed instead of making the partner guess.
        [.. policy.RequiredFor(partner.Capabilities)
            .Where(type => !partner.Documents.Any(d => d.DocumentType == type && d.Status != DocumentStatus.Rejected))
            .Select(type => type.ToString())],
        [.. partner.Documents.OrderByDescending(d => d.SubmittedAtUtc).Select(PartnerDocumentResponse.From)],
        partner.CreatedAtUtc);
}

public sealed record PartnerSummaryResponse(Guid Id, string FullName, string? BusinessName, string PhoneNumber, string Status, string? ReviewReason, bool IsKycComplete, DateTime CreatedAtUtc);
