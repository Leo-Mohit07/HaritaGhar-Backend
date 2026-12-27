namespace HaritaGhar.Infrastructure.Persistence.Outbox;

// A domain event captured in the same transaction as the business change that produced it.
// OutboxPublisherService reads unprocessed rows in the background, publishes them to RabbitMQ,
// and stamps ProcessedOnUtc. Because the row is only written if the business change commits, we never
// send a notification for a booking that was rolled back, and never lose one for a booking that saved.
public sealed class OutboxMessage
{
    public const int MaxErrorLength = 4000;

    public Guid Id { get; init; }

    // Assembly-qualified CLR type name, so the publisher can deserialize back to the exact event type.
    public required string Type { get; init; }

    // Event payload as JSON, stored in a jsonb column so it can also be inspected with SQL when debugging.
    public required string Content { get; init; }

    public DateTime OccurredOnUtc { get; init; }

    public DateTime? ProcessedOnUtc { get; private set; }

    public int RetryCount { get; private set; }

    // Set only after a failure, so one bad message waits its turn while newer ones keep flowing.
    public DateTime? NextAttemptOnUtc { get; private set; }

    public string? Error { get; private set; }

    public void MarkProcessed(DateTime nowUtc)
    {
        ProcessedOnUtc = nowUtc;
        NextAttemptOnUtc = null;
        Error = null;
    }

    public void MarkFailed(string error, DateTime nextAttemptOnUtc)
    {
        RetryCount++;
        NextAttemptOnUtc = nextAttemptOnUtc;
        // Trimmed to the column size, because failing to record a failure would block the whole batch.
        Error = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
    }
}
