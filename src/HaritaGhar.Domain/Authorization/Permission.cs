using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Authorization;

// A grantable capability such as "partners.review". Ported from ZigoNow's RBAC model; the code is the
// identity, so renaming one is a deliberate migration rather than an accidental edit.
public sealed class Permission : AggregateRoot
{
    public const int CodeMaxLength = 100;
    public const int DescriptionMaxLength = 300;

    private Permission(Guid id, string code, string description, DateTime nowUtc)
        : base(id)
    {
        Code = code;
        Description = description;
        CreatedAtUtc = nowUtc;
    }

    private Permission()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public static Permission Create(string code, string description, DateTime nowUtc) =>
        new(Guid.CreateVersion7(), code, description, nowUtc);

    public void Describe(string description) => Description = description;
}
