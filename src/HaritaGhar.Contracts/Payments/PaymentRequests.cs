namespace HaritaGhar.Contracts.Payments;

// Both values come from Razorpay Checkout's success callback, unchanged.
public sealed record ConfirmPaymentRequest(string RazorpayPaymentId, string RazorpaySignature);
