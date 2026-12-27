using HaritaGhar.Application.Marketplace;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HaritaGhar.Infrastructure.BackgroundJobs;

// Puts plants from abandoned checkouts back on sale. It is safe to run in every API instance: if two of
// them pick the same order, the row version check lets one succeed and the other just logs and moves on.
internal sealed class UnpaidOrderExpiryJob(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<UnpaidOrderExpiryJob> logger)
    : BackgroundService
{
    private const int BatchSize = 200;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ExpireOverdueOrdersAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // An exception escaping here would stop the whole API, and a database hiccup is not worth that.
                logger.LogError(exception, "Looking for unpaid orders failed; trying again in a minute");
            }
        }
    }

    private async Task ExpireOverdueOrdersAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> overdue;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            overdue = await scope.ServiceProvider.GetRequiredService<IOrderQueries>()
                .ListPaymentOverdueAsync(timeProvider.GetUtcNow().UtcDateTime, BatchSize, cancellationToken);
        }

        foreach (var orderId in overdue)
        {
            try
            {
                // A fresh scope per order, so one that fails to save cannot leave its changes behind in the
                // DbContext and break the orders after it.
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ExpireOrderCommand(orderId), cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Order {OrderId} could not be expired; trying again in a minute", orderId);
            }
        }
    }
}
