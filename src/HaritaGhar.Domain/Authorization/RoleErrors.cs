using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Authorization;

public static class RoleErrors
{
    public static readonly Error NotFound = Error.NotFound("Role.NotFound", "Role not found.");

    public static readonly Error NameTaken = Error.Conflict("Role.NameTaken", "A role with this name already exists.");

    public static readonly Error PermissionNotFound = Error.NotFound("Role.PermissionNotFound", "Permission not found.");

    public static readonly Error AlreadyGranted = Error.Conflict("Role.PermissionAlreadyGranted", "The role already has this permission.");

    public static readonly Error NotGranted = Error.NotFound("Role.PermissionNotGranted", "The role does not have this permission.");

    public static readonly Error BuiltIn =
        Error.Conflict("Role.BuiltIn", "Built-in roles cannot be renamed or deleted. Change their permissions, or create a new role.");

    public static readonly Error InUse = Error.Conflict("Role.InUse", "Staff members still have this role. Give them another one first.");

    public static readonly Error CannotChangeOwnRole = Error.Forbidden("Role.CannotChangeOwnRole", "You cannot change the role you have yourself.");

    public static readonly Error BeyondOwnAuthority =
        Error.Forbidden("Role.BeyondOwnAuthority", "You can only hand out or manage permissions that you have yourself.");
}
