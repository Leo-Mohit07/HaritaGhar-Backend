namespace HaritaGhar.Application.Payments;

// Everything the app needs to open Razorpay Checkout.
public sealed record PaymentCheckoutResponse(
    Guid OrderId,
    string OrderNumber,
    string RazorpayKeyId,
    string RazorpayOrderId,
    long AmountInPaise,
    string Currency,
    string CustomerName,
    string CustomerPhone,
    DateTime PaymentDueAtUtc);

public sealed record OrderPaymentResponse(
    Guid OrderId,
    string OrderStatus,
    string PaymentStatus,
    long AmountInPaise,
    string? Method,
    DateTime? PaidAtUtc,
    IReadOnlyList<OrderRefundResponse> Refunds);

public sealed record OrderRefundResponse(long AmountInPaise, string Reason, string Status, DateTime RequestedAtUtc, DateTime? CompletedAtUtc);

public sealed record RefundResponse(
    Guid Id,
    Guid OrderId,
    string OrderNumber,
    string RazorpayPaymentId,
    string? RazorpayRefundId,
    long AmountInPaise,
    string Reason,
    string Status,
    int Attempts,
    string? LastError,
    DateTime RequestedAtUtc,
    DateTime? NextAttemptAtUtc,
    DateTime? CompletedAtUtc);
