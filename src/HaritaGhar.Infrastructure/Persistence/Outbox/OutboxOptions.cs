using FluentValidation;

namespace HaritaGhar.Infrastructure.Persistence.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    public int PollIntervalSeconds { get; set; } = 2;

    // Rows stay locked, and are re-sent together after a crash, for the length of one batch. Keep it modest.
    public int BatchSize { get; set; } = 50;

    // MassTransit waits for the broker to come back instead of failing, so we need our own limit to avoid
    // holding a database transaction open for the whole outage.
    public int PublishTimeoutSeconds { get; set; } = 10;

    // Ceiling for the growing pause between attempts, both for a failing message and for a broker outage.
    public int MaxRetryDelaySeconds { get; set; } = 60;
}

internal sealed class OutboxOptionsValidator : AbstractValidator<OutboxOptions>
{
    public OutboxOptionsValidator()
    {
        RuleFor(options => options.PollIntervalSeconds).InclusiveBetween(1, 300);
        RuleFor(options => options.BatchSize).InclusiveBetween(1, 1000);
        RuleFor(options => options.PublishTimeoutSeconds).InclusiveBetween(1, 60);
        RuleFor(options => options.MaxRetryDelaySeconds).InclusiveBetween(1, 3600);
    }
}
