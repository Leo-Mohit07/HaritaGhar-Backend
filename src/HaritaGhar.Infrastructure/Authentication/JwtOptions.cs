using FluentValidation;

namespace HaritaGhar.Infrastructure.Authentication;

// Bound from the existing "JwtSettings" section so current deployment configuration keeps working.
public sealed class JwtOptions
{
    public const string SectionName = "JwtSettings";

    public string Secret { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    // Short-lived on purpose: we do not keep a revocation list for access tokens, so this is the
    // longest a suspended user's existing token can still work.
    public int AccessTokenMinutes { get; set; } = 15;
}

internal sealed class JwtOptionsValidator : AbstractValidator<JwtOptions>
{
    public JwtOptionsValidator()
    {
        // HS256 needs at least 256 bits of key material; a short secret makes tokens forgeable.
        RuleFor(options => options.Secret).NotEmpty().MinimumLength(32)
            .WithMessage("JwtSettings:Secret must be at least 32 characters. Set it with user-secrets or an environment variable.");
        RuleFor(options => options.Issuer).NotEmpty();
        RuleFor(options => options.Audience).NotEmpty();
        RuleFor(options => options.AccessTokenMinutes).InclusiveBetween(1, 120);
    }
}
