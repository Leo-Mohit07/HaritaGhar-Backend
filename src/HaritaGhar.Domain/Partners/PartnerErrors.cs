using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Partners;

public static class PartnerErrors
{
    public static readonly Error NotFound = Error.NotFound("Partner.NotFound", "Partner profile not found.");

    public static readonly Error AlreadyExists = Error.Conflict("Partner.AlreadyExists", "A partner profile already exists for this account.");

    public static readonly Error Suspended = Error.Forbidden("Partner.Suspended", "This partner account is suspended.");

    public static readonly Error NoCapabilities = Error.Validation("Partner.NoCapabilities", "Choose at least one thing you offer.");

    public static readonly Error DocumentNotFound = Error.NotFound("Partner.DocumentNotFound", "Document not found.");

    public static readonly Error UnsupportedFile =
        Error.Validation("Partner.UnsupportedFile", "Send a JPEG or PNG photo, or a PDF, of at most 5 MB.");

    public static readonly Error CityMismatch =
        Error.Validation("Partner.CityMismatch", "Your location on the map is too far from the city you chose.");

    public static readonly Error DocumentAlreadyReviewed = Error.Conflict("Partner.DocumentAlreadyReviewed", "This document has already been reviewed.");

    public static readonly Error KycIncomplete =
        Error.Conflict("Partner.KycIncomplete", "All required KYC documents must be approved before the partner can be activated.");

    public static readonly Error InvalidWorkingHours =
        Error.Validation("Partner.InvalidWorkingHours", "Each block of working hours must end after it starts.");

    public static readonly Error OverlappingWorkingHours =
        Error.Validation("Partner.OverlappingWorkingHours", "Working hours on the same day must not overlap.");

    public static readonly Error TooManyWorkingHours =
        Error.Validation("Partner.TooManyWorkingHours", $"At most {Partner.MaxWorkingHourBlocks} blocks of working hours are allowed.");

    public static readonly Error NotActiveForWork =
        Error.Conflict("Partner.NotActiveForWork", "Only verified, active partners can start accepting work.");

    public static readonly Error NotPlantSeller =
        Error.Forbidden("Partner.NotPlantSeller", "Add plant selling to your profile before listing plants.");

    public static readonly Error NotVerified =
        Error.Conflict("Partner.NotVerified", "Your account must be verified before you can publish plants.");

    public static readonly Error DeliveryAreaMissing =
        Error.Conflict("Partner.DeliveryAreaMissing", "Set your city, base location and service radius before publishing plants.");

    public static readonly Error NotSuspended = Error.Conflict("Partner.NotSuspended", "Partner is not suspended.");
}
