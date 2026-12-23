using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Taxes;

public static class TaxErrors
{
    public static readonly Error NotFound = Error.NotFound("Tax.NotFound", "Tax rule not found.");

    public static readonly Error NameTaken = Error.Conflict("Tax.NameTaken", "A tax rule with this name already exists.");

    public static readonly Error InvalidRate = Error.Validation("Tax.InvalidRate", "GST rate must be between 0 and 28 percent.");

    public static readonly Error Inactive = Error.Conflict("Tax.Inactive", "This tax rule is not active.");
}
