using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Domain.Authorization;

// The permissions held by one account role. Users still carry a single role on their token; what that
// role may do is looked up here, so access can be tightened without anyone having to sign in again.
public sealed class Role : AggregateRoot
{
    private readonly List<RolePermission> _grants = [];

    private Role(Guid id, UserRole name, DateTime nowUtc)
        : base(id)
    {
        Name = name;
        CreatedAtUtc = nowUtc;
    }

    private Role()
    {
    }

    public UserRole Name { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public IReadOnlyCollection<RolePermission> Grants => _grants.AsReadOnly();

    public static Role Create(UserRole name, DateTime nowUtc) => new(Guid.CreateVersion7(), name, nowUtc);

    public bool Has(string permissionCode) => _grants.Any(grant => grant.PermissionCode == permissionCode);

    public Result Grant(string permissionCode, DateTime nowUtc)
    {
        if (Has(permissionCode))
        {
            return RoleErrors.AlreadyGranted;
        }

        _grants.Add(new RolePermission(Id, permissionCode, nowUtc));
        RaiseDomainEvent(new RolePermissionsChangedDomainEvent(Name, permissionCode, Granted: true));
        return Result.Success();
    }

    // SuperAdmin cannot lose permissions: otherwise one mistaken click could leave nobody able to grant
    // them back, and fixing that would need direct database access.
    public Result Revoke(string permissionCode)
    {
        if (Name == UserRole.SuperAdmin)
        {
            return RoleErrors.SuperAdminIsFixed;
        }

        var grant = _grants.FirstOrDefault(item => item.PermissionCode == permissionCode);
        if (grant is null)
        {
            return RoleErrors.NotGranted;
        }

        _grants.Remove(grant);
        RaiseDomainEvent(new RolePermissionsChangedDomainEvent(Name, permissionCode, Granted: false));
        return Result.Success();
    }
}
