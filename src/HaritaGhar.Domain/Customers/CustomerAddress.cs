using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Customers;

// Where plants get delivered, where a gardener visits for a maintenance contract, or where rented
// equipment is dropped off. Owned by Customer so the "only one default" rule is enforced in one place.
public sealed class CustomerAddress : Entity
{
    public const int LabelMaxLength = 50;
    public const int LineMaxLength = 250;
    public const int CityMaxLength = 100;
    public const int PostalCodeMaxLength = 10;

    internal CustomerAddress(Guid customerId, AddressDetails details, bool isDefault, DateTime nowUtc)
        : base(Guid.CreateVersion7())
    {
        CustomerId = customerId;
        Apply(details);
        IsDefault = isDefault;
        CreatedAtUtc = nowUtc;
    }

    private CustomerAddress()
    {
    }

    public Guid CustomerId { get; private set; }

    public string Label { get; private set; } = string.Empty;

    public AddressType Type { get; private set; }

    public string Line1 { get; private set; } = string.Empty;

    public string? Line2 { get; private set; }

    public string? Landmark { get; private set; }

    public string City { get; private set; } = string.Empty;

    public Guid? CityId { get; private set; }

    public string PostalCode { get; private set; } = string.Empty;

    public GeoCoordinate Location { get; private set; } = null!;

    public bool IsDefault { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    internal void Apply(AddressDetails details)
    {
        Label = details.Label;
        Type = details.Type;
        Line1 = details.Line1;
        Line2 = details.Line2;
        Landmark = details.Landmark;
        City = details.City;
        CityId = details.CityId;
        PostalCode = details.PostalCode;
        Location = details.Location;
    }

    internal void MarkAsDefault() => IsDefault = true;

    internal void UnmarkAsDefault() => IsDefault = false;
}

// Groups the address fields so adding a field later does not ripple through every method signature.
public sealed record AddressDetails(
    string Label,
    AddressType Type,
    string Line1,
    string? Line2,
    string? Landmark,
    string City,
    Guid? CityId,
    string PostalCode,
    GeoCoordinate Location);
