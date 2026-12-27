namespace HaritaGhar.Domain.Payments;

public enum PaymentStatus
{
    Pending = 1,
    Paid = 2,

    // Money arrived but could not be used for the order, so all of it is being sent back.
    Returned = 3
}

public enum RefundReason
{
    // The order had already expired or been cancelled when the money arrived.
    OrderClosed = 1,

    // A second successful payment for an order that was already paid.
    DuplicatePayment = 2,

    // Less than the order total, or a different currency.
    AmountMismatch = 3
}

public enum RefundStatus
{
    // Not accepted by the provider yet; the background job keeps asking.
    Pending = 1,

    // Accepted by the provider and on its way to the customer's bank.
    Processing = 2,

    Completed = 3,

    // Given up after many attempts. An admin has to look at it.
    Failed = 4
}
