namespace HaritaGhar.Domain.Common;

// Convenience base so concrete events only declare their payload; identity and timestamp are
// stamped at creation time rather than at save time to preserve the real ordering of events.
public abstract record DomainEvent : IDomainEvent
{
    public Guid EventId { get; init; } = Guid.CreateVersion7();

    public DateTime OccurredOnUtc { get; init; } = DateTime.UtcNow;
}
