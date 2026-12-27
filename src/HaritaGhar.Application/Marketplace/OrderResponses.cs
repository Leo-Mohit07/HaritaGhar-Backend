using HaritaGhar.Domain.Marketplace;

namespace HaritaGhar.Application.Marketplace;

public sealed record OrderSummaryResponse(
    Guid Id,
    string OrderNumber,
    string Status,
    string SellerName,
    string CustomerName,
    int ItemCount,
    long TotalInPaise,
    DateTime PlacedAtUtc,
    DateTime PaymentDueAtUtc);

public sealed record OrderItemResponse(
    Guid PlantId,
    string PlantName,
    string? PhotoUrl,
    long UnitPriceInPaise,
    int Quantity,
    long LineTotalInPaise,
    string? HsnCode,
    decimal TaxRatePercent,
    long TaxableValueInPaise,
    long CgstInPaise,
    long SgstInPaise,
    long IgstInPaise);

public sealed record DeliveryAddressResponse(
    string Line1,
    string? Line2,
    string? Landmark,
    string City,
    string PostalCode,
    decimal Latitude,
    decimal Longitude);

public sealed record OrderResponse(
    Guid Id,
    string OrderNumber,
    string Status,
    Guid SellerId,
    string SellerName,
    string CustomerName,
    string? CustomerPhone,
    DeliveryAddressResponse? DeliveryAddress,
    IReadOnlyList<OrderItemResponse> Items,
    long TotalInPaise,
    long TotalTaxInPaise,
    DateTime PlacedAtUtc,
    DateTime PaymentDueAtUtc,
    DateTime? ConfirmedAtUtc)
{
    public static OrderResponse ForCustomer(Order order) => From(order, showContact: true);

    // The seller has no reason to know where a customer lives until the order is paid. Otherwise anyone
    // with a shop could collect phone numbers and addresses from abandoned checkouts.
    public static OrderResponse ForSeller(Order order) => From(order, showContact: order.ConfirmedAtUtc is not null);

    private static OrderResponse From(Order order, bool showContact) => new(
        order.Id,
        order.OrderNumber,
        order.Status.ToString(),
        order.PartnerId,
        order.SellerName,
        order.CustomerName,
        showContact ? order.CustomerPhone.Value : null,
        showContact
            ? new DeliveryAddressResponse(
                order.DeliveryAddress.Line1,
                order.DeliveryAddress.Line2,
                order.DeliveryAddress.Landmark,
                order.DeliveryAddress.City,
                order.DeliveryAddress.PostalCode,
                order.DeliveryAddress.Latitude,
                order.DeliveryAddress.Longitude)
            : null,
        [.. order.Items.OrderBy(item => item.Id).Select(item => new OrderItemResponse(
            item.PlantId,
            item.PlantName,
            item.PhotoUrl,
            item.UnitPrice.AmountInPaise,
            item.Quantity,
            item.LineTotal.AmountInPaise,
            item.HsnCode,
            item.TaxRateBasisPoints / 100m,
            item.TaxableValue.AmountInPaise,
            item.Cgst.AmountInPaise,
            item.Sgst.AmountInPaise,
            item.Igst.AmountInPaise))],
        order.Total.AmountInPaise,
        order.TotalTax.AmountInPaise,
        order.PlacedAtUtc,
        order.PaymentDueAtUtc,
        order.ConfirmedAtUtc);
}
