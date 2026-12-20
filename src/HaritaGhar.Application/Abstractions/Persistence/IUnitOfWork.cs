namespace HaritaGhar.Application.Abstractions.Persistence;

// Handlers depend on this rather than on the DbContext so the Application layer stays free of
// EF Core. A single SaveChangesAsync call commits the aggregate changes and their outbox messages
// atomically, which is what gives us at-least-once delivery for integration events.
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
