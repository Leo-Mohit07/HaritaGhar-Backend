using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Persistence.Outbox;

internal enum OutboxBatchOutcome
{
    // Nothing more is due right now.
    Drained,

    // The batch was full, so there is probably more waiting.
    MorePending,

    BrokerUnavailable
}

// Publishes one batch of pending events. Delivery is at least once: if we crash after the broker accepted
// a message but before the commit, it goes out again. The broker message id is the event id, so consumers
// can recognise and ignore the repeat.
internal sealed class OutboxProcessor(
    ApplicationDbContext dbContext,
    IBus bus,
    TimeProvider timeProvider,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessor> logger)
{
    private readonly OutboxOptions _options = options.Value;

    public Task<OutboxBatchOutcome> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        // The retrying Npgsql strategy refuses transactions it did not start, so the whole batch runs inside it.
        var strategy = dbContext.Database.CreateExecutionStrategy();

        return strategy.ExecuteAsync(ProcessInTransactionAsync, cancellationToken);
    }

    private async Task<OutboxBatchOutcome> ProcessInTransactionAsync(CancellationToken cancellationToken)
    {
        // A retried attempt must not see rows tracked by the one that failed.
        dbContext.ChangeTracker.Clear();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var messages = await ClaimDueMessagesAsync(cancellationToken);
        var brokerUnavailable = false;

        foreach (var message in messages)
        {
            // On shutdown we stop here but still commit below, so what was already sent is not sent again.
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (!await TryPublishAsync(message, cancellationToken))
            {
                brokerUnavailable = true;
                break;
            }
        }

        // Deliberately not cancellable: the broker already has these messages, so losing the commit would
        // guarantee duplicates.
        await dbContext.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);

        if (brokerUnavailable)
        {
            return OutboxBatchOutcome.BrokerUnavailable;
        }

        return messages.Count == _options.BatchSize ? OutboxBatchOutcome.MorePending : OutboxBatchOutcome.Drained;
    }

    // SKIP LOCKED lets several API instances share the work: each one takes rows nobody else is holding,
    // and a crashed instance releases its rows as soon as its connection drops.
    private Task<List<OutboxMessage>> ClaimDueMessagesAsync(CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        return dbContext.OutboxMessages
            .FromSql($"""
                SELECT * FROM outbox_messages
                WHERE processed_on_utc IS NULL
                  AND (next_attempt_on_utc IS NULL OR next_attempt_on_utc <= {nowUtc})
                ORDER BY occurred_on_utc
                LIMIT {_options.BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);
    }

    // Returns false only when the broker itself is the problem and trying the next message is pointless.
    private async Task<bool> TryPublishAsync(OutboxMessage message, CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.PublishTimeoutSeconds));

        try
        {
            var domainEvent = OutboxEventSerializer.ToDomainEvent(message);

            // Completes once RabbitMQ has confirmed the message, not merely when it left our socket.
            await bus.Publish(domainEvent, domainEvent.GetType(), context => context.MessageId = message.Id, timeout.Token);

            message.MarkProcessed(timeProvider.GetUtcNow().UtcDateTime);
            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return true;
        }
        catch (Exception exception) when (IsBrokerProblem(exception))
        {
            // An outage says nothing about this message, so its retry count stays as it is. Otherwise a
            // long outage would leave healthy messages waiting out a delay after the broker is back.
            logger.LogWarning(exception, "RabbitMQ is unavailable, events stay in the outbox until it is back");
            return false;
        }
        catch (Exception exception)
        {
            // We never give up on a message: an event unknown to this instance may simply come from a newer
            // version during a rolling deployment. The delay keeps it from holding up the ones behind it.
            var attempt = message.RetryCount + 1;
            var delay = RetryDelay.ForAttempt(attempt, TimeSpan.FromSeconds(_options.MaxRetryDelaySeconds));
            message.MarkFailed(exception.Message, timeProvider.GetUtcNow().UtcDateTime + delay);

            logger.LogError(exception, "Publishing outbox message {OutboxMessageId} of type {EventType} failed on attempt {Attempt}",
                message.Id, message.Type, attempt);
            return true;
        }
    }

    // Kept narrow on purpose. Mistaking an outage for a bad message costs that message a short delay, but
    // mistaking a bad message for an outage would put it back at the head of the queue and block everything.
    // MassTransit's own health status is no help here: a bus without consumers stays healthy during an outage.
    private static bool IsBrokerProblem(Exception exception) => exception is OperationCanceledException or ConnectionException;
}
