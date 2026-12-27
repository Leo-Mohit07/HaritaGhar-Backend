using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;

namespace HaritaGhar.Domain.Marketplace;

// Copied onto the order because the customer may edit or delete the saved address while the order is
// still on its way.
public sealed class DeliveryAddress : ValueObject
{
    private DeliveryAddress(string line1, string? line2, string? landmark, string city, string postalCode, decimal latitude, decimal longitude)
    {
        Line1 = line1;
        Line2 = line2;
        Landmark = landmark;
        City = city;
        PostalCode = postalCode;
        Latitude = latitude;
        Longitude = longitude;
    }

    public string Line1 { get; }

    public string? Line2 { get; }

    public string? Landmark { get; }

    public string City { get; }

    public string PostalCode { get; }

    public decimal Latitude { get; }

    public decimal Longitude { get; }

    public static DeliveryAddress From(CustomerAddress address) => new(
        address.Line1, address.Line2, address.Landmark, address.City, address.PostalCode, address.Location.Latitude, address.Location.Longitude);

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return Line1;
        yield return Line2;
        yield return Landmark;
        yield return City;
        yield return PostalCode;
        yield return Latitude;
        yield return Longitude;
    }
}
