using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using HaritaGhar.Application.Abstractions.Payments;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Payments;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Payments;

// Plain HTTP rather than Razorpay's SDK: we use six endpoints, and the SDK is synchronous and keeps its
// credentials in static state.
internal sealed class RazorpayGateway(HttpClient httpClient, IOptions<RazorpayOptions> options, ILogger<RazorpayGateway> logger) : IPaymentGateway
{
    // Razorpay collects a payment on its own if the bank approves it within this many minutes, and otherwise
    // returns the money without us having to refund it. Sent with every order so that it does not depend on a
    // dashboard setting. It matches the 30 minutes an order holds its stock.
    private const int CaptureWindowMinutes = 30;

    private readonly RazorpayOptions _options = options.Value;

    public string PublicKey => _options.KeyId;

    public async Task<Result<string>> CreateOrderAsync(Guid orderId, string orderNumber, Money amount, CancellationToken cancellationToken = default)
    {
        var body = new CreateOrderBody(
            amount.AmountInPaise,
            amount.Currency,
            orderNumber,
            new Dictionary<string, string> { ["haritaghar_order_id"] = orderId.ToString() },
            new CaptureBody("automatic", new CaptureOptionsBody(CaptureWindowMinutes, CaptureWindowMinutes, "normal")));

        var order = await SendAsync<OrderEntity>(HttpMethod.Post, "v1/orders", body, idempotencyKey: null, cancellationToken);
        return order.IsFailure ? order.Error : order.Value.Id;
    }

    public async Task<Result<IReadOnlyList<ProviderPayment>>> ListPaymentsAsync(string providerOrderId, CancellationToken cancellationToken = default)
    {
        var payments = await SendAsync<PaymentCollection>(
            HttpMethod.Get, $"v1/orders/{Uri.EscapeDataString(providerOrderId)}/payments", body: null, idempotencyKey: null, cancellationToken);
        return payments.IsFailure
            ? payments.Error
            : Result<IReadOnlyList<ProviderPayment>>.Success([.. payments.Value.Items.Select(ToPayment)]);
    }

    public async Task<Result<ProviderPayment>> GetPaymentAsync(string providerPaymentId, CancellationToken cancellationToken = default)
    {
        var payment = await SendAsync<PaymentEntity>(
            HttpMethod.Get, $"v1/payments/{Uri.EscapeDataString(providerPaymentId)}", body: null, idempotencyKey: null, cancellationToken);
        return payment.IsFailure ? payment.Error : ToPayment(payment.Value);
    }

    public async Task<Result<ProviderRefund>> CreateRefundAsync(
        string providerPaymentId, Money amount, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        var refund = await SendAsync<RefundEntity>(
            HttpMethod.Post,
            $"v1/payments/{Uri.EscapeDataString(providerPaymentId)}/refund",
            new CreateRefundBody(amount.AmountInPaise, "normal"),
            idempotencyKey,
            cancellationToken);
        return refund.IsFailure ? refund.Error : ToRefund(refund.Value);
    }

    public async Task<Result<ProviderRefund>> GetRefundAsync(string providerRefundId, CancellationToken cancellationToken = default)
    {
        var refund = await SendAsync<RefundEntity>(
            HttpMethod.Get, $"v1/refunds/{Uri.EscapeDataString(providerRefundId)}", body: null, idempotencyKey: null, cancellationToken);
        return refund.IsFailure ? refund.Error : ToRefund(refund.Value);
    }

    public bool IsCheckoutSignatureValid(string providerOrderId, string providerPaymentId, string signature) =>
        IsSignatureValid(Encoding.UTF8.GetBytes($"{providerOrderId}|{providerPaymentId}"), signature, _options.KeySecret);

    public Result<PaymentNotification> ReadWebhook(byte[] body, string signature)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
        {
            logger.LogError("A Razorpay webhook arrived but Razorpay:WebhookSecret is not set");
            return PaymentErrors.ProviderUnavailable;
        }

        if (!IsSignatureValid(body, signature, _options.WebhookSecret))
        {
            return PaymentErrors.InvalidWebhook;
        }

        try
        {
            var webhook = JsonSerializer.Deserialize<WebhookBody>(body);
            return webhook switch
            {
                // Razorpay sends both for one payment. Accepting either means one missing subscription in the
                // dashboard does no harm.
                { Event: "payment.captured" or "order.paid", Payload.Payment.Entity: { } payment } when ToPayment(payment) is { IsCollected: true } collected =>
                    new PaymentCollectedNotification(collected),
                { Event: "refund.processed" or "refund.failed", Payload.Refund.Entity: { } refund } =>
                    new RefundChangedNotification(ToRefund(refund)),
                _ => new IgnoredNotification(webhook?.Event ?? "no event name")
            };
        }
        catch (JsonException exception)
        {
            // Correctly signed but not what we expect. Asking for it again would bring the same bytes, and the
            // background check still finds the payment.
            logger.LogError(exception, "A signed Razorpay webhook could not be read");
            return new IgnoredNotification("unreadable body");
        }
    }

    // Constant time comparison, so response times do not help anyone guess a signature.
    private static bool IsSignatureValid(byte[] content, string signature, string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }

        var expected = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), content));
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(signature));
    }

    private async Task<Result<T>> SendAsync<T>(HttpMethod method, string path, object? body, string? idempotencyKey, CancellationToken cancellationToken)
        where T : class
    {
        if (!_options.IsConfigured)
        {
            logger.LogError("Razorpay is not configured, so payments cannot be taken or refunded");
            return PaymentErrors.ProviderUnavailable;
        }

        using var request = new HttpRequestMessage(method, $"{_options.BaseUrl.TrimEnd('/')}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.KeyId}:{_options.KeySecret}")));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        if (idempotencyKey is not null)
        {
            request.Headers.Add("X-Refund-Idempotency", idempotencyKey);
        }

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<T>(cancellationToken) is { } content
                    ? content
                    : PaymentErrors.ProviderUnavailable;
            }

            var reason = await ReadErrorAsync(response, cancellationToken);
            logger.LogError("Razorpay answered {Method} {Path} with {StatusCode}: {Reason}", method, path, (int)response.StatusCode, reason);

            // Wrong keys and rate limits say nothing about the payment itself. Neither does a conflict, which
            // means the same refund request is still being worked on.
            return response.StatusCode is >= HttpStatusCode.InternalServerError
                    or HttpStatusCode.Unauthorized
                    or HttpStatusCode.Forbidden
                    or HttpStatusCode.RequestTimeout
                    or HttpStatusCode.Conflict
                    or HttpStatusCode.TooManyRequests
                ? PaymentErrors.ProviderUnavailable
                : PaymentErrors.RefusedByProvider(reason);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogError(exception, "Razorpay could not be reached for {Method} {Path}", method, path);
            return PaymentErrors.ProviderUnavailable;
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<ErrorBody>(cancellationToken);
            return body?.Error?.Description ?? "no reason given";
        }
        catch (JsonException)
        {
            return "no reason given";
        }
    }

    private static ProviderPayment ToPayment(PaymentEntity payment) => new(
        payment.Id,
        payment.OrderId,
        Money.FromValidated(payment.Amount, payment.Currency),
        payment.AmountRefunded,
        payment.Status == "captured" && payment.AmountRefunded == 0,
        payment.Method);

    private static ProviderRefund ToRefund(RefundEntity refund) => new(
        refund.Id,
        refund.PaymentId,
        refund.Amount,
        refund.Status switch
        {
            "processed" => ProviderRefundStatus.Processed,
            "failed" => ProviderRefundStatus.Failed,
            _ => ProviderRefundStatus.Pending
        });

    private sealed record CreateOrderBody(
        [property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("receipt")] string Receipt,
        [property: JsonPropertyName("notes")] Dictionary<string, string> Notes,
        [property: JsonPropertyName("payment")] CaptureBody Payment);

    private sealed record CaptureBody(
        [property: JsonPropertyName("capture")] string Capture,
        [property: JsonPropertyName("capture_options")] CaptureOptionsBody Options);

    private sealed record CaptureOptionsBody(
        [property: JsonPropertyName("automatic_expiry_period")] int AutomaticExpiryMinutes,
        [property: JsonPropertyName("manual_expiry_period")] int ManualExpiryMinutes,
        [property: JsonPropertyName("refund_speed")] string RefundSpeed);

    private sealed record CreateRefundBody(
        [property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("speed")] string Speed);

    // JsonRequired makes an unexpected answer fail loudly instead of reading as an amount of zero.
    private sealed record OrderEntity([property: JsonPropertyName("id"), JsonRequired] string Id);

    private sealed record PaymentCollection([property: JsonPropertyName("items"), JsonRequired] IReadOnlyList<PaymentEntity> Items);

    private sealed record PaymentEntity(
        [property: JsonPropertyName("id"), JsonRequired] string Id,
        [property: JsonPropertyName("order_id")] string? OrderId,
        [property: JsonPropertyName("amount"), JsonRequired] long Amount,
        [property: JsonPropertyName("currency"), JsonRequired] string Currency,
        [property: JsonPropertyName("status"), JsonRequired] string Status,
        [property: JsonPropertyName("amount_refunded")] long AmountRefunded,
        [property: JsonPropertyName("method")] string? Method);

    private sealed record RefundEntity(
        [property: JsonPropertyName("id"), JsonRequired] string Id,
        [property: JsonPropertyName("payment_id"), JsonRequired] string PaymentId,
        [property: JsonPropertyName("amount"), JsonRequired] long Amount,
        [property: JsonPropertyName("status"), JsonRequired] string Status);

    private sealed record WebhookBody(
        [property: JsonPropertyName("event")] string? Event,
        [property: JsonPropertyName("payload")] WebhookPayload? Payload);

    private sealed record WebhookPayload(
        [property: JsonPropertyName("payment")] Wrapped<PaymentEntity>? Payment,
        [property: JsonPropertyName("refund")] Wrapped<RefundEntity>? Refund);

    private sealed record Wrapped<T>([property: JsonPropertyName("entity")] T? Entity);

    private sealed record ErrorBody([property: JsonPropertyName("error")] ErrorDetails? Error);

    private sealed record ErrorDetails([property: JsonPropertyName("description")] string? Description);
}
