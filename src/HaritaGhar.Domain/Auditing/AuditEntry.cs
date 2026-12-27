using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Auditing;

// One thing a staff member did or looked at. Entries are only ever added; a database trigger refuses
// changes and deletes, so nobody can tidy up after themselves even with direct SQL access as the app user.
public sealed class AuditEntry : Entity
{
    public const int ActionMaxLength = 100;
    public const int IpAddressMaxLength = 45;

    private AuditEntry()
    {
    }

    public Guid ActorId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    // The partner, user, role or other record the action was about, when there is exactly one.
    public Guid? SubjectId { get; private set; }

    // What was asked for, as JSON, without passwords or tokens.
    public string? Details { get; private set; }

    public string? IpAddress { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    public static AuditEntry Create(Guid actorId, string action, Guid? subjectId, string? details, string? ipAddress, DateTime nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        ActorId = actorId,
        Action = action,
        SubjectId = subjectId,
        Details = details,
        IpAddress = ipAddress,
        OccurredAtUtc = nowUtc
    };
}

public interface IAuditLog
{
    // Saved together with the change it describes, so neither can exist without the other.
    void Add(AuditEntry entry);

    // For an action that was refused after its entry was prepared.
    void Discard(AuditEntry entry);
}
