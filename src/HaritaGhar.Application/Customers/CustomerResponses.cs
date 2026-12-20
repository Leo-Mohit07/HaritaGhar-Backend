using HaritaGhar.Domain.Customers;

namespace HaritaGhar.Application.Customers;

public sealed record CustomerAddressResponse(
    Guid Id,
    string Label,
    string Type,
    string Line1,
    string? Line2,
    string? Landmark,
    string City,
    Guid? CityId,
    string PostalCode,
    decimal Latitude,
    decimal Longitude,
    bool IsDefault)
{
    public static CustomerAddressResponse From(CustomerAddress address) => new(
        address.Id,
        address.Label,
        address.Type.ToString(),
        address.Line1,
        address.Line2,
        address.Landmark,
        address.City,
        address.CityId,
        address.PostalCode,
        address.Location.Latitude,
        address.Location.Longitude,
        address.IsDefault);
}

public sealed record CustomerProfileResponse(
    Guid Id,
    string FullName,
    string PhoneNumber,
    string? Email,
    string? ProfilePhotoUrl,
    string PreferredLanguage,
    string Status,
    IReadOnlyList<CustomerAddressResponse> Addresses)
{
    public static CustomerProfileResponse From(Customer customer) => new(
        customer.Id,
        customer.FullName,
        customer.PhoneNumber.Value,
        customer.Email?.Value,
        customer.ProfilePhotoUrl,
        customer.PreferredLanguage.ToString(),
        customer.Status.ToString(),
        [.. customer.Addresses
            .OrderByDescending(address => address.IsDefault)
            .ThenByDescending(address => address.CreatedAtUtc)
            .Select(CustomerAddressResponse.From)]);
}
