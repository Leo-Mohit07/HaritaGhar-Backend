using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.MasterData;
using HaritaGhar.Domain.Taxes;

namespace HaritaGhar.Domain.Marketplace;

// One plant a partner sells, together with how many are left. Stock lives on the listing rather than
// in a separate inventory module because a nursery thinks of them as one thing, and because reserving
// stock and checking that the plant is still on sale must happen in the same step.
public sealed class PlantListing : AggregateRoot
{
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 3000;
    public const int MaxPhotos = 8;
    public const int MaxStock = 100_000;

    // One rupee is the smallest amount Razorpay can collect; the upper limit (10 lakh rupees) exists to
    // catch a price typed with extra zeroes.
    public const long MinPriceInPaise = 100;
    public const long MaxPriceInPaise = 100_000_000;

    private string[] _photoUrls = [];

    private PlantListing(Guid id, Guid partnerId, int stockQuantity, DateTime nowUtc)
        : base(id)
    {
        PartnerId = partnerId;
        StockQuantity = stockQuantity;
        Status = PlantListingStatus.Draft;
        CreatedAtUtc = nowUtc;
    }

    private PlantListing()
    {
    }

    public Guid PartnerId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? ScientificName { get; private set; }

    public string Description { get; private set; } = string.Empty;

    // The code of an entry in the plant categories list.
    public string CategoryCode { get; private set; } = string.Empty;

    public SunlightNeed Sunlight { get; private set; }

    public WateringNeed Watering { get; private set; }

    // What the customer pays for one plant, with any GST already included.
    public Money Price { get; private set; } = null!;

    // Null means the seller charges no GST on this plant.
    public Guid? TaxRuleId { get; private set; }

    public int StockQuantity { get; private set; }

    public PlantListingStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public IReadOnlyList<string> PhotoUrls => _photoUrls;

    public static Result<PlantListing> Create(Guid partnerId, PlantDetails details, int stockQuantity, DateTime nowUtc)
    {
        if (stockQuantity is < 0 or > MaxStock)
        {
            return PlantErrors.InvalidStock;
        }

        var listing = new PlantListing(Guid.CreateVersion7(), partnerId, stockQuantity, nowUtc);
        var applied = listing.Update(details, nowUtc);
        return applied.IsFailure ? applied.Error : listing;
    }

    // Editing a published plant is allowed and takes effect at once. Orders keep their own copy of the
    // name, price and tax, so nothing already bought changes.
    public Result Update(PlantDetails details, DateTime nowUtc)
    {
        if (Status == PlantListingStatus.Archived)
        {
            return PlantErrors.Archived;
        }

        if (details.Price.AmountInPaise is < MinPriceInPaise or > MaxPriceInPaise)
        {
            return PlantErrors.InvalidPrice;
        }

        if (details.PhotoUrls.Count > MaxPhotos)
        {
            return PlantErrors.TooManyPhotos;
        }

        if (Status == PlantListingStatus.Published && details.PhotoUrls.Count == 0)
        {
            return PlantErrors.PhotoRequired;
        }

        if (details.TaxRule is { } taxRule && !CanUse(taxRule))
        {
            return PlantErrors.UnusableTaxRule;
        }

        // A category the admins have hidden may stay on the plants that already use it, otherwise hiding one
        // would stop those sellers from correcting so much as a price.
        if (!details.Category.IsActive && details.Category.Code != CategoryCode)
        {
            return PlantErrors.CategoryHidden;
        }

        Name = details.Name.Trim();
        ScientificName = string.IsNullOrWhiteSpace(details.ScientificName) ? null : details.ScientificName.Trim();
        Description = details.Description.Trim();
        CategoryCode = details.Category.Code;
        Sunlight = details.Sunlight;
        Watering = details.Watering;
        Price = details.Price;
        TaxRuleId = details.TaxRule?.Id;
        _photoUrls = [.. details.PhotoUrls];
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    // The seller sends the stock they were looking at along with the new figure. Without that check, an
    // order arriving while they type would be silently overwritten and the same plants sold twice.
    public Result SetStock(int quantity, int expectedCurrentQuantity, DateTime nowUtc)
    {
        if (Status == PlantListingStatus.Archived)
        {
            return PlantErrors.Archived;
        }

        if (quantity is < 0 or > MaxStock)
        {
            return PlantErrors.InvalidStock;
        }

        if (StockQuantity != expectedCurrentQuantity)
        {
            return PlantErrors.StockChanged;
        }

        StockQuantity = quantity;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    public Result Publish(DateTime nowUtc)
    {
        if (Status == PlantListingStatus.Archived)
        {
            return PlantErrors.Archived;
        }

        if (Status == PlantListingStatus.Published)
        {
            return Result.Success();
        }

        if (_photoUrls.Length == 0)
        {
            return PlantErrors.PhotoRequired;
        }

        Status = PlantListingStatus.Published;
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new PlantListingPublishedDomainEvent(Id, PartnerId));
        return Result.Success();
    }

    public Result Unpublish(DateTime nowUtc)
    {
        if (Status == PlantListingStatus.Archived)
        {
            return PlantErrors.Archived;
        }

        Status = PlantListingStatus.Draft;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    public void Archive(DateTime nowUtc)
    {
        Status = PlantListingStatus.Archived;
        UpdatedAtUtc = nowUtc;
    }

    // Takes plants out of stock the moment an order is placed, before payment, so two customers cannot
    // both pay for the last one.
    public Result Reserve(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        if (Status != PlantListingStatus.Published)
        {
            return PlantErrors.NotAvailable(Name);
        }

        if (quantity > StockQuantity)
        {
            return PlantErrors.InsufficientStock(Name, StockQuantity);
        }

        StockQuantity -= quantity;
        return Result.Success();
    }

    // Works for unpublished and archived plants too: the seller still physically has them.
    public void Release(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        StockQuantity += quantity;
    }

    // Tax must be included in the price, otherwise the amount at checkout would be higher than the price
    // the customer saw while browsing.
    public static bool CanUse(TaxRule taxRule) =>
        taxRule is { IsActive: true, AppliesTo: TaxAppliesTo.Goods, Treatment: TaxTreatment.Inclusive };
}

public sealed record PlantDetails(
    string Name,
    string? ScientificName,
    string Description,
    PlantCategory Category,
    SunlightNeed Sunlight,
    WateringNeed Watering,
    Money Price,
    TaxRule? TaxRule,
    IReadOnlyList<string> PhotoUrls);
