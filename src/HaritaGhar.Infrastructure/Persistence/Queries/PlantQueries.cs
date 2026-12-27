using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Marketplace;
using HaritaGhar.Domain.Locations;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Queries;

internal sealed class PlantQueries(ApplicationDbContext dbContext) : IPlantQueries
{
    private const double EarthRadiusKm = 6371.0088;

    // Partner.IsTakingPlantOrders in SQL form, plus the login and city checks PlaceOrder makes, so that
    // whatever a customer can find they can also order. Change them together.
    private IQueryable<Partner> OpenSellers => dbContext.Set<Partner>().AsNoTracking().Where(seller =>
        seller.Status == PartnerStatus.Active
        && seller.IsAcceptingWork
        && (seller.Capabilities & PartnerCapabilities.PlantSeller) == PartnerCapabilities.PlantSeller
        && seller.BaseLocation != null
        && seller.ServiceRadiusKm != null
        && dbContext.Set<User>().Any(user => user.Id == seller.UserId && user.Status == UserStatus.Active)
        && dbContext.Set<City>().Any(city => city.Id == seller.CityId && city.IsActive
            && dbContext.Set<State>().Any(state => state.Id == city.StateId && state.IsActive)));

    private IQueryable<PlantListing> PublishedPlants =>
        dbContext.Set<PlantListing>().AsNoTracking().Where(plant => plant.Status == PlantListingStatus.Published);

    public async Task<PagedResponse<PlantSummaryResponse>> BrowseAsync(PlantFilter filter, CancellationToken cancellationToken = default)
    {
        var plants = PublishedPlants;
        var sellers = OpenSellers;

        if (filter.Search is not null)
        {
            var pattern = $"%{EscapeLike(filter.Search)}%";
            plants = plants.Where(plant =>
                EF.Functions.ILike(plant.Name, pattern, "\\")
                || (plant.ScientificName != null && EF.Functions.ILike(plant.ScientificName, pattern, "\\")));
        }

        if (filter.Category is { } category)
        {
            plants = plants.Where(plant => plant.Category == category);
        }

        if (filter.MinPriceInPaise is { } minPrice)
        {
            plants = plants.Where(plant => plant.Price.AmountInPaise >= minPrice);
        }

        if (filter.MaxPriceInPaise is { } maxPrice)
        {
            plants = plants.Where(plant => plant.Price.AmountInPaise <= maxPrice);
        }

        if (filter.InStockOnly)
        {
            plants = plants.Where(plant => plant.StockQuantity > 0);
        }

        if (filter.SellerId is { } sellerId)
        {
            sellers = sellers.Where(seller => seller.Id == sellerId);
        }

        if (filter.CityId is { } cityId)
        {
            sellers = sellers.Where(seller => seller.CityId == cityId);
        }

        // Same haversine formula as GeoCoordinate.DistanceInKilometresTo, run by PostgreSQL so filtering,
        // sorting and paging stay in one query. Math.Min guards Asin against a rounding result just above 1.
        var hasLocation = filter.DeliverTo is not null;
        var latitude = double.DegreesToRadians((double)(filter.DeliverTo?.Latitude ?? 0m));
        var longitude = double.DegreesToRadians((double)(filter.DeliverTo?.Longitude ?? 0m));

        var rows =
            from plant in plants
            join seller in sellers on plant.PartnerId equals seller.Id
            join city in dbContext.Set<City>() on seller.CityId equals city.Id
            select new
            {
                plant.Id,
                plant.Name,
                plant.ScientificName,
                plant.Category,
                PriceInPaise = plant.Price.AmountInPaise,
                Photos = EF.Property<string[]>(plant, "_photoUrls"),
                plant.StockQuantity,
                plant.CreatedAtUtc,
                SellerId = seller.Id,
                seller.FullName,
                seller.BusinessName,
                CityName = city.Name,
                RadiusKm = (double)seller.ServiceRadiusKm!.Value,
                DistanceKm = hasLocation
                    ? EarthRadiusKm * 2 * Math.Asin(Math.Min(1.0, Math.Sqrt(
                        Math.Pow(Math.Sin((double.DegreesToRadians((double)seller.BaseLocation!.Latitude) - latitude) / 2), 2)
                        + Math.Cos(latitude) * Math.Cos(double.DegreesToRadians((double)seller.BaseLocation!.Latitude))
                        * Math.Pow(Math.Sin((double.DegreesToRadians((double)seller.BaseLocation!.Longitude) - longitude) / 2), 2))))
                    : (double?)null
            };

        if (hasLocation)
        {
            rows = rows.Where(row => row.DistanceKm <= row.RadiusKm);
        }

        var totalCount = await rows.CountAsync(cancellationToken);

        // Id breaks ties, otherwise plants with the same price could repeat or go missing between pages.
        var sorted = filter.Sort switch
        {
            PlantSortOrder.PriceLowToHigh => rows.OrderBy(row => row.PriceInPaise).ThenBy(row => row.Id),
            PlantSortOrder.PriceHighToLow => rows.OrderByDescending(row => row.PriceInPaise).ThenBy(row => row.Id),
            PlantSortOrder.Nearest => rows.OrderBy(row => row.DistanceKm).ThenBy(row => row.Id),
            _ => rows.OrderByDescending(row => row.CreatedAtUtc).ThenBy(row => row.Id)
        };

        var page = await sorted
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        List<PlantSummaryResponse> items = [.. page.Select(row => new PlantSummaryResponse(
            row.Id,
            row.Name,
            row.ScientificName,
            row.Category.ToString(),
            row.PriceInPaise,
            row.Photos.FirstOrDefault(),
            row.StockQuantity > 0,
            row.SellerId,
            DisplayName(row.BusinessName, row.FullName),
            row.CityName,
            row.DistanceKm is { } distance ? Math.Round(distance, 1) : null))];

        return new PagedResponse<PlantSummaryResponse>(items, filter.Page, filter.PageSize, totalCount);
    }

    public async Task<PlantDetailsResponse?> GetPublishedAsync(Guid plantId, CancellationToken cancellationToken = default)
    {
        var row = await (
            from plant in PublishedPlants
            where plant.Id == plantId
            join seller in OpenSellers on plant.PartnerId equals seller.Id
            join city in dbContext.Set<City>() on seller.CityId equals city.Id
            select new { Plant = plant, Seller = seller, CityName = city.Name })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new PlantDetailsResponse(
                row.Plant.Id,
                row.Plant.Name,
                row.Plant.ScientificName,
                row.Plant.Description,
                row.Plant.Category.ToString(),
                row.Plant.Sunlight.ToString(),
                row.Plant.Watering.ToString(),
                row.Plant.Price.AmountInPaise,
                row.Plant.PhotoUrls,
                row.Plant.StockQuantity,
                row.Seller.Id,
                row.Seller.DisplayName,
                row.CityName,
                row.Seller.ServiceRadiusKm!.Value);
    }

    public async Task<PagedResponse<PlantListing>> ListForSellerAsync(
        Guid partnerId, PlantListingStatus? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Set<PlantListing>().AsNoTracking().Where(plant => plant.PartnerId == partnerId);

        // Archived plants only show up when asked for; to the seller they are deleted.
        query = status is null
            ? query.Where(plant => plant.Status != PlantListingStatus.Archived)
            : query.Where(plant => plant.Status == status);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(plant => plant.CreatedAtUtc).ThenBy(plant => plant.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<PlantListing>(items, page, pageSize, totalCount);
    }

    private static string DisplayName(string? businessName, string fullName) =>
        string.IsNullOrWhiteSpace(businessName) ? fullName : businessName;

    // Without this, searching for "100%" would match everything.
    private static string EscapeLike(string text) => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
