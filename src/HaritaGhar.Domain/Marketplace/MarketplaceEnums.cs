namespace HaritaGhar.Domain.Marketplace;

public enum SunlightNeed
{
    FullSun = 1,
    PartialShade = 2,
    Shade = 3
}

public enum WateringNeed
{
    Daily = 1,
    EveryFewDays = 2,
    Weekly = 3,
    Rarely = 4
}

// Archived is final. Listings are never deleted because past orders still point at them.
public enum PlantListingStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3
}

// Fulfilment states (accepted, dispatched, delivered) will follow Confirmed once payments exist.
public enum OrderStatus
{
    AwaitingPayment = 1,
    Confirmed = 2,
    Cancelled = 3,
    Expired = 4
}

public enum PlantSortOrder
{
    Newest = 1,
    PriceLowToHigh = 2,
    PriceHighToLow = 3,
    Nearest = 4
}
