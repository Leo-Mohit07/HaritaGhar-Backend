using HaritaGhar.Domain.Partners;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class KycRequirementRepository(ApplicationDbContext dbContext) : IKycRequirementRepository
{
    // Read fresh every time instead of cached: it decides who may go live and is a handful of rows.
    public async Task<KycPolicy> GetPolicyAsync(CancellationToken cancellationToken = default) =>
        new(await dbContext.Set<KycRequirement>().AsNoTracking().ToListAsync(cancellationToken));

    public async Task<IReadOnlyList<KycRequirement>> ListAsync(PartnerCapabilities capability, CancellationToken cancellationToken = default) =>
        await dbContext.Set<KycRequirement>().Where(requirement => requirement.Capability == capability).ToListAsync(cancellationToken);

    public void Add(KycRequirement requirement) => dbContext.Set<KycRequirement>().Add(requirement);

    public void Remove(KycRequirement requirement) => dbContext.Set<KycRequirement>().Remove(requirement);
}
