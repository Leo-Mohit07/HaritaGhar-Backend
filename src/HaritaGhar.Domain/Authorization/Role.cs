using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Authorization;

// A named set of permissions for staff, such as "Support" or "Finance". SuperAdmin is deliberately not a
// role: it is a kind of account that always has every permission, so no edit here can lock the owner out.
public sealed class Role : AggregateRoot
{
    public const int NameMaxLength = 50;
    public const int DescriptionMaxLength = 300;

    private readonly List<RolePermission> _grants = [];

    private Role(Guid id, string name, string description, bool isBuiltIn, DateTime nowUtc)
        : base(id)
    {
        Name = name;
        Description = description;
        IsBuiltIn = isBuiltIn;
        CreatedAtUtc = nowUtc;
    }

    private Role()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    // Built-in roles can have their permissions changed but cannot be renamed or deleted, because the
    // startup seeding finds them by name and would create them again.
    public bool IsBuiltIn { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public IReadOnlyCollection<RolePermission> Grants => _grants.AsReadOnly();

    public static Role Create(string name, string description, DateTime nowUtc, bool isBuiltIn = false) =>
        new(Guid.CreateVersion7(), name.Trim(), description.Trim(), isBuiltIn, nowUtc);

    public bool Has(string permissionCode) => _grants.Any(grant => grant.PermissionCode == permissionCode);

    public Result Describe(string name, string description)
    {
        if (IsBuiltIn && name.Trim() != Name)
        {
            return RoleErrors.BuiltIn;
        }

        Name = name.Trim();
        Description = description.Trim();
        return Result.Success();
    }

    public Result EnsureCanBeDeleted() => IsBuiltIn ? RoleErrors.BuiltIn : Result.Success();

    public Result Grant(string permissionCode, DateTime nowUtc)
    {
        if (Has(permissionCode))
        {
            return RoleErrors.AlreadyGranted;
        }

        _grants.Add(new RolePermission(Id, permissionCode, nowUtc));
        RaiseDomainEvent(new RolePermissionsChangedDomainEvent(Id, permissionCode, Granted: true));
        return Result.Success();
    }

    public Result Revoke(string permissionCode)
    {
        var grant = _grants.FirstOrDefault(item => item.PermissionCode == permissionCode);
        if (grant is null)
        {
            return RoleErrors.NotGranted;
        }

        _grants.Remove(grant);
        RaiseDomainEvent(new RolePermissionsChangedDomainEvent(Id, permissionCode, Granted: false));
        return Result.Success();
    }
}
