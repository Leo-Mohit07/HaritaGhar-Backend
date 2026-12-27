using HaritaGhar.Application.Payments;
using HaritaGhar.Domain.Common;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HaritaGhar.Infrastructure.BackgroundJobs;

// Finds payments whose webhook never arrived and sends refunds. It is safe to run in every API instance: row
// versions stop two of them from saving the same change, and the refund idempotency key stops a refund that
// two of them send at once from being paid twice.
internal sealed class PaymentFollowUpJob(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<PaymentFollowUpJob> logger)
    : BackgroundService
{
    private const int BatchSize = 100;
    private const int MaxFailuresInARow = 3;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunAsync("payment check", (queries, now) => queries.ListOrdersDueForCheckAsync(now, BatchSize, stoppingToken),
                async (sender, id) => await sender.Send(new CheckOrderPaymentCommand(id), stoppingToken), stoppingToken);
            await RunAsync("refund", (queries, now) => queries.ListRefundsDueAsync(now, BatchSize, stoppingToken),
                async (sender, id) => await sender.Send(new ProcessRefundCommand(id), stoppingToken), stoppingToken);
        }
    }

    private async Task RunAsync(
        string work,
        Func<IPaymentQueries, DateTime, Task<IReadOnlyList<Guid>>> listDue,
        Func<ISender, Guid, Task<Result>> process,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<Guid> due;
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                due = await listDue(scope.ServiceProvider.GetRequiredService<IPaymentQueries>(), timeProvider.GetUtcNow().UtcDateTime);
            }

            var failuresInARow = 0;
            foreach (var id in due)
            {
                failuresInARow = await TryProcessAsync(work, id, process, cancellationToken) ? 0 : failuresInARow + 1;
                if (failuresInARow == MaxFailuresInARow)
                {
                    // Razorpay is most likely down. Waiting for a timeout on every remaining item helps nobody.
                    return;
                }
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // An exception escaping here would stop the whole API.
            logger.LogError(exception, "Looking for due {Work} items failed; trying again in a minute", work);
        }
    }

    private async Task<bool> TryProcessAsync(string work, Guid id, Func<ISender, Guid, Task<Result>> process, CancellationToken cancellationToken)
    {
        try
        {
            // A fresh scope per item, so one that fails to save cannot leave its changes behind for the next.
            await using var scope = scopeFactory.CreateAsyncScope();
            return (await process(scope.ServiceProvider.GetRequiredService<ISender>(), id)).IsSuccess;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The {Work} for {Id} failed; trying again in a minute", work, id);
            return false;
        }
    }
}
