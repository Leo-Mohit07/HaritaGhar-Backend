using FluentValidation;
using HaritaGhar.Application.Abstractions.Behaviors;
using HaritaGhar.Application.Auditing;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Application.Payments;
using HaritaGhar.Application.Users.AdminLogin;
using Microsoft.Extensions.DependencyInjection;

namespace HaritaGhar.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);

            // Order matters: logging wraps validation so rejected requests are still logged with their
            // validation error code and timing.
            configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
            configuration.AddOpenBehavior(typeof(AuditBehavior<,>));
        });

        // internal validators are included so they do not need to be public just for DI to find them.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        // Handlers ask for TimeProvider instead of reading DateTime.UtcNow, so tests can freeze time when
        // checking OTP expiry and refresh token lifetimes.
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IStaffAccessProvider, StaffAccessProvider>();
        services.AddScoped<StaffAuthority>();
        services.AddScoped<StaffCredentialChecker>();
        services.AddScoped<StaffActivity>();
        services.AddScoped<PaymentSettler>();

        return services;
    }
}
