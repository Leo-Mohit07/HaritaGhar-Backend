using System.Collections.Concurrent;
using System.Net;
using DotNet.Testcontainers.Builders;
using HaritaGhar.Application.Abstractions.Notifications;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace HaritaGhar.API.Tests;

// The real API on a real, fully migrated PostgreSQL. Who may do what is decided by routing, attributes,
// handlers and the database together, so testing any one of them alone would prove little.
public sealed class ApiFixture : IAsyncLifetime
{
    public const string OwnerEmail = "owner@example.com";
    public const string OwnerPassword = "a long owner password";
    public const string AdminSite = "https://admin.example.com";
    public const string TrustedProxy = "10.1.2.3";

    private PostgreSqlContainer? _postgres;
    private WebApplicationFactory<Program>? _factory;
    private int _nextAddress;

    public string? SkipReason { get; private set; }

    public ApiSession Owner { get; private set; } = null!;

    public MfaSetup OwnerMfa { get; private set; } = null!;

    public CapturingOtpSender Otp { get; } = new();

    public async ValueTask InitializeAsync()
    {
        try
        {
            _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        }
        catch (DockerUnavailableException)
        {
            SkipReason = "Docker is not running, so PostgreSQL cannot be started.";
            return;
        }

        await _postgres.StartAsync();
        _factory = CreateFactory(requestsPerMinute: 100_000);

        // The very first sign-in of a new installation.
        Owner = NewSession();
        OwnerMfa = await Owner.SetUpMfaAsync(OwnerEmail, OwnerPassword);
        await Owner.SignInStaffAsync(OwnerEmail, OwnerPassword, Totp.Now(OwnerMfa.Secret));
    }

    public WebApplicationFactory<Program> CreateFactory(int requestsPerMinute) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres!.GetConnectionString());
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "true");
        builder.UseSetting("JwtSettings:Secret", new string('j', 48));
        builder.UseSetting("Otp:Pepper", new string('p', 48));
        builder.UseSetting("Encryption:Key", new string('e', 48));
        builder.UseSetting("InitialAdmin:Email", OwnerEmail);
        builder.UseSetting("InitialAdmin:Password", OwnerPassword);
        builder.UseSetting("Network:AllowedOrigins:0", AdminSite);
        builder.UseSetting("Network:TrustedProxies:0", TrustedProxy);
        builder.UseSetting("Network:RequestsPerMinutePerAddress", requestsPerMinute.ToString());
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IOtpSender>(Otp);
            services.AddSingleton<IStartupFilter, ClientAddressFilter>();
        });
    });

    // Every session gets an address of its own, so the sign-in limit of one test does not reach another.
    public ApiSession NewSession()
    {
        var number = Interlocked.Increment(ref _nextAddress);
        return new ApiSession(CreateClient(_factory!, $"192.0.{number / 250}.{number % 250 + 1}"), this);
    }

    public static HttpClient CreateClient(WebApplicationFactory<Program> factory, string address)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add(ClientAddressFilter.HeaderName, address);
        return client;
    }

    public async Task<object?> SqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_postgres!.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
    }
}

// The test server has no network connection, so the address a request comes from is set here, before any
// of the API's own middleware runs.
internal sealed class ClientAddressFilter : IStartupFilter
{
    public const string HeaderName = "Test-Client-Address";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, continueAsync) =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[HeaderName].ToString());
            return continueAsync(context);
        });
        next(app);
    };
}

public sealed class CapturingOtpSender : IOtpSender
{
    public ConcurrentDictionary<string, string> Codes { get; } = [];

    public Task<Result<OtpChannel>> SendAsync(PhoneNumber phoneNumber, string code, OtpChannel channel, CancellationToken cancellationToken = default)
    {
        Codes[phoneNumber.Value] = code;
        return Task.FromResult<Result<OtpChannel>>(channel);
    }
}
