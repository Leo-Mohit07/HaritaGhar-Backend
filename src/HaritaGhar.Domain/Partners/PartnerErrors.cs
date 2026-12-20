using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Partners;

public static class PartnerErrors
{
    public static readonly Error NotFound = Error.NotFound("Partner.NotFound", "Partner profile not found.");

    public static readonly Error AlreadyExists = Error.Conflict("Partner.AlreadyExists", "A partner profile already exists for this account.");

    public static readonly Error Suspended = Error.Forbidden("Partner.Suspended", "This partner account is suspended.");

    public static readonly Error NoCapabilities = Error.Validation("Partner.NoCapabilities", "Choose at least one thing you offer.");

    public static readonly Error DocumentNotFound = Error.NotFound("Partner.DocumentNotFound", "Document not found.");

    public static readonly Error DocumentAlreadyReviewed = Error.Conflict("Partner.DocumentAlreadyReviewed", "This document has already been reviewed.");

    public static readonly Error KycIncomplete =
        Error.Conflict("Partner.KycIncomplete", "All required KYC documents must be approved before the partner can be activated.");

    public static readonly Error NotSuspended = Error.Conflict("Partner.NotSuspended", "Partner is not suspended.");
}
