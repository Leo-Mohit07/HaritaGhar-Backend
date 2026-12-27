using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Payments;
using HaritaGhar.Contracts.Payments;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Payments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/orders/{orderId:guid}/payment")]
[Authorize(Policy = AuthorizationPolicies.Customer)]
public sealed class OrderPaymentController(ISender sender) : ApiControllerBase(sender)
{
    // Safe to call again: it returns the same Razorpay order until the order is paid or expires.
    [HttpPost]
    [ProducesResponseType<PaymentCheckoutResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Start(Guid orderId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new StartPaymentCommand(orderId), cancellationToken));

    [HttpPost("confirm")]
    [ProducesResponseType<OrderPaymentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Confirm(Guid orderId, ConfirmPaymentRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ConfirmPaymentCommand(orderId, request.RazorpayPaymentId, request.RazorpaySignature), cancellationToken));

    [HttpGet]
    [ProducesResponseType<OrderPaymentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid orderId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetOrderPaymentQuery(orderId), cancellationToken));
}

[Route("api/v1/webhooks/razorpay")]
// Razorpay sends everything from a few addresses, and a refused webhook delays someone's order.
[DisableRateLimiting]
[AllowAnonymous]
public sealed class RazorpayWebhookController(ISender sender) : ApiControllerBase(sender)
{
    private const int MaxBodyBytes = 256 * 1024;

    // Reads the body by hand because model binding would hand us re-serialised JSON, and the signature only
    // matches the exact bytes Razorpay sent.
    [HttpPost]
    [RequestSizeLimit(MaxBodyBytes)]
    public async Task<IActionResult> Receive([FromHeader(Name = "X-Razorpay-Signature")] string? signature, CancellationToken cancellationToken)
    {
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, cancellationToken);
        return FromResult(await Sender.Send(new HandlePaymentWebhookCommand(body.ToArray(), signature ?? string.Empty), cancellationToken));
    }
}

[Route("api/v1/admin/refunds")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.PaymentsManage)]
public sealed class AdminRefundsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<RefundResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        RefundStatus? parsedStatus = string.IsNullOrWhiteSpace(status) ? null : ParseEnum<RefundStatus>(status);
        return FromResult(await Sender.Send(new ListRefundsQuery(parsedStatus, page, pageSize), cancellationToken));
    }

    [HttpPost("{refundId:guid}/retry")]
    public async Task<IActionResult> Retry(Guid refundId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new RetryRefundCommand(refundId), cancellationToken));
}
