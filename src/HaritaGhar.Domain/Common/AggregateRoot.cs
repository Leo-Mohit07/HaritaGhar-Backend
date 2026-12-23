namespace HaritaGhar.Domain.Common;

// Marks the single entry point of an aggregate. Repositories only accept and return aggregate
// roots, which makes it impossible to build a repository for a child entity by accident and keeps
// every invariant enforced through the root's own methods.
public abstract class AggregateRoot : Entity
{
    protected AggregateRoot(Guid id)
        : base(id)
    {
    }

    // Required by EF Core when materialising aggregates from the database.
    protected AggregateRoot()
    {
    }
}
