namespace HaritaGhar.Contracts.Locations;

public sealed record CreateStateRequest(string Name, string Code, string? GstCode, bool IsUnionTerritory);

public sealed record CreateCityRequest(Guid DistrictId, string Name, decimal? Latitude, decimal? Longitude);

// LgdCode is the district's number in the government's Local Government Directory, when it has one.
public sealed record CreateDistrictRequest(string Name, int? LgdCode);

public sealed record RenameLocationRequest(string Name);

public sealed record UpdateCityRequest(string Name, Guid DistrictId);

public sealed record SetActiveRequest(bool IsActive);
