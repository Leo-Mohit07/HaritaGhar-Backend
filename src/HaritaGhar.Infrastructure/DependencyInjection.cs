using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Notifications;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Locations;
using HaritaGhar.Application.Partners;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Locations;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Users;
using HaritaGhar.Infrastructure.Authentication;
using HaritaGhar.Infrastructure.Notifications;
using HaritaGhar.Infrastructure.Persistence;
using HaritaGhar.Infrastructure.Persistence.Interceptors;
using HaritaGhar.Infrastructure.Persistence.Queries;
using HaritaGhar.Infrastructure.Persistence.Repositories;
using HaritaGhar.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistence(configuration);
        services.AddAuthenticationServices(configuration);
        services.AddNotifications(configuration);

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
        services.AddScoped<IPartnerQueries, PartnerQueries>();
        services.AddScoped<ILocationQueries, LocationQueries>();

        services.Configure<InitialAdminOptions>(configuration.GetSection(InitialAdminOptions.SectionName));
        services.AddScoped<InitialAdminSeeder>();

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

        return services;
    }

    private static IServiceCollection AddNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<WhatsAppOptions>(configuration.GetSection(WhatsAppOptions.SectionName));

        // A user is staring at the OTP screen, so we give up quickly rather than hang the request.
        services.AddHttpClient<WhatsAppOtpSender>(client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddScoped<IOtpSender, OtpSender>();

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
