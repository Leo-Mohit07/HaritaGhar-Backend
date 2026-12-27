using HaritaGhar.Application.Marketplace;
using HaritaGhar.Application.Payments;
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
    private const int MaxFailuresInARow = 3;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    // How long an order keeps its stock while the payment provider cannot tell us whether it was paid.
    private static readonly TimeSpan UnknownPaymentGrace = TimeSpan.FromHours(2);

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
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        IReadOnlyList<Guid> overdue;
        HashSet<Guid> pastGrace;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var orderQueries = scope.ServiceProvider.GetRequiredService<IOrderQueries>();
            overdue = await orderQueries.ListPaymentOverdueAsync(nowUtc, BatchSize, cancellationToken);
            pastGrace = [.. await orderQueries.ListPaymentOverdueAsync(nowUtc - UnknownPaymentGrace, BatchSize, cancellationToken)];
        }

        var failuresInARow = 0;

        foreach (var orderId in overdue)
        {
            try
            {
                // A fresh scope per order, so one that fails to save cannot leave its changes behind in the
                // DbContext and break the orders after it.
                await using var scope = scopeFactory.CreateAsyncScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();

                // Ask before giving the plants away. Without this, half an hour of downtime on our side would
                // expire orders that were paid while their webhooks could not reach us.
                var isPaid = await sender.Send(new CheckOrderPaymentCommand(orderId), cancellationToken);
                if (isPaid.IsFailure && !pastGrace.Contains(orderId))
                {
                    if (++failuresInARow == MaxFailuresInARow)
                    {
                        logger.LogWarning("The payment provider is not answering; unpaid orders keep their stock for now");
                        return;
                    }

                    continue;
                }

                failuresInARow = 0;
                if (isPaid is { IsSuccess: true, Value: true })
                {
                    continue;
                }

                await sender.Send(new ExpireOrderCommand(orderId), cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Order {OrderId} could not be expired; trying again in a minute", orderId);
            }
        }
    }
}
