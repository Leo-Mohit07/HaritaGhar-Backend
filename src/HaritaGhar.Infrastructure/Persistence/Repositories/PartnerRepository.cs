using HaritaGhar.Domain.Partners;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class PartnerRepository(ApplicationDbContext dbContext) : IPartnerRepository
{
    private IQueryable<Partner> PartnersWithDocuments => dbContext.Set<Partner>().Include(partner => partner.Documents);

    public Task<Partner?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        PartnersWithDocuments.FirstOrDefaultAsync(partner => partner.Id == id, cancellationToken);

    public Task<Partner?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        PartnersWithDocuments.FirstOrDefaultAsync(partner => partner.UserId == userId, cancellationToken);

    public Task<bool> ExistsForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Set<Partner>().AnyAsync(partner => partner.UserId == userId, cancellationToken);

    public void Add(Partner partner) => dbContext.Set<Partner>().Add(partner);
}
