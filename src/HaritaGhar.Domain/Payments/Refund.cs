using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Payments;

// Money owed back to a customer. It is saved in the same transaction that decides the refund is due and only
// then sent to the provider, so a crash or an outage delays a refund but never loses it.
public sealed class Refund : AggregateRoot
{
    public const int LastErrorMaxLength = 500;

    // With the delays below this keeps trying for a little over a day. Refusals are retried too, because the
    // usual one is a provider balance that is too low until the next payments come in.
    public const int MaxAttempts = 12;

    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromHours(6);

    private Refund(Guid id, Payment payment, CapturedPayment captured, RefundReason reason, DateTime nowUtc)
        : base(id)
    {
        PaymentId = payment.Id;
        OrderId = payment.OrderId;
        CustomerId = payment.CustomerId;
        ProviderPaymentId = captured.ProviderPaymentId;
        Amount = captured.Amount;
        Reason = reason;
        Status = RefundStatus.Pending;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
        NextAttemptAtUtc = nowUtc;
    }

    private Refund()
    {
    }

    public Guid PaymentId { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid CustomerId { get; private set; }

    public string ProviderPaymentId { get; private set; } = string.Empty;

    public string? ProviderRefundId { get; private set; }

    public Money Amount { get; private set; } = null!;

    public RefundReason Reason { get; private set; }

    public RefundStatus Status { get; private set; }

    public int Attempts { get; private set; }

    // Goes up only after a definite no from the provider. See IdempotencyKey.
    public int RefusalCount { get; private set; }

    public string? LastError { get; private set; }

    public DateTime? NextAttemptAtUtc { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? CompletedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    // After a timeout we cannot know whether the refund went through, so the retry carries the same key and
    // the provider will not refund twice. After a definite refusal it needs a new key, because the old one
    // could just replay the refusal.
    public string IdempotencyKey => $"{Id:N}-{RefusalCount}";

    public static Refund Request(Payment payment, CapturedPayment captured, RefundReason reason, DateTime nowUtc)
    {
        var refund = new Refund(Guid.CreateVersion7(), payment, captured, reason, nowUtc);
        refund.RaiseDomainEvent(new RefundRequestedDomainEvent(
            refund.Id, refund.OrderId, refund.CustomerId, refund.Amount.AmountInPaise, reason.ToString()));
        return refund;
    }

    public void MarkProcessing(string providerRefundId, DateTime nowUtc)
    {
        if (Status == RefundStatus.Completed)
        {
            return;
        }

        Status = RefundStatus.Processing;
        ProviderRefundId = providerRefundId;
        LastError = null;
        UpdatedAtUtc = nowUtc;

        // The webhook normally finishes the job; this is the fallback when it does not arrive.
        NextAttemptAtUtc = nowUtc + MaxRetryDelay;
    }

    // The provider id is unknown when an admin refunded the payment by hand in the provider's dashboard.
    public void MarkCompleted(string? providerRefundId, DateTime nowUtc)
    {
        if (Status == RefundStatus.Completed)
        {
            return;
        }

        Status = RefundStatus.Completed;
        ProviderRefundId = providerRefundId ?? ProviderRefundId;
        LastError = null;
        NextAttemptAtUtc = null;
        CompletedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new RefundCompletedDomainEvent(Id, OrderId, CustomerId, Amount.AmountInPaise));
    }

    public void RecordFailure(string reason, bool refused, DateTime nowUtc)
    {
        if (Status is RefundStatus.Completed or RefundStatus.Failed)
        {
            return;
        }

        var delay = FirstRetryDelay * Math.Pow(2, Attempts);
        Attempts++;
        LastError = reason.Length > LastErrorMaxLength ? reason[..LastErrorMaxLength] : reason;
        UpdatedAtUtc = nowUtc;

        if (refused)
        {
            RefusalCount++;
            ProviderRefundId = null;
            Status = RefundStatus.Pending;
        }

        if (Attempts >= MaxAttempts)
        {
            Status = RefundStatus.Failed;
            NextAttemptAtUtc = null;
            RaiseDomainEvent(new RefundFailedDomainEvent(Id, OrderId, CustomerId, Amount.AmountInPaise));
            return;
        }

        NextAttemptAtUtc = nowUtc + (delay < MaxRetryDelay ? delay : MaxRetryDelay);
    }

    public Result Retry(DateTime nowUtc)
    {
        if (Status != RefundStatus.Failed)
        {
            return PaymentErrors.RefundNotFailed;
        }

        // A refund the provider had already accepted goes back to being checked, not sent a second time.
        Status = ProviderRefundId is null ? RefundStatus.Pending : RefundStatus.Processing;
        Attempts = 0;
        NextAttemptAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }
}
