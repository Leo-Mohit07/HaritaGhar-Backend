using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Notifications;
using HaritaGhar.Application.Abstractions.Payments;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Abstractions.Security;
using HaritaGhar.Application.Abstractions.Storage;
using HaritaGhar.Application.Auditing;
using HaritaGhar.Application.Locations;
using HaritaGhar.Application.Marketplace;
using HaritaGhar.Application.Partners;
using HaritaGhar.Application.Payments;
using HaritaGhar.Application.Staff;
using HaritaGhar.Application.Users.Administration;
using HaritaGhar.Domain.Auditing;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Commissions;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Locations;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.MasterData;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Payments;
using HaritaGhar.Domain.Taxes;
using HaritaGhar.Domain.Users;
using HaritaGhar.Infrastructure.Authentication;
using HaritaGhar.Infrastructure.Messaging;
using HaritaGhar.Infrastructure.Notifications;
using HaritaGhar.Infrastructure.Payments;
using HaritaGhar.Infrastructure.Persistence;
using HaritaGhar.Infrastructure.Persistence.Interceptors;
using HaritaGhar.Infrastructure.Persistence.Outbox;
using HaritaGhar.Infrastructure.Persistence.Queries;
using HaritaGhar.Infrastructure.Persistence.Repositories;
using HaritaGhar.Infrastructure.Persistence.Seeding;
using HaritaGhar.Infrastructure.Security;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistence(configuration);
        services.AddPayments(configuration);
        services.AddAuthenticationServices(configuration);
        services.AddNotifications(configuration);
        services.AddCaching(configuration);
        services.AddMessaging(configuration);

        return services;
    }

    // Applies pending migrations (when enabled) and creates the first admin. Called once from Program
    // before the app starts listening, so the first request never races a half-migrated schema.
    public static async Task InitialiseDatabaseAsync(this IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var databaseOptions = scope.ServiceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;

        if (databaseOptions.ApplyMigrationsOnStartup)
        {
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DependencyInjection))
                .LogInformation("Applying pending database migrations");
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        // Roles and permissions first, so the very first admin can use the admin endpoints straight away.
        await scope.ServiceProvider.GetRequiredService<RbacSeeder>().SeedAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<InitialAdminSeeder>().SeedAsync(cancellationToken);
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatedOptions<DatabaseOptions, DatabaseOptionsValidator>(configuration.GetSection(DatabaseOptions.SectionName))
            .Configure(options =>
                options.ConnectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty);

        // The interceptor is stateless, so one instance can safely be shared by every DbContext.
        services.AddSingleton<ConvertDomainEventsToOutboxMessagesInterceptor>();

        services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
        {
            var databaseOptions = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;

            options
                .UseNpgsql(databaseOptions.ConnectionString, npgsql =>
                {
                    // Migrations live in Infrastructure next to the mappings, not in the API project.
                    npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                    npgsql.MigrationsHistoryTable("__ef_migrations_history");
                    npgsql.EnableRetryOnFailure(databaseOptions.MaxRetryCount);
                    npgsql.CommandTimeout(databaseOptions.CommandTimeoutSeconds);
                })
                // snake_case matches PostgreSQL conventions and spares us quoting identifiers in raw SQL.
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(serviceProvider.GetRequiredService<ConvertDomainEventsToOutboxMessagesInterceptor>())
                .EnableSensitiveDataLogging(databaseOptions.EnableSensitiveDataLogging);
        });

        services.AddScoped<IUnitOfWork>(serviceProvider => serviceProvider.GetRequiredService<ApplicationDbContext>());

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IOtpRequestRepository, OtpRequestRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IPartnerRepository, PartnerRepository>();
        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<ITaxRuleRepository, TaxRuleRepository>();
        services.AddScoped<IMasterItemRepository, MasterItemRepository>();
        services.AddScoped<IKycRequirementRepository, KycRequirementRepository>();
        services.AddScoped<ICommissionRateRepository, CommissionRateRepository>();
        services.AddScoped<IPartnerQueries, PartnerQueries>();
        services.AddScoped<IKycFileStore, KycFileStore>();
        services.AddScoped<IStaffQueries, StaffQueries>();
        services.AddScoped<IUserQueries, UserQueries>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IAuditQueries, AuditQueries>();
        services.AddScoped<ILocationQueries, LocationQueries>();
        services.AddScoped<IPlantListingRepository, PlantListingRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IPlantQueries, PlantQueries>();
        services.AddScoped<IOrderQueries, OrderQueries>();
        services.AddHostedService<BackgroundJobs.UnpaidOrderExpiryJob>();

        services.Configure<InitialAdminOptions>(configuration.GetSection(InitialAdminOptions.SectionName));
        services.AddScoped<InitialAdminSeeder>();
        services.AddScoped<RbacSeeder>();

        // Lets load balancers and the gateway take an instance out of rotation when it cannot reach the database.
        services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>("postgres", tags: ["ready"]);

        return services;
    }

    private static IServiceCollection AddAuthenticationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatedOptions<JwtOptions, JwtOptionsValidator>(configuration.GetSection(JwtOptions.SectionName));
        services.AddValidatedOptions<OtpOptions, OtpOptionsValidator>(configuration.GetSection(OtpOptions.SectionName));

        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<IOtpGenerator, OtpGenerator>();

        services.AddValidatedOptions<EncryptionOptions, EncryptionOptionsValidator>(configuration.GetSection(EncryptionOptions.SectionName));
        services.AddSingleton<IDataProtector, AesDataProtector>();
        services.AddSingleton<ITotpService, TotpService>();

        return services;
    }

    private static IServiceCollection AddNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<WhatsAppOptions>(configuration.GetSection(WhatsAppOptions.SectionName));

        // A user is staring at the OTP screen, so we give up quickly rather than hang the request.
        services.AddHttpClient<WhatsAppOtpSender>(client => client.Timeout = TimeSpan.FromSeconds(10));

        services.Configure<StartMessagingOptions>(configuration.GetSection(StartMessagingOptions.SectionName));
        services.AddHttpClient<StartMessagingSmsSender>(client => client.Timeout = TimeSpan.FromSeconds(10));

        services.AddScoped<IOtpSender, OtpSender>();

        return services;
    }

    private static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        var rabbitMqSection = configuration.GetSection(RabbitMqOptions.SectionName);
        services.AddValidatedOptions<RabbitMqOptions, RabbitMqOptionsValidator>(rabbitMqSection);
        services.AddValidatedOptions<OutboxOptions, OutboxOptionsValidator>(configuration.GetSection(OutboxOptions.SectionName));
        services.AddHostedService<OutboxPublisherService>();

        if (rabbitMqSection.Get<RabbitMqOptions>() is not { IsConfigured: true })
        {
            return services;
        }

        services.AddScoped<OutboxProcessor>();

        services.AddMassTransit(bus =>
        {
            // On by default, it reports usage data to the MassTransit vendor.
            bus.DisableUsageTelemetry();

            // The outbox absorbs a RabbitMQ outage, so the worst we report is Degraded (still HTTP 200).
            // Unhealthy would make the load balancer take down an API that can still serve every request.
            bus.ConfigureHealthCheckOptions(health => health.MinimalFailureStatus = HealthStatus.Degraded);

            bus.UsingRabbitMq((context, rabbitMq) =>
            {
                var options = context.GetRequiredService<IOptions<RabbitMqOptions>>().Value;

                rabbitMq.Host(options.Host, options.Port, options.VirtualHost, host =>
                {
                    host.Username(options.Username);
                    host.Password(options.Password);

                    if (options.UseTls)
                    {
                        host.UseSsl(ssl => ssl.ServerName = options.Host);
                    }
                });

                rabbitMq.ConfigureEndpoints(context);
            });
        });

        return services;
    }

    // HybridCache keeps a fast in-process copy and, when Redis is configured, a shared copy so every API
    // instance sees the same entries and tag invalidations. It replaces ZigoNow's hand-written Redis cache
    // and distributed lock: stampede protection is built in, and without Redis it still works in memory.
    private static IServiceCollection AddCaching(this IServiceCollection services, IConfiguration configuration)
    {
        var redisConnection = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnection;
                options.InstanceName = "haritaghar:";
            });
        }

        services.AddHybridCache(options =>
        {
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(5)
            };
        });

        return services;
    }

    private static IServiceCollection AddPayments(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatedOptions<RazorpayOptions, RazorpayOptionsValidator>(configuration.GetSection(RazorpayOptions.SectionName));

        // A customer is waiting on some of these calls. A timeout is never treated as a failed payment.
        services.AddHttpClient<IPaymentGateway, RazorpayGateway>(client => client.Timeout = TimeSpan.FromSeconds(10));

        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IRefundRepository, RefundRepository>();
        services.AddScoped<IPaymentQueries, PaymentQueries>();
        services.AddHostedService<BackgroundJobs.PaymentFollowUpJob>();

        return services;
    }

    // Every options class is validated with FluentValidation at startup, so a missing secret stops the
    // deployment immediately instead of failing on the first sign-in.
    private static OptionsBuilder<TOptions> AddValidatedOptions<TOptions, TValidator>(this IServiceCollection services, IConfiguration section)
        where TOptions : class
        where TValidator : class, IValidator<TOptions>
    {
        services.AddSingleton<IValidator<TOptions>, TValidator>();
        services.AddSingleton<IValidateOptions<TOptions>, FluentValidateOptions<TOptions>>();

        return services.AddOptions<TOptions>().Bind(section).ValidateOnStart();
    }
}
