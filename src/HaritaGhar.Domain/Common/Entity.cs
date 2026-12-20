namespace HaritaGhar.Domain.Common;

// Base for every persisted entity. We use sequential (v7) GUIDs so keys can be generated in the
// domain without a database round trip while still keeping PostgreSQL index inserts mostly ordered.
public abstract class Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected Entity(Guid id) => Id = id;

    // Required by EF Core when materialising entities from the database.
    protected Entity()
    {
    }

    public Guid Id { get; protected init; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    // Entities raise events as part of their own behaviour; the persistence layer collects them on
    // SaveChanges and writes them to the outbox, so handlers never need to remember to publish.
    protected void RaiseDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
