using System.Text.Json;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Auditing;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Application.Staff;
using HaritaGhar.Domain.Auditing;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Queries;

internal sealed class StaffQueries(ApplicationDbContext dbContext) : IStaffQueries
{
    public async Task<StaffAccess?> GetAccessAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var staff = await dbContext.Set<User>().AsNoTracking()
            .Where(user => user.Id == userId && (user.Roles.Contains(UserRole.Admin) || user.Roles.Contains(UserRole.SuperAdmin)))
            .Select(user => new { user.Status, user.Roles, user.StaffRoleId, user.SessionsRevokedAtUtc })
            .FirstOrDefaultAsync(cancellationToken);
        if (staff is null)
        {
            return null;
        }

        // A SuperAdmin's permissions come from the code, so a new one works before anybody grants it.
        var isSuperAdmin = staff.Roles.Contains(UserRole.SuperAdmin);
        string[] permissions = isSuperAdmin
            ? [.. Permissions.All.Select(permission => permission.Code)]
            : await dbContext.Set<RolePermission>().AsNoTracking()
                .Where(grant => grant.RoleId == staff.StaffRoleId)
                .Select(grant => grant.PermissionCode)
                .Order()
                .ToArrayAsync(cancellationToken);

        return new StaffAccess(staff.Status == UserStatus.Active, isSuperAdmin, staff.StaffRoleId, permissions, staff.SessionsRevokedAtUtc);
    }

    public async Task<IReadOnlyList<StaffResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await (
            from user in dbContext.Set<User>().AsNoTracking()
            where user.Roles.Contains(UserRole.Admin) || user.Roles.Contains(UserRole.SuperAdmin)
            join role in dbContext.Set<Role>().IgnoreAutoIncludes() on user.StaffRoleId equals role.Id into roles
            from role in roles.DefaultIfEmpty()
            orderby user.CreatedAtUtc
            select new
            {
                user.Id,
                user.StaffName,
                user.Email,
                user.Roles,
                user.StaffRoleId,
                RoleName = role == null ? null : role.Name,
                user.Status,
                user.IsMfaEnabled,
                user.TemporaryPasswordExpiresAtUtc,
                user.CreatedAtUtc,
                user.LastSignInAtUtc
            }).ToListAsync(cancellationToken);

        return [.. rows.Select(row => new StaffResponse(
            row.Id,
            row.StaffName,
            row.Email?.Value,
            row.Roles.Contains(UserRole.SuperAdmin),
            row.StaffRoleId,
            row.RoleName,
            row.Status.ToString(),
            row.IsMfaEnabled,
            row.TemporaryPasswordExpiresAtUtc is not null,
            row.CreatedAtUtc,
            row.LastSignInAtUtc))];
    }
}

internal sealed class AuditQueries(ApplicationDbContext dbContext) : IAuditQueries
{
    public async Task<PagedResponse<AuditEntryResponse>> ListAsync(ListAuditLogQuery filter, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Set<AuditEntry>().AsNoTracking()
            .Where(entry => (filter.ActorId == null || entry.ActorId == filter.ActorId)
                && (filter.SubjectId == null || entry.SubjectId == filter.SubjectId)
                && (string.IsNullOrEmpty(filter.Action) || entry.Action == filter.Action)
                && (filter.FromUtc == null || entry.OccurredAtUtc >= filter.FromUtc)
                && (filter.ToUtc == null || entry.OccurredAtUtc < filter.ToUtc));

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(entry => entry.OccurredAtUtc).ThenByDescending(entry => entry.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        Guid[] actorIds = [.. rows.Select(row => row.ActorId).Distinct()];
        var emails = await dbContext.Set<User>().AsNoTracking()
            .Where(user => actorIds.Contains(user.Id))
            .Select(user => new { user.Id, user.Email })
            .ToDictionaryAsync(user => user.Id, user => user.Email?.Value, cancellationToken);

        return new PagedResponse<AuditEntryResponse>(
            [.. rows.Select(row => new AuditEntryResponse(
                row.Id,
                row.OccurredAtUtc,
                row.ActorId,
                emails.GetValueOrDefault(row.ActorId),
                row.Action,
                row.SubjectId,
                row.Details is null ? null : JsonSerializer.Deserialize<JsonElement>(row.Details),
                row.IpAddress))],
            filter.Page,
            filter.PageSize,
            totalCount);
    }
}
