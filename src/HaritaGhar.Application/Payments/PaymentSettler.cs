using HaritaGhar.Application.Abstractions.Payments;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Payments;
using Microsoft.Extensions.Logging;

namespace HaritaGhar.Application.Payments;

// The one path by which a payment reaches an order. The webhook, the app and the background check all come
// through here, in any order and any number of times, and must end in the same result.
internal sealed class PaymentSettler(
    IPaymentGateway gateway,
    IPaymentQueries paymentQueries,
    IPaymentRepository paymentRepository,
    IRefundRepository refundRepository,
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<PaymentSettler> logger)
{
    // Asks the provider what happened instead of waiting to be told. Returns whether the payment was settled.
    public async Task<Result<bool>> CheckAsync(Guid orderId, CancellationToken cancellationToken)
    {
        // Nothing is loaded for editing until the provider has answered. Holding the order while waiting on
        // the network would make it likely that the webhook changes it first and this save is rejected.
        var providerOrderId = await paymentQueries.GetPendingProviderOrderIdAsync(orderId, cancellationToken);
        if (providerOrderId is null)
        {
            return false;
        }

        var payments = await gateway.ListPaymentsAsync(providerOrderId, cancellationToken);
        if (payments.IsFailure && payments.Error.Type == ErrorType.Unavailable)
        {
            return payments.Error;
        }

        if (payments.IsFailure)
        {
            logger.LogError("The provider refused to list payments for order {OrderId}: {Reason}", orderId, payments.Error.Description);
        }

        IReadOnlyList<ProviderPayment> collected = payments.IsSuccess ? [.. payments.Value.Where(payment => payment.IsCollected)] : [];
        foreach (var payment in collected)
        {
            await SettleAsync(payment with { ProviderOrderId = providerOrderId }, cancellationToken);
        }

        if (collected.Count == 0 && await paymentRepository.FindByOrderAsync(orderId, cancellationToken) is { } pending)
        {
            pending.RecordNothingPaidYet(Now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return collected.Count > 0;
    }

    public async Task SettleAsync(ProviderPayment collected, CancellationToken cancellationToken)
    {
        var payment = collected.ProviderOrderId is null
            ? null
            : await paymentRepository.FindByProviderOrderIdAsync(collected.ProviderOrderId, cancellationToken);
        if (payment is null)
        {
            // Normal when the same Razorpay account also takes payments elsewhere, such as payment links.
            logger.LogWarning("Payment {ProviderPaymentId} does not belong to any order here", collected.Id);
            return;
        }

        if (await refundRepository.FindByProviderPaymentIdAsync(collected.Id, cancellationToken) is not null)
        {
            return;
        }

        var order = await orderRepository.GetAsync(payment.OrderId, cancellationToken)
            ?? throw new InvalidOperationException($"Payment {payment.Id} points at order {payment.OrderId}, which does not exist.");

        var refund = payment.Settle(order, new CapturedPayment(collected.Id, collected.Amount, collected.Method), Now);
        if (refund is not null)
        {
            refundRepository.Add(refund);
            logger.LogWarning(
                "Payment {ProviderPaymentId} for order {OrderNumber} will be refunded: {Reason}", collected.Id, order.OrderNumber, refund.Reason);
        }

        // Order, payment and refund are saved together. If the order expires at this very moment, the row
        // version rejects one side; the webhook is then resent and finds the order expired.
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;
}
