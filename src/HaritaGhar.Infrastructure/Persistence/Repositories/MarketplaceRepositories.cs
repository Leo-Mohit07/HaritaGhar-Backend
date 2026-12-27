using HaritaGhar.Domain.Marketplace;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class PlantListingRepository(ApplicationDbContext dbContext) : IPlantListingRepository
{
    public Task<PlantListing?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<PlantListing>().FirstOrDefaultAsync(plant => plant.Id == id, cancellationToken);

    public async Task<IReadOnlyList<PlantListing>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        await dbContext.Set<PlantListing>().Where(plant => ids.Contains(plant.Id)).ToListAsync(cancellationToken);

    public void Add(PlantListing listing) => dbContext.Set<PlantListing>().Add(listing);
}

internal sealed class OrderRepository(ApplicationDbContext dbContext) : IOrderRepository
{
    private IQueryable<Order> OrdersWithItems => dbContext.Set<Order>().Include(order => order.Items);

    public Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        OrdersWithItems.FirstOrDefaultAsync(order => order.Id == id, cancellationToken);

    public Task<Order?> FindByRequestIdAsync(Guid customerId, Guid requestId, CancellationToken cancellationToken = default) =>
        OrdersWithItems.FirstOrDefaultAsync(order => order.CustomerId == customerId && order.RequestId == requestId, cancellationToken);

    public void Add(Order order) => dbContext.Set<Order>().Add(order);
}
