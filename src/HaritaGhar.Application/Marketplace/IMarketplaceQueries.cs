using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Marketplace;

namespace HaritaGhar.Application.Marketplace;

public sealed record PlantFilter(
    string? Search,
    PlantCategory? Category,
    Guid? CityId,
    Guid? SellerId,
    long? MinPriceInPaise,
    long? MaxPriceInPaise,
    bool InStockOnly,
    GeoCoordinate? DeliverTo,
    PlantSortOrder Sort,
    int Page,
    int PageSize);

public interface IPlantQueries
{
    Task<PagedResponse<PlantSummaryResponse>> BrowseAsync(PlantFilter filter, CancellationToken cancellationToken = default);

    Task<PlantDetailsResponse?> GetPublishedAsync(Guid plantId, CancellationToken cancellationToken = default);

    Task<PagedResponse<PlantListing>> ListForSellerAsync(
        Guid partnerId, PlantListingStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
}

public interface IOrderQueries
{
    Task<PagedResponse<OrderSummaryResponse>> ListForCustomerAsync(
        Guid customerId, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<PagedResponse<OrderSummaryResponse>> ListForSellerAsync(
        Guid partnerId, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<bool> HasUnpaidOrderAsync(Guid customerId, Guid partnerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListPaymentOverdueAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default);
}
