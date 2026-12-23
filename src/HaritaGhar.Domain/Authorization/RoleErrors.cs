using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Authorization;

public static class RoleErrors
{
    public static readonly Error NotFound = Error.NotFound("Role.NotFound", "Role not found.");

    public static readonly Error PermissionNotFound = Error.NotFound("Role.PermissionNotFound", "Permission not found.");

    public static readonly Error AlreadyGranted = Error.Conflict("Role.PermissionAlreadyGranted", "The role already has this permission.");

    public static readonly Error NotGranted = Error.NotFound("Role.PermissionNotGranted", "The role does not have this permission.");

    public static readonly Error SuperAdminIsFixed =
        Error.Forbidden("Role.SuperAdminIsFixed", "SuperAdmin always has every permission and cannot be changed.");
}
