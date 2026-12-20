namespace HaritaGhar.Contracts.Locations;

public sealed record CreateStateRequest(string Name, string Code);

public sealed record CreateCityRequest(string Name, decimal? Latitude, decimal? Longitude);

public sealed record SetActiveRequest(bool IsActive);
