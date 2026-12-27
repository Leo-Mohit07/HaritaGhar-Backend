using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Taxes;

namespace HaritaGhar.Domain.Marketplace;

// A copy of what was bought, at the price and tax that applied then. The listing can change or be
// removed afterwards, but an order and its invoice must keep saying the same thing.
public sealed class OrderItem : Entity
{
    internal OrderItem(Guid orderId, PlantListing plant, TaxRule? taxRule, int quantity, bool isInterState)
        : base(Guid.CreateVersion7())
    {
        OrderId = orderId;
        PlantId = plant.Id;
        PlantName = plant.Name;
        PhotoUrl = plant.PhotoUrls.FirstOrDefault();
        UnitPrice = plant.Price;
        Quantity = quantity;
        LineTotal = plant.Price.Multiply(quantity);

        var tax = taxRule?.Calculate(LineTotal, isInterState);
        var zero = Money.Zero(LineTotal.Currency);
        HsnCode = taxRule?.HsnOrSacCode;
        TaxRateBasisPoints = tax?.RateBasisPoints ?? 0;
        TaxableValue = tax?.TaxableValue ?? LineTotal;
        Cgst = tax?.Cgst ?? zero;
        Sgst = tax?.Sgst ?? zero;
        Igst = tax?.Igst ?? zero;
    }

    private OrderItem()
    {
    }

    public Guid OrderId { get; private set; }

    public Guid PlantId { get; private set; }

    public string PlantName { get; private set; } = string.Empty;

    public string? PhotoUrl { get; private set; }

    public Money UnitPrice { get; private set; } = null!;

    public int Quantity { get; private set; }

    public Money LineTotal { get; private set; } = null!;

    public string? HsnCode { get; private set; }

    public int TaxRateBasisPoints { get; private set; }

    public Money TaxableValue { get; private set; } = null!;

    public Money Cgst { get; private set; } = null!;

    public Money Sgst { get; private set; } = null!;

    public Money Igst { get; private set; } = null!;

    public Money TotalTax => Cgst + Sgst + Igst;
}
