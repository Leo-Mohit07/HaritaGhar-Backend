using HaritaGhar.Domain.Commissions;
using HaritaGhar.Domain.Partners;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class CommissionRateRepository(ApplicationDbContext dbContext) : ICommissionRateRepository
{
    public Task<CommissionRate?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<CommissionRate>().FirstOrDefaultAsync(rate => rate.Id == id, cancellationToken);

    public Task<CommissionRate?> GetInForceAsync(PartnerCapabilities capability, DateTime atUtc, CancellationToken cancellationToken = default) =>
        dbContext.Set<CommissionRate>().AsNoTracking()
            .Where(rate => rate.Capability == capability && rate.EffectiveFromUtc <= atUtc)
            .OrderByDescending(rate => rate.EffectiveFromUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> StartExistsAsync(PartnerCapabilities capability, DateTime effectiveFromUtc, CancellationToken cancellationToken = default) =>
        dbContext.Set<CommissionRate>().AnyAsync(rate => rate.Capability == capability && rate.EffectiveFromUtc == effectiveFromUtc, cancellationToken);

    public async Task<IReadOnlyList<CommissionRate>> ListAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Set<CommissionRate>().AsNoTracking()
            .OrderBy(rate => rate.Capability).ThenByDescending(rate => rate.EffectiveFromUtc)
            .ToListAsync(cancellationToken);

    public void Add(CommissionRate rate) => dbContext.Set<CommissionRate>().Add(rate);

    public void Remove(CommissionRate rate) => dbContext.Set<CommissionRate>().Remove(rate);
}
