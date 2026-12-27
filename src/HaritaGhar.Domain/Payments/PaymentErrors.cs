using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Payments;

public static class PaymentErrors
{
    public static readonly Error NotStarted = Error.NotFound("Payment.NotStarted", "Payment has not been started for this order.");

    public static readonly Error WindowClosed = Error.Conflict("Payment.WindowClosed", "The time to pay for this order has run out. Place a new order.");

    public static readonly Error InvalidSignature = Error.Validation("Payment.InvalidSignature", "This payment could not be verified.");

    public static readonly Error InvalidWebhook = Error.Unauthorized("Payment.InvalidWebhook", "The webhook signature is not valid.");

    // Also used while no provider account is configured, because the customer can do nothing about either.
    public static readonly Error ProviderUnavailable = Error.Unavailable(
        "Payment.ProviderUnavailable", "Online payment is not available right now. Please try again in a few minutes.");

    public static readonly Error RefundNotFound = Error.NotFound("Refund.NotFound", "Refund not found.");

    public static readonly Error RefundNotFailed = Error.Conflict("Refund.NotFailed", "Only a failed refund can be retried.");

    // Unlike ProviderUnavailable, the provider understood the request and said no.
    public static Error RefusedByProvider(string reason) => Error.Failure("Payment.RefusedByProvider", reason);
}
