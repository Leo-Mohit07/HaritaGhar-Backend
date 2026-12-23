using FluentValidation;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;

namespace HaritaGhar.Application.Customers;

// Address fields as they arrive from the app. Kept separate from the domain AddressDetails because
// coordinates arrive as raw decimals and only become a GeoCoordinate after validation.
public sealed record AddressInput(
    string Label,
    AddressType Type,
    string Line1,
    string? Line2,
    string? Landmark,
    string City,
    Guid? CityId,
    string PostalCode,
    decimal Latitude,
    decimal Longitude)
{
    // Safe to call only after AddressInputValidator has passed, which the pipeline guarantees.
    public AddressDetails ToDetails() => new(
        Label.Trim(),
        Type,
        Line1.Trim(),
        Line2?.Trim(),
        Landmark?.Trim(),
        City.Trim(),
        CityId,
        PostalCode.Trim(),
        GeoCoordinate.Create(Latitude, Longitude).Value);
}

internal sealed class AddressInputValidator : AbstractValidator<AddressInput>
{
    public AddressInputValidator()
    {
        RuleFor(input => input.Label).NotEmpty().MaximumLength(CustomerAddress.LabelMaxLength);
        RuleFor(input => input.Type).IsInEnum();
        RuleFor(input => input.Line1).NotEmpty().MaximumLength(CustomerAddress.LineMaxLength);
        RuleFor(input => input.Line2).MaximumLength(CustomerAddress.LineMaxLength);
        RuleFor(input => input.Landmark).MaximumLength(CustomerAddress.LineMaxLength);
        RuleFor(input => input.City).NotEmpty().MaximumLength(CustomerAddress.CityMaxLength);

        // Indian PIN codes are six digits and never start with zero.
        RuleFor(input => input.PostalCode).NotEmpty().Matches("^[1-9][0-9]{5}$").WithMessage("PIN code must be 6 digits.");
        RuleFor(input => input.Latitude).InclusiveBetween(-90m, 90m);
        RuleFor(input => input.Longitude).InclusiveBetween(-180m, 180m);
    }
}
