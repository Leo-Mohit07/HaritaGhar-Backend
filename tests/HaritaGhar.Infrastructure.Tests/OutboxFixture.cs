using System.Collections.Concurrent;
using DotNet.Testcontainers.Builders;
using HaritaGhar.Application;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Infrastructure.Persistence;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace HaritaGhar.Infrastructure.Tests;

// Runs against real PostgreSQL and RabbitMQ containers because everything worth proving here (row locks,
// broker confirmations, reconnecting) is exactly what an in-memory substitute would fake.
public sealed class OutboxFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;
    private RabbitMqContainer? _rabbitMq;
    private IBusControl? _subscriber;

    public string? SkipReason { get; private set; }

    public ConcurrentQueue<ReceivedEvent> Received { get; } = [];

    public async ValueTask InitializeAsync()
    {
        try
        {
            _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
            _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();
        }
        catch (DockerUnavailableException)
        {
            // Lets people without Docker still run the rest of the suite.
            SkipReason = "Docker is not running, so PostgreSQL and RabbitMQ cannot be started.";
            return;
        }

        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

        using (var host = CreateHost())
        {
            await using var scope = host.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        }

        _subscriber = Bus.Factory.CreateUsingRabbitMq(rabbitMq =>
        {
            rabbitMq.Host(new Uri(_rabbitMq.GetConnectionString()));
            rabbitMq.ReceiveEndpoint("outbox-tests", endpoint => endpoint.Handler<CustomerProfileCreatedDomainEvent>(context =>
            {
                Received.Enqueue(new ReceivedEvent(context.MessageId, context.Message));
                return Task.CompletedTask;
            }));
        });
        await _subscriber.StartAsync();
    }

    // The same registrations the API uses, so the tests also cover the wiring.
    public IHost CreateHost()
    {
        var rabbitMq = new Uri(_rabbitMq!.GetConnectionString());
        var credentials = rabbitMq.UserInfo.Split(':');

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = _postgres!.GetConnectionString(),
            ["JwtSettings:Secret"] = new string('x', 48),
            ["JwtSettings:Issuer"] = "tests",
            ["JwtSettings:Audience"] = "tests",
            ["JwtSettings:AccessTokenMinutes"] = "15",
            ["Encryption:Key"] = new string('x', 48),
            ["Otp:Pepper"] = new string('x', 48),
            ["RabbitMq:Host"] = rabbitMq.Host,
            ["RabbitMq:Port"] = rabbitMq.Port.ToString(),
            ["RabbitMq:Username"] = credentials[0],
            ["RabbitMq:Password"] = credentials[1],
            ["Outbox:PollIntervalSeconds"] = "1",
            ["Outbox:BatchSize"] = "20",
            ["Outbox:PublishTimeoutSeconds"] = "2",
            ["Outbox:MaxRetryDelaySeconds"] = "2"
        });
        builder.Services.AddApplication();
        builder.Services.AddInfrastructure(builder.Configuration);

        return builder.Build();
    }

    // Stops the broker inside its container, which keeps the mapped port and so looks like a real outage.
    public Task StopBrokerAsync() => RunInBrokerAsync("rabbitmqctl", "stop_app");

    public Task StartBrokerAsync() => RunInBrokerAsync("rabbitmqctl", "start_app");

    private async Task RunInBrokerAsync(params string[] command)
    {
        var result = await _rabbitMq!.ExecAsync(command);
        result.ExitCode.ShouldBe(0, result.Stderr);
    }

    public async ValueTask DisposeAsync()
    {
        if (_subscriber is not null)
        {
            await _subscriber.StopAsync();
        }

        if (_rabbitMq is not null)
        {
            await _rabbitMq.DisposeAsync();
        }

        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
    }
}

public sealed record ReceivedEvent(Guid? MessageId, CustomerProfileCreatedDomainEvent Event);
