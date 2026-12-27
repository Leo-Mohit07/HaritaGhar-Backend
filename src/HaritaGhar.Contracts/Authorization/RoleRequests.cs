namespace HaritaGhar.Contracts.Authorization;

public sealed record CreateRoleRequest(string Name, string? Description, IReadOnlyList<string>? Permissions);

public sealed record UpdateRoleRequest(string Name, string? Description);

public sealed record ChangeRolePermissionRequest(string Permission);
