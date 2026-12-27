namespace HaritaGhar.Contracts.Partners;

// Capabilities are a list of names such as ["PlantSeller", "Gardener"] rather than a bit mask, so
// the mobile app never has to know the numeric flag values.
public sealed record RegisterPartnerRequest(string FullName, IReadOnlyList<string> Capabilities);

public sealed record UpdatePartnerProfileRequest(
    string FullName,
    string? BusinessName,
    string? Description,
    string? Email,
    string? ProfilePhotoUrl,
    IReadOnlyList<string> Capabilities,
    decimal? BaseLatitude,
    decimal? BaseLongitude,
    decimal? ServiceRadiusKm,
    Guid? CityId);

public sealed record SubmitPartnerDocumentRequest(string DocumentType, string FileUrl);

public sealed record ReviewPartnerDocumentRequest(bool Approve, string? RejectionReason);

public sealed record SuspendPartnerRequest(string Reason);

// Day is an English day name ("Monday"); Start and End are 24 hour "HH:mm" in India time.
public sealed record WorkingHoursRequest(string Day, string Start, string End);

public sealed record SetPartnerAvailabilityRequest(bool AcceptingWork, IReadOnlyList<WorkingHoursRequest>? WorkingHours);

public sealed record SetKycRequirementsRequest(IReadOnlyList<string>? Documents);
