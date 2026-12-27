namespace HaritaGhar.Domain.Marketplace;

public interface IPlantListingRepository
{
    Task<PlantListing?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlantListing>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    void Add(PlantListing listing);
}

public interface IOrderRepository
{
    Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Order?> FindByRequestIdAsync(Guid customerId, Guid requestId, CancellationToken cancellationToken = default);

    void Add(Order order);
}
