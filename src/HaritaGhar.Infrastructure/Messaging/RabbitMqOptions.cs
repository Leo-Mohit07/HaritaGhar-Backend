using FluentValidation;

namespace HaritaGhar.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    // Left empty the API still runs, but events stay in the outbox until a broker is configured. That lets
    // someone work on an endpoint without RabbitMQ installed, and nothing is lost in the meantime.
    public string Host { get; set; } = string.Empty;

    // 5672 is the plain port; managed brokers usually expect 5671 together with UseTls.
    public ushort Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public bool UseTls { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
}

internal sealed class RabbitMqOptionsValidator : AbstractValidator<RabbitMqOptions>
{
    public RabbitMqOptionsValidator()
    {
        // Credentials only matter once a broker is configured, so a machine without one can still start.
        When(options => options.IsConfigured, () =>
        {
            RuleFor(options => options.Port).NotEmpty().WithMessage("RabbitMq:Port must be configured.");
            RuleFor(options => options.VirtualHost).NotEmpty().WithMessage("RabbitMq:VirtualHost must be configured.");
            RuleFor(options => options.Username).NotEmpty().WithMessage("RabbitMq:Username must be configured.");
            RuleFor(options => options.Password).NotEmpty().WithMessage("RabbitMq:Password must be configured.");
        });
    }
}
