using HaritaGhar.Domain.MasterData;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class MasterItemRepository(ApplicationDbContext dbContext) : IMasterItemRepository
{
    public Task<MasterItem?> GetAsync(MasterList list, string code, CancellationToken cancellationToken = default) =>
        Items(list).FirstOrDefaultAsync(item => item.Code.ToLower() == code.Trim().ToLower(), cancellationToken);

    public async Task<IReadOnlyList<MasterItem>> ListAsync(MasterList list, bool includeInactive, CancellationToken cancellationToken = default) =>
        await Items(list).AsNoTracking()
            .Where(item => includeInactive || item.IsActive)
            .OrderBy(item => item.SortOrder).ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);

    public void Add(MasterItem item) => dbContext.Add(item);

    private IQueryable<MasterItem> Items(MasterList list) => list switch
    {
        MasterList.PlantCategories => dbContext.Set<PlantCategory>(),
        MasterList.Units => dbContext.Set<Unit>(),
        MasterList.EquipmentTypes => dbContext.Set<EquipmentType>(),
        MasterList.WorkerSkills => dbContext.Set<WorkerSkill>(),
        MasterList.CareServices => dbContext.Set<CareService>(),
        MasterList.LandTypes => dbContext.Set<LandType>(),
        MasterList.SoilTypes => dbContext.Set<SoilType>(),
        MasterList.Crops => dbContext.Set<Crop>(),
        MasterList.Reasons => dbContext.Set<Reason>(),
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, "Unknown master list.")
    };
}
