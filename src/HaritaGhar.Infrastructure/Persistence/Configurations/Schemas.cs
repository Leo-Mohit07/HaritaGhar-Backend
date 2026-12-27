namespace HaritaGhar.Infrastructure.Persistence.Configurations;

// One PostgreSQL schema per module, as agreed for the modular monolith. It keeps table ownership
// obvious and means a module can later move to its own database by moving one schema.
internal static class Schemas
{
    public const string Identity = "identity";
    public const string Customers = "customers";
    public const string Partners = "partners";
    public const string Locations = "locations";
    public const string Taxes = "taxes";
    public const string Marketplace = "marketplace";
    public const string Payments = "payments";
    public const string MasterData = "masterdata";
    public const string Commissions = "commissions";
    public const string Audit = "audit";
}
