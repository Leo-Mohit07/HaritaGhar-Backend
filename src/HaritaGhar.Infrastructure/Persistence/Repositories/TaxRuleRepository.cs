using HaritaGhar.Domain.Taxes;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class TaxRuleRepository(ApplicationDbContext dbContext) : ITaxRuleRepository
{
    public Task<TaxRule?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<TaxRule>().FirstOrDefaultAsync(rule => rule.Id == id, cancellationToken);

    public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default) =>
        dbContext.Set<TaxRule>().AnyAsync(rule => rule.Name.ToLower() == name.ToLower() && rule.Id != exceptId, cancellationToken);

    public async Task<IReadOnlyList<TaxRule>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default) =>
        await dbContext.Set<TaxRule>().AsNoTracking()
            .Where(rule => includeInactive || rule.IsActive)
            .OrderBy(rule => rule.RateBasisPoints).ThenBy(rule => rule.Name)
            .ToListAsync(cancellationToken);

    public void Add(TaxRule taxRule) => dbContext.Set<TaxRule>().Add(taxRule);
}
