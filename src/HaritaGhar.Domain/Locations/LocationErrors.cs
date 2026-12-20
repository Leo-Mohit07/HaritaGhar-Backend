using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Locations;

public static class LocationErrors
{
    public static readonly Error StateNotFound = Error.NotFound("Location.StateNotFound", "State not found.");

    public static readonly Error CityNotFound = Error.NotFound("Location.CityNotFound", "City not found.");

    public static readonly Error StateCodeTaken = Error.Conflict("Location.StateCodeTaken", "A state with this code already exists.");

    public static readonly Error CityNameTaken = Error.Conflict("Location.CityNameTaken", "This state already has a city with that name.");
}
