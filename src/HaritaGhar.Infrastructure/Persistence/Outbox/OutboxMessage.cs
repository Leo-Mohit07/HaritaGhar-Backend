namespace HaritaGhar.Infrastructure.Persistence.Outbox;

// A domain event captured in the same transaction as the business change that produced it.
// A background publisher (to be added alongside MassTransit) reads unprocessed rows, publishes them,
// and stamps ProcessedOnUtc. Because the row is only written if the business change commits, we never
// send a notification for a booking that was rolled back, and never lose one for a booking that saved.
public sealed class OutboxMessage
{
    public Guid Id { get; init; }

    // Assembly-qualified CLR type name, so the publisher can deserialize back to the exact event type.
    public required string Type { get; init; }

    // Event payload as JSON, stored in a jsonb column so it can also be inspected with SQL when debugging.
    public required string Content { get; init; }

    public DateTime OccurredOnUtc { get; init; }

    public DateTime? ProcessedOnUtc { get; set; }

    public int RetryCount { get; set; }

    public string? Error { get; set; }
}
