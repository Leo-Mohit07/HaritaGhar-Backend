using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Infrastructure.Persistence;
using HaritaGhar.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace HaritaGhar.Infrastructure.Tests;

public class OutboxDeliveryTests(OutboxFixture fixture) : IClassFixture<OutboxFixture>
{
    private static int _phoneSuffix;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_saved_event_reaches_a_subscriber_and_is_marked_processed()
    {
        SkipWithoutDocker();
        using var host = fixture.CreateHost();
        await host.StartAsync(Cancellation);

        var customer = (await SaveCustomersAsync(host, 1)).Single();

        await EventuallyAsync(() => Task.FromResult(DeliveriesOf(customer.Id).Count == 1));
        var delivery = DeliveriesOf(customer.Id).Single();
        delivery.Event.UserId.ShouldBe(customer.UserId);
        delivery.MessageId.ShouldBe(delivery.Event.EventId);

        await EventuallyAsync(async () => (await FindMessageAsync(host, delivery.Event.EventId)).ProcessedOnUtc is not null);
        await host.StopAsync(Cancellation);
    }

    [Fact]
    public async Task Events_saved_during_a_broker_outage_are_delivered_once_it_is_back()
    {
        SkipWithoutDocker();
        using var host = fixture.CreateHost();
        await host.StartAsync(Cancellation);
        List<Customer> customers;

        await fixture.StopBrokerAsync();
        try
        {
            customers = await SaveCustomersAsync(host, 3);

            // Long enough for several publish attempts to time out.
            await Task.Delay(TimeSpan.FromSeconds(10), Cancellation);

            var pending = await PendingMessagesAsync(host, customers);
            pending.Count.ShouldBe(3);
            pending.ShouldAllBe(message => message.RetryCount == 0);

            // Unhealthy would take the API out of rotation although it can still serve requests.
            var health = await host.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync(Cancellation);
            health.Status.ShouldNotBe(HealthStatus.Unhealthy);
        }
        finally
        {
            await fixture.StartBrokerAsync();
        }

        await EventuallyAsync(async () => (await PendingMessagesAsync(host, customers)).Count == 0);
        await EventuallyAsync(() => Task.FromResult(customers.All(customer => DeliveriesOf(customer.Id).Count > 0)));
        await host.StopAsync(Cancellation);
    }

    [Fact]
    public async Task A_message_that_cannot_be_read_is_kept_for_retry_without_blocking_the_others()
    {
        SkipWithoutDocker();
        using var host = fixture.CreateHost();
        var unreadable = new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = "HaritaGhar.Domain.Future.UnknownDomainEvent, HaritaGhar.Domain",
            Content = "{}",
            // Oldest in the table, so it is always at the head of the queue.
            OccurredOnUtc = DateTime.UtcNow.AddDays(-1)
        };
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            dbContext.OutboxMessages.Add(unreadable);
            await dbContext.SaveChangesAsync(Cancellation);
        }

        await host.StartAsync(Cancellation);
        var customer = (await SaveCustomersAsync(host, 1)).Single();

        await EventuallyAsync(() => Task.FromResult(DeliveriesOf(customer.Id).Count == 1));
        await EventuallyAsync(async () => (await FindMessageAsync(host, unreadable.Id)).RetryCount >= 2);
        var stored = await FindMessageAsync(host, unreadable.Id);
        stored.ProcessedOnUtc.ShouldBeNull();
        stored.NextAttemptOnUtc.ShouldNotBeNull();
        stored.Error.ShouldNotBeNull().ShouldContain("UnknownDomainEvent");
        await host.StopAsync(Cancellation);
    }

    [Fact]
    public async Task Two_instances_share_the_work_without_sending_anything_twice()
    {
        SkipWithoutDocker();
        using var first = fixture.CreateHost();
        using var second = fixture.CreateHost();
        var customers = await SaveCustomersAsync(first, 200);

        await Task.WhenAll(first.StartAsync(Cancellation), second.StartAsync(Cancellation));

        await EventuallyAsync(async () => (await PendingMessagesAsync(first, customers)).Count == 0);
        await EventuallyAsync(() => Task.FromResult(customers.All(customer => DeliveriesOf(customer.Id).Count > 0)));
        customers.ShouldAllBe(customer => DeliveriesOf(customer.Id).Count == 1);
        await Task.WhenAll(first.StopAsync(Cancellation), second.StopAsync(Cancellation));
    }

    private void SkipWithoutDocker() => Assert.SkipWhen(fixture.SkipReason is not null, fixture.SkipReason ?? string.Empty);

    private List<ReceivedEvent> DeliveriesOf(Guid customerId) =>
        [.. fixture.Received.Where(received => received.Event.CustomerId == customerId)];

    private static async Task<List<Customer>> SaveCustomersAsync(IHost host, int count)
    {
        List<Customer> customers = [.. Enumerable.Range(0, count).Select(_ => Customer.Create(
            Guid.CreateVersion7(),
            PhoneNumber.Create($"98{Interlocked.Increment(ref _phoneSuffix):D8}").Value,
            "Asha Patil",
            DateTime.UtcNow))];

        await using var scope = host.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.AddRange(customers);
        await dbContext.SaveChangesAsync(Cancellation);
        return customers;
    }

    private static async Task<List<OutboxMessage>> PendingMessagesAsync(IHost host, List<Customer> customers)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var pending = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutboxMessages
            .AsNoTracking()
            .Where(message => message.ProcessedOnUtc == null)
            .ToListAsync(Cancellation);

        return [.. pending.Where(message => customers.Any(customer => message.Content.Contains(customer.Id.ToString())))];
    }

    private static async Task<OutboxMessage> FindMessageAsync(IHost host, Guid id)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutboxMessages
            .AsNoTracking()
            .SingleAsync(message => message.Id == id, Cancellation);
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(45);
        while (!await condition())
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline, "The expected state was not reached in time.");
            await Task.Delay(200, Cancellation);
        }
    }
}
