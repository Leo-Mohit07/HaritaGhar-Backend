using FluentValidation;

namespace HaritaGhar.Infrastructure.Security;

public sealed class EncryptionOptions
{
    public const string SectionName = "Encryption";

    // Losing or changing this key makes every KYC file and authenticator secret unreadable, so it has to be
    // backed up separately from the database.
    public string Key { get; set; } = string.Empty;
}

internal sealed class EncryptionOptionsValidator : AbstractValidator<EncryptionOptions>
{
    public EncryptionOptionsValidator() =>
        RuleFor(options => options.Key).NotEmpty().MinimumLength(32)
            .WithMessage("Encryption:Key must be at least 32 characters. Set it with user-secrets or an environment variable, and keep a backup.");
}
