using FluentValidation;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Partners;

internal static class PartnerRules
{
    private static readonly PartnerCapabilities AllCapabilities =
        Enum.GetValues<PartnerCapabilities>().Aggregate(PartnerCapabilities.None, (all, flag) => all | flag);

    // Rejects zero and any bit that is not a known capability, which plain IsInEnum does not do for flags.
    public static IRuleBuilderOptions<T, PartnerCapabilities> ValidCapabilities<T>(this IRuleBuilder<T, PartnerCapabilities> rule) =>
        rule.Must(value => value != PartnerCapabilities.None && (value & ~AllCapabilities) == 0)
            .WithMessage("Choose at least one valid capability.");

    public static IRuleBuilderOptions<T, string?> HttpsUrl<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(PartnerDocument.UrlMaxLength)
            .Must(url => url is null || (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
            .WithMessage("Must be an https URL.");
}
