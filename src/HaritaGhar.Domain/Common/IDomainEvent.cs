namespace HaritaGhar.Domain.Common;

// Marker for anything that happened inside an aggregate that the rest of the system may care about.
// These are captured into the outbox in the same transaction as the state change, so a booking or
// order can never be saved without its follow-up notifications eventually going out.
public interface IDomainEvent
{
    Guid EventId { get; }

    DateTime OccurredOnUtc { get; }
}
