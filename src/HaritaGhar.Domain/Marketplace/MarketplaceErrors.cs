using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Marketplace;

public static class PlantErrors
{
    public static readonly Error NotFound = Error.NotFound("Plant.NotFound", "Plant not found.");

    public static readonly Error Archived = Error.Conflict("Plant.Archived", "This plant has been removed and can no longer be changed.");

    public static readonly Error PhotoRequired = Error.Conflict("Plant.PhotoRequired", "Add at least one photo before publishing.");

    public static readonly Error InvalidPrice = Error.Validation(
        "Plant.InvalidPrice",
        $"Price must be between {PlantListing.MinPriceInPaise} and {PlantListing.MaxPriceInPaise} paise.");

    public static readonly Error InvalidStock = Error.Validation(
        "Plant.InvalidStock", $"Stock must be between 0 and {PlantListing.MaxStock}.");

    public static readonly Error TooManyPhotos = Error.Validation(
        "Plant.TooManyPhotos", $"At most {PlantListing.MaxPhotos} photos are allowed.");

    public static readonly Error StockChanged = Error.Conflict(
        "Plant.StockChanged", "Stock changed since you last loaded it, most likely because of a new order. Reload and try again.");

    public static readonly Error UnusableTaxRule = Error.Conflict(
        "Plant.UnusableTaxRule", "Choose an active GST rule for goods whose tax is included in the price.");

    public static readonly Error CategoryNotFound = Error.Validation("Plant.CategoryNotFound", "Choose a category from the list.");

    public static readonly Error CategoryHidden = Error.Conflict("Plant.CategoryHidden", "This category is no longer offered. Choose another one.");

    public static Error NotAvailable(string name) => Error.Conflict("Plant.NotAvailable", $"{name} is not available right now.");

    public static Error InsufficientStock(string name, int available) =>
        Error.Conflict("Plant.InsufficientStock", $"Only {available} of {name} left in stock.");
}

public static class OrderErrors
{
    public static readonly Error NotFound = Error.NotFound("Order.NotFound", "Order not found.");

    public static readonly Error Empty = Error.Validation("Order.Empty", "An order needs at least one plant.");

    public static readonly Error InvalidItems = Error.Validation(
        "Order.InvalidItems",
        $"List each plant once, with a quantity from 1 to {Order.MaxQuantityPerItem}, and at most {Order.MaxItems} different plants.");

    public static readonly Error MultipleSellers = Error.Conflict(
        "Order.MultipleSellers", "All plants in one order must come from the same seller. Place a separate order for each seller.");

    public static readonly Error OwnShop = Error.Conflict("Order.OwnShop", "You cannot order from your own shop.");

    public static readonly Error SellerUnavailable = Error.Conflict("Order.SellerUnavailable", "This seller is not taking orders right now.");

    public static readonly Error OutsideDeliveryArea = Error.Conflict("Order.OutsideDeliveryArea", "This seller does not deliver to the chosen address.");

    public static readonly Error AddressCityRequired = Error.Conflict(
        "Order.AddressCityRequired", "Choose a city from the list for this address before ordering.");

    public static readonly Error CityNotServed = Error.Conflict("Order.CityNotServed", "We are not delivering in this city right now.");

    public static readonly Error AddressCityMismatch = Error.Conflict(
        "Order.AddressCityMismatch", "The city chosen for this address does not match its PIN code or its location on the map. Correct the address and try again.");

    public static readonly Error UnpaidOrderExists = Error.Conflict(
        "Order.UnpaidOrderExists", "You already have an unpaid order with this seller. Pay for it or cancel it before placing another.");

    public static readonly Error NotAwaitingPayment = Error.Conflict("Order.NotAwaitingPayment", "This order is no longer waiting for payment.");

    public static readonly Error PaymentWindowOpen = Error.Conflict("Order.PaymentWindowOpen", "This order can still be paid for.");
}
