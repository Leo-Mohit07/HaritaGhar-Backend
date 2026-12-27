using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Locations;

public static class LocationErrors
{
    public static readonly Error StateNotFound = Error.NotFound("Location.StateNotFound", "State not found.");

    public static readonly Error DistrictNotFound = Error.NotFound("Location.DistrictNotFound", "District not found in this state.");

    public static readonly Error PostalCodeNotFound = Error.NotFound(
        "Location.PostalCodeNotFound", "We do not know this PIN code. Choose the state and city by hand.");

    public static readonly Error GstCodeTaken = Error.Conflict("Location.GstCodeTaken", "Another state already uses this GST code.");

    public static readonly Error DistrictTaken = Error.Conflict(
        "Location.DistrictTaken", "This state already has a district with that name, or the LGD code is already used.");

    public static readonly Error CityNotFound = Error.NotFound("Location.CityNotFound", "City not found.");

    public static readonly Error StateCodeTaken = Error.Conflict("Location.StateCodeTaken", "A state with this code already exists.");

    public static readonly Error CityNameTaken = Error.Conflict("Location.CityNameTaken", "This state already has a city with that name.");
}
