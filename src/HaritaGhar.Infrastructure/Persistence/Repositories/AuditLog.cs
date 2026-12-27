using HaritaGhar.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class AuditLog(ApplicationDbContext dbContext) : IAuditLog
{
    public void Add(AuditEntry entry) => dbContext.Set<AuditEntry>().Add(entry);

    public void Discard(AuditEntry entry) => dbContext.Entry(entry).State = EntityState.Detached;
}
