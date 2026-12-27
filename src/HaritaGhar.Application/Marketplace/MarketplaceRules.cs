namespace HaritaGhar.Application.Marketplace;

internal static class MarketplaceRules
{
    public const int MaxPageSize = 100;

    // Keeps (page - 1) * pageSize well inside an int and stops crawlers from asking for absurd offsets.
    public const int MaxPage = 10_000;
}
