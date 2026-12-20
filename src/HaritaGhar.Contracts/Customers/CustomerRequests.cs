namespace HaritaGhar.Contracts.Customers;

public sealed record CreateCustomerProfileRequest(string FullName);

public sealed record UpdateCustomerProfileRequest(string FullName, string? Email, string? ProfilePhotoUrl, string PreferredLanguage);

// Coordinates are decimals end to end so a pin dropped on the map is stored exactly as sent.
public sealed record AddressRequest(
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
    bool MakeDefault = false);
