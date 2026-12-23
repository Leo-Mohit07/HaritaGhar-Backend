namespace HaritaGhar.Domain.Taxes;

public interface ITaxRuleRepository
{
    Task<TaxRule?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TaxRule>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default);

    void Add(TaxRule taxRule);
}
