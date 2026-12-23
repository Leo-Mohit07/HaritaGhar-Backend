using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Authorization;

public sealed class RolePermission : Entity
{
    internal RolePermission(Guid roleId, string permissionCode, DateTime nowUtc)
        : base(Guid.CreateVersion7())
    {
        RoleId = roleId;
        PermissionCode = permissionCode;
        GrantedAtUtc = nowUtc;
    }

    private RolePermission()
    {
    }

    public Guid RoleId { get; private set; }

    public string PermissionCode { get; private set; } = string.Empty;

    public DateTime GrantedAtUtc { get; private set; }
}
