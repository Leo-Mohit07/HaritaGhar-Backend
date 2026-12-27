using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Payments;

namespace HaritaGhar.Domain.UnitTests;

public sealed class PaymentTests
{
    private const long Total = 21_000;
    private static readonly DateTime Now = new(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc);

    private readonly Order _order = PlacedOrder();
    private readonly Payment _payment;

    public PaymentTests() => _payment = Payment.Start(_order, "order_1", Now);

    private static Order PlacedOrder()
    {
        var pune = GeoCoordinate.Create(18.520430m, 73.856744m).Value;
        const PartnerCapabilities capabilities = PartnerCapabilities.PlantSeller;
        var seller = Partner.Register(Guid.NewGuid(), PhoneNumber.Create("+918888877777").Value, "Ravi More", capabilities, Now).Value;
        foreach (var type in KycPolicy.StandardDocuments)
        {
            seller.ApproveDocument(seller.SubmitDocument(type, "https://files.example.com/doc.jpg", Now).Value.Id, Guid.NewGuid(), Now);
        }

        seller.Activate(Guid.NewGuid(), KycPolicy.Standard, Now);
        seller.UpdateProfile("Ravi More", "More Nursery", null, null, null, capabilities, pune, 20m, Guid.NewGuid(), Now);
        seller.SetAcceptingWork(true, Now);

        var customer = Customer.Create(Guid.NewGuid(), PhoneNumber.Create("+919876543210").Value, "Asha Patil", Now);
        var address = customer.AddAddress(
            new AddressDetails("Home", AddressType.Home, "12 MG Road", null, null, "Pune", Guid.NewGuid(), "411001", pune), false, Now).Value;
        var plant = PlantListing.Create(
            seller.Id,
            new PlantDetails("Tulsi", null, "Holy basil.", TestCategories.Create("Medicinal"), SunlightNeed.FullSun, WateringNeed.Daily,
                Money.Create(Total).Value, null, ["https://files.example.com/tulsi.jpg"]),
            5,
            Now).Value;
        plant.Publish(Now);

        return Order.Place(Guid.NewGuid(), customer, seller, address, false, [new OrderLine(plant, null, 1)], Now).Value;
    }

    private static CapturedPayment Captured(string id = "pay_1", long paise = Total, string currency = "INR") =>
        new(id, Money.Create(paise, currency).Value, "upi");

    private Refund LateRefund()
    {
        _order.Cancel(Now);
        return _payment.Settle(_order, Captured(), Now)!;
    }

    [Fact]
    public void Full_payment_confirms_the_order()
    {
        _payment.Settle(_order, Captured(), Now).ShouldBeNull();

        _order.Status.ShouldBe(OrderStatus.Confirmed);
        _payment.Status.ShouldBe(PaymentStatus.Paid);
        _payment.NextCheckAtUtc.ShouldBeNull();
    }

    [Fact]
    public void Same_payment_reported_twice_changes_nothing()
    {
        _payment.Settle(_order, Captured(), Now);

        _payment.Settle(_order, Captured(), Now.AddMinutes(1)).ShouldBeNull();

        _payment.PaidAtUtc.ShouldBe(Now);
    }

    [Fact]
    public void Second_payment_for_a_paid_order_is_refunded_and_the_order_stays_confirmed()
    {
        _payment.Settle(_order, Captured(), Now);

        var refund = _payment.Settle(_order, Captured("pay_2"), Now).ShouldNotBeNull();

        refund.Reason.ShouldBe(RefundReason.DuplicatePayment);
        refund.ProviderPaymentId.ShouldBe("pay_2");
        _payment.ProviderPaymentId.ShouldBe("pay_1");
        _order.Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public void Payment_after_the_order_expired_is_refunded_in_full()
    {
        _order.Expire(Now + Order.PaymentWindow);

        var refund = _payment.Settle(_order, Captured(), Now.AddHours(1)).ShouldNotBeNull();

        refund.Reason.ShouldBe(RefundReason.OrderClosed);
        refund.Amount.AmountInPaise.ShouldBe(Total);
        _payment.Status.ShouldBe(PaymentStatus.Returned);
        _order.Status.ShouldBe(OrderStatus.Expired);
        refund.DomainEvents.OfType<RefundRequestedDomainEvent>().ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData(Total - 1, "INR")]
    [InlineData(Total, "USD")]
    public void Payment_that_does_not_cover_the_total_never_confirms_the_order(long paise, string currency)
    {
        _payment.Settle(_order, Captured(paise: paise, currency: currency), Now)!.Reason.ShouldBe(RefundReason.AmountMismatch);

        _order.Status.ShouldBe(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public void Provider_fee_added_on_top_of_the_total_is_accepted()
    {
        _payment.Settle(_order, Captured(paise: Total + 496), Now).ShouldBeNull();

        _order.Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public void Paying_cannot_start_once_the_window_has_closed()
    {
        _order.EnsureCanStartPayment(Now.AddMinutes(29)).IsSuccess.ShouldBeTrue();
        _order.EnsureCanStartPayment(Now + Order.PaymentWindow).Error.ShouldBe(PaymentErrors.WindowClosed);
    }

    [Fact]
    public void Unpaid_checkout_is_checked_less_and_less_often_and_then_left_alone()
    {
        List<TimeSpan> waits = [];
        var now = _payment.NextCheckAtUtc!.Value;
        while (_payment.NextCheckAtUtc is not null)
        {
            _payment.RecordNothingPaidYet(now);
            if (_payment.NextCheckAtUtc is { } next)
            {
                waits.Add(next - now);
                now = next;
            }
        }

        waits.ShouldBeInOrder();
        waits[0].ShouldBe(TimeSpan.FromMinutes(5));
        waits[^1].ShouldBe(TimeSpan.FromHours(6));
        now.ShouldBeLessThanOrEqualTo(Now + Payment.CheckPeriod);
    }

    [Fact]
    public void Refund_retry_reuses_its_key_after_a_timeout_but_not_after_a_refusal()
    {
        var refund = LateRefund();
        var key = refund.IdempotencyKey;

        refund.RecordFailure("timeout", refused: false, Now);
        refund.IdempotencyKey.ShouldBe(key);

        refund.RecordFailure("not enough balance", refused: true, Now);
        refund.IdempotencyKey.ShouldNotBe(key);
    }

    [Fact]
    public void Refund_gives_up_after_the_last_attempt_and_can_be_retried_by_an_admin()
    {
        var refund = LateRefund();
        refund.Retry(Now).Error.ShouldBe(PaymentErrors.RefundNotFailed);

        for (var attempt = 0; attempt < Refund.MaxAttempts; attempt++)
        {
            refund.RecordFailure("not enough balance", refused: true, Now);
        }

        refund.Status.ShouldBe(RefundStatus.Failed);
        refund.NextAttemptAtUtc.ShouldBeNull();
        refund.DomainEvents.OfType<RefundFailedDomainEvent>().ShouldHaveSingleItem();

        refund.Retry(Now).IsSuccess.ShouldBeTrue();
        refund.Status.ShouldBe(RefundStatus.Pending);
        refund.NextAttemptAtUtc.ShouldBe(Now);
    }

    [Fact]
    public void Completed_refund_ignores_everything_that_comes_later()
    {
        var refund = LateRefund();
        refund.MarkCompleted("rfnd_1", Now);

        refund.MarkProcessing("rfnd_2", Now);
        refund.RecordFailure("late failure", refused: true, Now);
        refund.MarkCompleted("rfnd_3", Now);

        refund.Status.ShouldBe(RefundStatus.Completed);
        refund.ProviderRefundId.ShouldBe("rfnd_1");
        refund.DomainEvents.OfType<RefundCompletedDomainEvent>().ShouldHaveSingleItem();
    }
}
