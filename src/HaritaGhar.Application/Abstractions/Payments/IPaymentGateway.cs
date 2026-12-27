using HaritaGhar.Domain.Common;

namespace HaritaGhar.Application.Abstractions.Payments;

// What the payments module needs from a provider, in our own words, so nothing outside Infrastructure knows
// Razorpay's JSON. Calls fail with PaymentErrors.ProviderUnavailable when the outcome is unknown (timeout,
// outage, bad credentials) and with RefusedByProvider when the provider gave a definite no.
public interface IPaymentGateway
{
    // Public identifier the app needs to open the provider's payment screen. Not a secret.
    string PublicKey { get; }

    Task<Result<string>> CreateOrderAsync(Guid orderId, string orderNumber, Money amount, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<ProviderPayment>>> ListPaymentsAsync(string providerOrderId, CancellationToken cancellationToken = default);

    Task<Result<ProviderPayment>> GetPaymentAsync(string providerPaymentId, CancellationToken cancellationToken = default);

    Task<Result<ProviderRefund>> CreateRefundAsync(
        string providerPaymentId, Money amount, string idempotencyKey, CancellationToken cancellationToken = default);

    Task<Result<ProviderRefund>> GetRefundAsync(string providerRefundId, CancellationToken cancellationToken = default);

    // Proves that the result the app received from the payment screen really came from the provider.
    bool IsCheckoutSignatureValid(string providerOrderId, string providerPaymentId, string signature);

    // Takes the untouched bytes because the signature covers them exactly as they were sent.
    Result<PaymentNotification> ReadWebhook(byte[] body, string signature);
}

// IsCollected means the money is with us right now: captured and not given back.
public sealed record ProviderPayment(
    string Id, string? ProviderOrderId, Money Amount, long RefundedInPaise, bool IsCollected, string? Method);

public enum ProviderRefundStatus
{
    Pending = 1,
    Processed = 2,
    Failed = 3
}

public sealed record ProviderRefund(string Id, string ProviderPaymentId, long AmountInPaise, ProviderRefundStatus Status);

public abstract record PaymentNotification;

public sealed record PaymentCollectedNotification(ProviderPayment Payment) : PaymentNotification;

public sealed record RefundChangedNotification(ProviderRefund Refund) : PaymentNotification;

public sealed record IgnoredNotification(string Description) : PaymentNotification;
