using FluentValidation;

namespace HaritaGhar.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    // Bound from ConnectionStrings:DefaultConnection so standard tooling and environment variables
    // (ConnectionStrings__DefaultConnection) keep working without a custom key.
    public string ConnectionString { get; set; } = string.Empty;

    // Npgsql retries transient failures such as a failover or a dropped connection on a flaky network.
    public int MaxRetryCount { get; set; } = 3;

    public int CommandTimeoutSeconds { get; set; } = 30;

    // Only ever enable in local development; it writes parameter values, which can include PII, to logs.
    public bool EnableSensitiveDataLogging { get; set; }

    // Convenient for local runs and Docker Compose. Production should apply migrations as a separate,
    // reviewed deployment step (for example an idempotent script) so several instances never race.
    public bool ApplyMigrationsOnStartup { get; set; }
}

// We fail at startup on a bad configuration instead of on the first request, which makes a broken
// deployment obvious immediately rather than after users start hitting errors.
internal sealed class DatabaseOptionsValidator : AbstractValidator<DatabaseOptions>
{
    public DatabaseOptionsValidator()
    {
        RuleFor(options => options.ConnectionString)
            .NotEmpty()
            .WithMessage("ConnectionStrings:DefaultConnection must be configured.");

        RuleFor(options => options.MaxRetryCount).InclusiveBetween(0, 10);

        RuleFor(options => options.CommandTimeoutSeconds).InclusiveBetween(1, 600);
    }
}
