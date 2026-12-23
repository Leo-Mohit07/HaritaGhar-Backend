using FluentValidation;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Infrastructure.Persistence;
using HaritaGhar.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistence(configuration);

        return services;
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidator<DatabaseOptions>, DatabaseOptionsValidator>();
        services.AddSingleton<IValidateOptions<DatabaseOptions>, FluentValidateOptions<DatabaseOptions>>();

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Configure(options =>
                options.ConnectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty)
            .ValidateOnStart();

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

        // Lets load balancers and the gateway take an instance out of rotation when it cannot reach the database.
        services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>("postgres", tags: ["ready"]);

        return services;
    }
}
