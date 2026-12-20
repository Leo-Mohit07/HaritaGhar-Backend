using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;

namespace HaritaGhar.Infrastructure.Authentication;

internal sealed class OtpOptionsValidator : AbstractValidator<OtpOptions>
{
    public OtpOptionsValidator()
    {
        RuleFor(options => options.Pepper).NotEmpty().MinimumLength(32)
            .WithMessage("Otp:Pepper must be at least 32 characters. Set it with user-secrets or an environment variable.");
        RuleFor(options => options.DefaultChannel).IsInEnum();
        RuleFor(options => options.MaxRequestsPerWindow).InclusiveBetween(1, 20);
        RuleFor(options => options.WindowMinutes).InclusiveBetween(1, 120);
    }
}
