using HaritaGhar.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Persistence.Outbox;

// Polls instead of publishing straight after a save because the poll is what makes delivery certain: it
// also picks up events saved by a process that died before it could publish anything.
internal sealed class OutboxPublisherService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<OutboxOptions> outboxOptions,
    IOptions<RabbitMqOptions> rabbitMqOptions,
    ILogger<OutboxPublisherService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!rabbitMqOptions.Value.IsConfigured)
        {
            logger.LogWarning("RabbitMq:Host is not configured, so domain events are stored in the outbox but not published");
            return;
        }

        var pollInterval = TimeSpan.FromSeconds(outboxOptions.Value.PollIntervalSeconds);
        var maxRetryDelay = TimeSpan.FromSeconds(outboxOptions.Value.MaxRetryDelaySeconds);
        var consecutiveFailures = 0;

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var outcome = await ProcessBatchAsync(stoppingToken);
                consecutiveFailures = outcome is null or OutboxBatchOutcome.BrokerUnavailable ? consecutiveFailures + 1 : 0;

                if (outcome is OutboxBatchOutcome.MorePending)
                {
                    continue;
                }

                var delay = consecutiveFailures > 0 ? RetryDelay.ForAttempt(consecutiveFailures, maxRetryDelay) : pollInterval;
                await Task.Delay(delay, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    // Null means the batch itself failed, typically because the database is unreachable. An exception that
    // escaped would stop the whole API, and this loop has to outlive any outage.
    private async Task<OutboxBatchOutcome?> ProcessBatchAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(stoppingToken);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Processing the outbox failed, trying again shortly");
            return null;
        }
    }
}
