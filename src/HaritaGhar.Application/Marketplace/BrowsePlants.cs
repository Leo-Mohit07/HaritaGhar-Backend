using FluentValidation;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.MasterData;

namespace HaritaGhar.Application.Marketplace;

// With a latitude and longitude the list only contains plants whose seller delivers to that point.
public sealed record BrowsePlantsQuery(
    string? Search,
    string? Category,
    Guid? CityId,
    Guid? SellerId,
    long? MinPriceInPaise,
    long? MaxPriceInPaise,
    bool InStockOnly,
    decimal? Latitude,
    decimal? Longitude,
    PlantSortOrder Sort,
    int Page,
    int PageSize) : IQuery<PagedResponse<PlantSummaryResponse>>;

public sealed record GetPlantQuery(Guid PlantId) : IQuery<PlantDetailsResponse>;

internal sealed class BrowsePlantsQueryValidator : AbstractValidator<BrowsePlantsQuery>
{
    public BrowsePlantsQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(100);
        RuleFor(query => query.Category).MaximumLength(MasterItem.CodeMaxLength);
        RuleFor(query => query.MinPriceInPaise).GreaterThanOrEqualTo(0);
        RuleFor(query => query.MaxPriceInPaise).GreaterThanOrEqualTo(query => query.MinPriceInPaise ?? 0);
        RuleFor(query => query.Latitude).InclusiveBetween(-90m, 90m);
        RuleFor(query => query.Longitude).InclusiveBetween(-180m, 180m);
        RuleFor(query => query)
            .Must(query => query.Latitude.HasValue == query.Longitude.HasValue)
            .WithName("Location").WithMessage("Provide both latitude and longitude, or neither.");
        RuleFor(query => query.Sort).IsInEnum();
        RuleFor(query => query.Sort).NotEqual(PlantSortOrder.Nearest)
            .When(query => query.Latitude is null).WithMessage("Sorting by nearest needs a latitude and longitude.");
        RuleFor(query => query.Page).InclusiveBetween(1, MarketplaceRules.MaxPage);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MarketplaceRules.MaxPageSize);
    }
}

internal sealed class BrowsePlantsHandlers(IPlantQueries plantQueries, IMasterItemRepository masterItemRepository)
    : IQueryHandler<BrowsePlantsQuery, PagedResponse<PlantSummaryResponse>>,
      IQueryHandler<GetPlantQuery, PlantDetailsResponse>
{
    public async Task<Result<PagedResponse<PlantSummaryResponse>>> Handle(BrowsePlantsQuery query, CancellationToken cancellationToken)
    {
        // Resolved to the stored spelling first, so "indoor" works and a typo is reported instead of
        // looking like an empty shop.
        MasterItem? category = null;
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            category = await masterItemRepository.GetAsync(MasterList.PlantCategories, query.Category, cancellationToken);
            if (category is null)
            {
                return PlantErrors.CategoryNotFound;
            }
        }

        var deliverTo = query.Latitude is { } latitude && query.Longitude is { } longitude
            ? GeoCoordinate.Create(latitude, longitude).Value
            : null;

        return await plantQueries.BrowseAsync(
            new PlantFilter(
                string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
                category?.Code,
                query.CityId,
                query.SellerId,
                query.MinPriceInPaise,
                query.MaxPriceInPaise,
                query.InStockOnly,
                deliverTo,
                query.Sort,
                query.Page,
                query.PageSize),
            cancellationToken);
    }

    public async Task<Result<PlantDetailsResponse>> Handle(GetPlantQuery query, CancellationToken cancellationToken)
    {
        var plant = await plantQueries.GetPublishedAsync(query.PlantId, cancellationToken);
        return plant is null ? PlantErrors.NotFound : plant;
    }
}
