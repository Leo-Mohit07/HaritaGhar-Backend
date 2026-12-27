namespace HaritaGhar.Contracts.Staff;

// Send a RoleId, or IsSuperAdmin: true, never both.
public sealed record AddStaffRequest(string Name, string Email, Guid? RoleId, bool IsSuperAdmin = false);

public sealed record ChangeStaffRoleRequest(Guid? RoleId, bool IsSuperAdmin = false);
