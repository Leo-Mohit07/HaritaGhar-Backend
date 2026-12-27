using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Marketplace;

// PriceInPaise is always the full price for one plant, GST included, so it never grows at checkout.
// DistanceKm is only filled in when the request carried a location.
public sealed record PlantSummaryResponse(
    Guid Id,
    string Name,
    string? ScientificName,
    string Category,
    long PriceInPaise,
    string? PhotoUrl,
    bool InStock,
    Guid SellerId,
    string SellerName,
    string? SellerCity,
    double? DistanceKm);

public sealed record PlantDetailsResponse(
    Guid Id,
    string Name,
    string? ScientificName,
    string Description,
    string Category,
    string Sunlight,
    string Watering,
    long PriceInPaise,
    IReadOnlyList<string> PhotoUrls,
    int StockQuantity,
    Guid SellerId,
    string SellerName,
    string? SellerCity,
    decimal SellerServiceRadiusKm);

// What a seller sees for their own listing. IsVisibleToCustomers answers "I published it, why can
// nobody see it?", which is usually because the seller is not accepting work.
public sealed record MyPlantResponse(
    Guid Id,
    string Name,
    string? ScientificName,
    string Description,
    string Category,
    string Sunlight,
    string Watering,
    long PriceInPaise,
    Guid? TaxRuleId,
    IReadOnlyList<string> PhotoUrls,
    int StockQuantity,
    string Status,
    bool IsVisibleToCustomers,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static MyPlantResponse From(PlantListing plant, Partner seller) => new(
        plant.Id,
        plant.Name,
        plant.ScientificName,
        plant.Description,
        plant.Category.ToString(),
        plant.Sunlight.ToString(),
        plant.Watering.ToString(),
        plant.Price.AmountInPaise,
        plant.TaxRuleId,
        plant.PhotoUrls,
        plant.StockQuantity,
        plant.Status.ToString(),
        plant.Status == PlantListingStatus.Published && seller.IsTakingPlantOrders,
        plant.CreatedAtUtc,
        plant.UpdatedAtUtc);
}
