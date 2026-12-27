namespace HaritaGhar.Application.Abstractions.Caching;

// Cache entries are grouped by tag so a write can drop every related entry at once (for example all
// city lists when any city changes) without the handler having to know each individual key.
public static class CacheTags
{
    public const string Locations = "locations";
    public const string MasterData = "master-data";
    public const string StaffAccess = "staff-access";
    public const string TaxRules = "tax-rules";
}
