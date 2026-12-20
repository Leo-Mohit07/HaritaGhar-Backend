using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence;

// Single write-side context for the backend. It doubles as the unit of work so a handler's one call to
// SaveChangesAsync commits both the aggregate changes and the outbox rows in a single transaction.
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IUnitOfWork
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Entity mappings live next to each other under Persistence/Configurations instead of growing
        // this method; picking them up by assembly means new aggregates only need a configuration class.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Money and measurements default to an explicit precision instead of PostgreSQL's unbounded
        // numeric. Coordinates should still override this per property with HasPrecision(9, 6) or wider.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
    }
}
