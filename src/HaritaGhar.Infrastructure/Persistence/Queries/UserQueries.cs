using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Users.Administration;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Queries;

internal sealed class UserQueries(ApplicationDbContext dbContext, TimeProvider timeProvider) : IUserQueries
{
    private IQueryable<User> CustomersAndPartners =>
        dbContext.Set<User>().AsNoTracking().Where(user => user.Roles.Contains(UserRole.Customer) || user.Roles.Contains(UserRole.Partner));

    public async Task<PagedResponse<UserSummaryResponse>> ListAsync(ListUsersQuery filter, CancellationToken cancellationToken = default)
    {
        var query = CustomersAndPartners;
        if (filter.Role is { } role)
        {
            query = query.Where(user => user.Roles.Contains(role));
        }

        if (filter.Status is { } status)
        {
            query = query.Where(user => user.Status == status);
        }

        if (filter.PhoneNumber is not null)
        {
            var phone = PhoneNumber.Create(filter.PhoneNumber).Value;
            query = query.Where(user => user.PhoneNumber == phone);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderByDescending(user => user.CreatedAtUtc).ThenBy(user => user.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        Guid[] ids = [.. users.Select(user => user.Id)];
        var customerNames = await dbContext.Set<Customer>().AsNoTracking().Where(customer => ids.Contains(customer.UserId))
            .Select(customer => new { customer.UserId, customer.FullName })
            .ToDictionaryAsync(row => row.UserId, row => row.FullName, cancellationToken);
        var partnerNames = await dbContext.Set<Partner>().AsNoTracking().Where(partner => ids.Contains(partner.UserId))
            .Select(partner => new { partner.UserId, partner.FullName })
            .ToDictionaryAsync(row => row.UserId, row => row.FullName, cancellationToken);

        return new PagedResponse<UserSummaryResponse>(
            [.. users.Select(user => new UserSummaryResponse(
                user.Id,
                partnerNames.GetValueOrDefault(user.Id) ?? customerNames.GetValueOrDefault(user.Id),
                user.PhoneNumber?.Masked(),
                [.. user.Roles.Select(role => role.ToString())],
                user.Status.ToString(),
                user.CreatedAtUtc,
                user.LastSignInAtUtc))],
            filter.Page,
            filter.PageSize,
            totalCount);
    }

    public async Task<UserDetailResponse?> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await CustomersAndPartners.FirstOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var customer = await dbContext.Set<Customer>().AsNoTracking().Where(item => item.UserId == userId)
            .Select(item => new { item.Id, item.FullName }).FirstOrDefaultAsync(cancellationToken);
        var partner = await dbContext.Set<Partner>().AsNoTracking().Where(item => item.UserId == userId)
            .Select(item => new { item.Id, item.FullName }).FirstOrDefaultAsync(cancellationToken);
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var activeSessions = await dbContext.Set<RefreshToken>()
            .CountAsync(token => token.UserId == userId && token.RevokedAtUtc == null && token.ExpiresAtUtc > nowUtc, cancellationToken);

        return new UserDetailResponse(
            user.Id,
            partner?.FullName ?? customer?.FullName,
            user.PhoneNumber?.Value,
            [.. user.Roles.Select(role => role.ToString())],
            user.Status.ToString(),
            user.CreatedAtUtc,
            user.LastSignInAtUtc,
            customer?.Id,
            partner?.Id,
            activeSessions);
    }
}
