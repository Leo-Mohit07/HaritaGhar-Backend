using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Locations;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Taxes;

namespace HaritaGhar.Domain.UnitTests;

public sealed class MarketplaceTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc);
    private static readonly GeoCoordinate Pune = GeoCoordinate.Create(18.520430m, 73.856744m).Value;
    private static readonly GeoCoordinate Mumbai = GeoCoordinate.Create(19.076090m, 72.877426m).Value;

    private readonly Partner _seller = Seller();
    private readonly Customer _customer = Customer.Create(Guid.NewGuid(), PhoneNumber.Create("+919876543210").Value, "Asha Patil", Now);

    private static Partner Seller(bool acceptingWork = true)
    {
        const PartnerCapabilities capabilities = PartnerCapabilities.PlantSeller;
        var seller = Partner.Register(Guid.NewGuid(), PhoneNumber.Create("+918888877777").Value, "Ravi More", capabilities, Now).Value;
        foreach (var type in KycPolicy.StandardDocuments)
        {
            var document = seller.SubmitDocument(type, "image/jpeg", 1_000, Now).Value;
            seller.ApproveDocument(document.Id, Guid.NewGuid(), Now);
        }

        seller.UpdateProfile("Ravi More", "More Nursery", null, null, null, capabilities, Pune, 20m, Guid.NewGuid(), Now);
        seller.Activate(Guid.NewGuid(), KycPolicy.Standard, Now);
        seller.SetAcceptingWork(acceptingWork, Now);
        return seller;
    }

    private static TaxRule Gst(TaxTreatment treatment = TaxTreatment.Inclusive) =>
        TaxRule.Create("GST 5", "0602", 500, treatment, TaxAppliesTo.Goods, Now).Value;

    private static PlantDetails Details(long priceInPaise = 10_500, TaxRule? taxRule = null, bool withPhoto = true) => new(
        "Tulsi", "Ocimum tenuiflorum", "Holy basil in a 4 inch pot.", TestCategories.Create("Medicinal"), SunlightNeed.FullSun, WateringNeed.Daily,
        Money.Create(priceInPaise).Value, taxRule, withPhoto ? ["https://files.example.com/tulsi.jpg"] : []);

    private PlantListing Plant(int stock = 10, long priceInPaise = 10_500, TaxRule? taxRule = null, Guid? partnerId = null)
    {
        var plant = PlantListing.Create(partnerId ?? _seller.Id, Details(priceInPaise, taxRule), stock, Now).Value;
        plant.Publish(Now).IsSuccess.ShouldBeTrue();
        return plant;
    }

    private Result<Order> Place(IReadOnlyCollection<OrderLine> lines, Partner? seller = null, GeoCoordinate? destination = null, bool isInterState = false)
    {
        var address = _customer.AddAddress(
            new AddressDetails("Home", AddressType.Home, "12 MG Road", null, null, "Pune", Guid.NewGuid(), "411001", destination ?? Pune), false, Now).Value;
        return Order.Place(Guid.NewGuid(), _customer, seller ?? _seller, address, isInterState, lines, Now);
    }

    [Fact]
    public void Plant_needs_a_photo_before_it_can_be_published()
    {
        var plant = PlantListing.Create(_seller.Id, Details(withPhoto: false), 5, Now).Value;

        plant.Publish(Now).Error.ShouldBe(PlantErrors.PhotoRequired);
        plant.Status.ShouldBe(PlantListingStatus.Draft);
    }

    [Fact]
    public void Tax_that_would_be_added_on_top_of_the_price_is_refused() =>
        PlantListing.Create(_seller.Id, Details(taxRule: Gst(TaxTreatment.Exclusive)), 5, Now).Error.ShouldBe(PlantErrors.UnusableTaxRule);

    [Fact]
    public void Stock_edit_is_refused_when_an_order_changed_it_first()
    {
        var plant = Plant(stock: 10);
        plant.Reserve(2);

        plant.SetStock(10, expectedCurrentQuantity: 10, Now).Error.ShouldBe(PlantErrors.StockChanged);
        plant.StockQuantity.ShouldBe(8);
    }

    [Fact]
    public void Unverified_seller_can_draft_but_not_publish()
    {
        var seller = Partner.Register(Guid.NewGuid(), PhoneNumber.Create("+918888877777").Value, "Ravi", PartnerCapabilities.PlantSeller, Now).Value;

        seller.EnsureCanListPlants().IsSuccess.ShouldBeTrue();
        seller.EnsureCanPublishPlants().Error.ShouldBe(PartnerErrors.NotVerified);
    }

    [Fact]
    public void Seller_cannot_order_from_their_own_shop()
    {
        var plant = Plant(stock: 10);
        var sellerAsCustomer = Customer.Create(_seller.UserId, _seller.PhoneNumber, "Ravi More", Now);
        var address = sellerAsCustomer.AddAddress(
            new AddressDetails("Home", AddressType.Home, "12 MG Road", null, null, "Pune", Guid.NewGuid(), "411001", Pune), false, Now).Value;

        Order.Place(Guid.NewGuid(), sellerAsCustomer, _seller, address, false, [new OrderLine(plant, null, 1)], Now).Error.ShouldBe(OrderErrors.OwnShop);
        plant.StockQuantity.ShouldBe(10);
    }

    [Fact]
    public void Placing_an_order_reserves_stock_and_waits_for_payment()
    {
        var plant = Plant(stock: 10, taxRule: null);

        var order = Place([new OrderLine(plant, null, 3)]).Value;

        order.Status.ShouldBe(OrderStatus.AwaitingPayment);
        order.PaymentDueAtUtc.ShouldBe(Now + Order.PaymentWindow);
        order.Total.AmountInPaise.ShouldBe(31_500);
        order.TotalTax.IsZero.ShouldBeTrue();
        plant.StockQuantity.ShouldBe(7);
        order.DomainEvents.OfType<OrderPlacedDomainEvent>().ShouldHaveSingleItem().TotalInPaise.ShouldBe(31_500);
    }

    [Theory]
    [InlineData(false, 500, 500, 0)]
    [InlineData(true, 0, 0, 1_000)]
    public void Gst_is_taken_out_of_the_price_and_split_by_state(bool isInterState, long cgst, long sgst, long igst)
    {
        var gst = Gst();
        var order = Place([new OrderLine(Plant(taxRule: gst), gst, 2)], isInterState: isInterState).Value;

        var item = order.Items.ShouldHaveSingleItem();
        order.Total.AmountInPaise.ShouldBe(21_000);
        item.TaxableValue.AmountInPaise.ShouldBe(20_000);
        item.Cgst.AmountInPaise.ShouldBe(cgst);
        item.Sgst.AmountInPaise.ShouldBe(sgst);
        item.Igst.AmountInPaise.ShouldBe(igst);
        order.TotalTax.AmountInPaise.ShouldBe(1_000);
    }

    [Fact]
    public void Order_keeps_the_price_it_was_placed_at()
    {
        var plant = Plant(priceInPaise: 10_500);
        var order = Place([new OrderLine(plant, null, 1)]).Value;

        plant.Update(Details(priceInPaise: 99_900), Now);

        order.Total.AmountInPaise.ShouldBe(10_500);
    }

    [Fact]
    public void One_short_plant_fails_the_order_without_reserving_the_others()
    {
        var plenty = Plant(stock: 10);
        var scarce = Plant(stock: 1);

        Place([new OrderLine(plenty, null, 2), new OrderLine(scarce, null, 2)]).Error.Code.ShouldBe("Plant.InsufficientStock");

        plenty.StockQuantity.ShouldBe(10);
        scarce.StockQuantity.ShouldBe(1);
    }

    [Fact]
    public void Plants_from_two_sellers_cannot_share_an_order() =>
        Place([new OrderLine(Plant(), null, 1), new OrderLine(Plant(partnerId: Guid.NewGuid()), null, 1)]).Error
            .ShouldBe(OrderErrors.MultipleSellers);

    [Fact]
    public void Address_beyond_the_service_radius_is_refused() =>
        Place([new OrderLine(Plant(), null, 1)], destination: Mumbai).Error.ShouldBe(OrderErrors.OutsideDeliveryArea);

    [Fact]
    public void Seller_who_paused_work_cannot_be_ordered_from()
    {
        var paused = Seller(acceptingWork: false);

        Place([new OrderLine(Plant(partnerId: paused.Id), null, 1)], seller: paused).Error.ShouldBe(OrderErrors.SellerUnavailable);
    }

    [Fact]
    public void Plant_whose_gst_rule_was_switched_off_cannot_be_ordered()
    {
        var gst = Gst();
        var plant = Plant(taxRule: gst);
        gst.SetActive(false, Now);

        Place([new OrderLine(plant, gst, 1)]).Error.Code.ShouldBe("Plant.NotAvailable");
    }

    [Fact]
    public void City_far_from_the_pin_is_recognised_as_a_mistake()
    {
        City.Create(Guid.NewGuid(), null, "Pune", Pune).CouldContain(Pune).ShouldBeTrue();
        City.Create(Guid.NewGuid(), null, "Mumbai", Mumbai).CouldContain(Pune).ShouldBeFalse();
        City.Create(Guid.NewGuid(), null, "No centre", null).CouldContain(Pune).ShouldBeTrue();
    }

    [Fact]
    public void Repeated_payment_confirmation_is_harmless()
    {
        var order = Place([new OrderLine(Plant(), null, 1)]).Value;

        order.ConfirmPayment(Now).IsSuccess.ShouldBeTrue();
        order.ConfirmPayment(Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();

        order.ConfirmedAtUtc.ShouldBe(Now);
        order.DomainEvents.OfType<OrderConfirmedDomainEvent>().ShouldHaveSingleItem();
        order.Cancel(Now).Error.ShouldBe(OrderErrors.NotAwaitingPayment);
    }

    [Fact]
    public void Order_expires_only_after_the_payment_window_and_then_refuses_payment()
    {
        var order = Place([new OrderLine(Plant(), null, 1)]).Value;

        order.Expire(Now.AddMinutes(29)).Error.ShouldBe(OrderErrors.PaymentWindowOpen);
        order.Expire(Now + Order.PaymentWindow).IsSuccess.ShouldBeTrue();
        order.ConfirmPayment(Now.AddHours(1)).Error.ShouldBe(OrderErrors.NotAwaitingPayment);
    }
}
