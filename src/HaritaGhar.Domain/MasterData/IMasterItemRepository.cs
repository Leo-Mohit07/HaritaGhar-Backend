namespace HaritaGhar.Domain.MasterData;

public interface IMasterItemRepository
{
    // Codes are compared without regard to case, so "indoor" finds "Indoor".
    Task<MasterItem?> GetAsync(MasterList list, string code, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MasterItem>> ListAsync(MasterList list, bool includeInactive, CancellationToken cancellationToken = default);

    void Add(MasterItem item);
}
