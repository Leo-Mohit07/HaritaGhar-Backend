using FluentValidation;

namespace HaritaGhar.Infrastructure.Payments;

public sealed class RazorpayOptions
{
    public const string SectionName = "Razorpay";

    public string BaseUrl { get; set; } = "https://api.razorpay.com";

    public string KeyId { get; set; } = string.Empty;

    public string KeySecret { get; set; } = string.Empty;

    // Chosen by us when adding the webhook in the Razorpay dashboard. It is not the key secret.
    public string WebhookSecret { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(KeyId) && !string.IsNullOrWhiteSpace(KeySecret);
}

// Leaving Razorpay out entirely is fine: the rest of the API works and only paying returns a 503. A half
// finished setup is refused at startup instead of being discovered by a customer.
internal sealed class RazorpayOptionsValidator : AbstractValidator<RazorpayOptions>
{
    public RazorpayOptionsValidator()
    {
        RuleFor(options => options.BaseUrl)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out _)).WithMessage("Razorpay:BaseUrl must be an absolute URL.");

        RuleFor(options => options)
            .Must(options => string.IsNullOrWhiteSpace(options.KeyId) == string.IsNullOrWhiteSpace(options.KeySecret))
            .WithMessage("Set both Razorpay:KeyId and Razorpay:KeySecret, or neither.");

        // Test keys may go without it, because Razorpay cannot reach a developer's machine anyway.
        RuleFor(options => options.WebhookSecret)
            .NotEmpty().When(options => options.KeyId.StartsWith("rzp_live_", StringComparison.Ordinal))
            .WithMessage("Razorpay:WebhookSecret is required with live keys.");
    }
}
