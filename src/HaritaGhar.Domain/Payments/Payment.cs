using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Marketplace;

namespace HaritaGhar.Domain.Payments;

// The checkout for one order. A customer may try several times (a declined card, then UPI), and all those
// attempts share this one record because the provider groups them under a single provider order.
public sealed class Payment : AggregateRoot
{
    public const int ProviderIdMaxLength = 64;
    public const int MethodMaxLength = 30;

    // Checking stops after this. By then the provider has returned any money it did not capture, and it has
    // also stopped resending webhooks.
    public static readonly TimeSpan CheckPeriod = TimeSpan.FromDays(2);

    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxCheckDelay = TimeSpan.FromHours(6);

    private Payment(Guid id, Order order, string providerOrderId, DateTime nowUtc)
        : base(id)
    {
        OrderId = order.Id;
        CustomerId = order.CustomerId;
        Amount = order.Total;
        ProviderOrderId = providerOrderId;
        Status = PaymentStatus.Pending;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
        NextCheckAtUtc = nowUtc + FirstCheckDelay;
    }

    private Payment()
    {
    }

    public Guid OrderId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Money Amount { get; private set; } = null!;

    public string ProviderOrderId { get; private set; } = string.Empty;

    // The successful payment that decided this checkout. Failed attempts are not recorded.
    public string? ProviderPaymentId { get; private set; }

    public string? Method { get; private set; }

    public PaymentStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? PaidAtUtc { get; private set; }

    // When to ask the provider directly, in case its webhook never reached us. Null once there is no need.
    public DateTime? NextCheckAtUtc { get; private set; }

    public int CheckCount { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public static Payment Start(Order order, string providerOrderId, DateTime nowUtc) =>
        new(Guid.CreateVersion7(), order, providerOrderId, nowUtc);

    // Decides what a successful payment means for the order: it is confirmed, or the money goes back. Returns
    // the refund to save, or null when none is needed. The caller must first rule out that this provider
    // payment already has a refund.
    public Refund? Settle(Order order, CapturedPayment captured, DateTime nowUtc)
    {
        if (captured.ProviderPaymentId == ProviderPaymentId)
        {
            // The webhook, the app and the background check can all report the same payment.
            return null;
        }

        if (Status != PaymentStatus.Pending)
        {
            return Refund.Request(this, captured, RefundReason.DuplicatePayment, nowUtc);
        }

        ProviderPaymentId = captured.ProviderPaymentId;
        Method = captured.Method;
        NextCheckAtUtc = null;
        UpdatedAtUtc = nowUtc;

        // More than the total is fine: when the account passes provider fees on to the customer, the captured
        // amount includes them.
        var coversOrder = captured.Amount.Currency == Amount.Currency && captured.Amount.AmountInPaise >= Amount.AmountInPaise;
        if (!coversOrder)
        {
            Status = PaymentStatus.Returned;
            return Refund.Request(this, captured, RefundReason.AmountMismatch, nowUtc);
        }

        if (order.ConfirmPayment(nowUtc).IsFailure)
        {
            Status = PaymentStatus.Returned;
            return Refund.Request(this, captured, RefundReason.OrderClosed, nowUtc);
        }

        Status = PaymentStatus.Paid;
        PaidAtUtc = nowUtc;
        return null;
    }

    // Most checkouts settle or are abandoned within minutes, so each check waits twice as long as the last.
    public void RecordNothingPaidYet(DateTime nowUtc)
    {
        if (Status != PaymentStatus.Pending)
        {
            return;
        }

        var delay = FirstCheckDelay * Math.Pow(2, Math.Min(CheckCount, 10));
        var next = nowUtc + (delay < MaxCheckDelay ? delay : MaxCheckDelay);

        CheckCount++;
        NextCheckAtUtc = next <= CreatedAtUtc + CheckPeriod ? next : null;
        UpdatedAtUtc = nowUtc;
    }
}

// Money the provider confirms it has collected, as opposed to only authorised.
public sealed record CapturedPayment(string ProviderPaymentId, Money Amount, string? Method);
