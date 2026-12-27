using FluentValidation;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Payments;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Payments;
using Microsoft.Extensions.Logging;

namespace HaritaGhar.Application.Payments;

// The caller is anonymous; the signature is what makes it trustworthy.
public sealed record HandlePaymentWebhookCommand(byte[] Body, string Signature) : ICommand;

// The next two are sent by background jobs, never by a user. Do not expose them over HTTP.
// Returns whether the payment turned out to be settled.
public sealed record CheckOrderPaymentCommand(Guid OrderId) : ICommand<bool>;

public sealed record ProcessRefundCommand(Guid RefundId) : ICommand;

internal sealed class HandlePaymentWebhookCommandValidator : AbstractValidator<HandlePaymentWebhookCommand>
{
    public HandlePaymentWebhookCommandValidator()
    {
        RuleFor(command => command.Body).NotEmpty();
        RuleFor(command => command.Signature).NotEmpty();
    }
}

internal sealed class ProviderUpdateHandlers(
    IPaymentGateway gateway,
    IRefundRepository refundRepository,
    PaymentSettler settler,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<ProviderUpdateHandlers> logger)
    : ICommandHandler<HandlePaymentWebhookCommand>,
      ICommandHandler<CheckOrderPaymentCommand, bool>,
      ICommandHandler<ProcessRefundCommand>
{
    // Razorpay switches a webhook off after a day of failures, so anything that is genuine but not useful to
    // us still succeeds. Repeats are recognised by the payment and refund ids rather than by the event id,
    // because the app and the background check report the same payment without any event id.
    public async Task<Result> Handle(HandlePaymentWebhookCommand command, CancellationToken cancellationToken)
    {
        var notification = gateway.ReadWebhook(command.Body, command.Signature);
        if (notification.IsFailure)
        {
            return notification.Error;
        }

        switch (notification.Value)
        {
            case PaymentCollectedNotification { Payment: var payment }:
                await settler.SettleAsync(payment, cancellationToken);
                break;

            case RefundChangedNotification { Refund: var update }:
                await ApplyRefundUpdateAsync(update, cancellationToken);
                break;

            case IgnoredNotification { Description: var description }:
                logger.LogInformation("Payment webhook ignored: {Description}", description);
                break;
        }

        return Result.Success();
    }

    public Task<Result<bool>> Handle(CheckOrderPaymentCommand command, CancellationToken cancellationToken) =>
        settler.CheckAsync(command.OrderId, cancellationToken);

    public async Task<Result> Handle(ProcessRefundCommand command, CancellationToken cancellationToken)
    {
        var refund = await refundRepository.GetAsync(command.RefundId, cancellationToken);
        if (refund is null)
        {
            return PaymentErrors.RefundNotFound;
        }

        if (refund.NextAttemptAtUtc is null || refund.NextAttemptAtUtc > Now)
        {
            // Another API instance handled it since the job made its list.
            return Result.Success();
        }

        var answer = refund is { Status: RefundStatus.Processing, ProviderRefundId: { } providerRefundId }
            ? await gateway.GetRefundAsync(providerRefundId, cancellationToken)
            : await gateway.CreateRefundAsync(refund.ProviderPaymentId, refund.Amount, refund.IdempotencyKey, cancellationToken);

        if (answer.IsSuccess)
        {
            Apply(refund, answer.Value);
        }
        else if (refund.Status == RefundStatus.Processing || answer.Error.Type == ErrorType.Unavailable)
        {
            // Failing to look a refund up says nothing about the refund itself, so it is never sent again.
            refund.RecordFailure(answer.Error.Description, refused: false, Now);
        }
        else if (await IsAlreadyRefundedAsync(refund, cancellationToken))
        {
            refund.MarkCompleted(providerRefundId: null, Now);
        }
        else
        {
            refund.RecordFailure(answer.Error.Description, refused: true, Now);
        }

        LogIfGivenUp(refund);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Lets the job notice an outage and stop asking about every other refund in this round.
        return answer.IsFailure && answer.Error.Type == ErrorType.Unavailable ? answer.Error : Result.Success();
    }

    private async Task ApplyRefundUpdateAsync(ProviderRefund update, CancellationToken cancellationToken)
    {
        var refund = await refundRepository.FindByProviderPaymentIdAsync(update.ProviderPaymentId, cancellationToken);

        // Refunds made by hand in the Razorpay dashboard arrive here too. One for a confirmed order has no
        // record of ours to update, and a partial one does not settle what we owe.
        if (refund is null || update.AmountInPaise < refund.Amount.AmountInPaise)
        {
            logger.LogWarning(
                "Refund {ProviderRefundId} of payment {ProviderPaymentId} was not started here and changes no order",
                update.Id,
                update.ProviderPaymentId);
            return;
        }

        // A late "failed" about an earlier attempt must not disturb the current one.
        if (update.Status == ProviderRefundStatus.Failed && update.Id != refund.ProviderRefundId)
        {
            return;
        }

        Apply(refund, update);
        LogIfGivenUp(refund);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private void Apply(Refund refund, ProviderRefund update)
    {
        switch (update.Status)
        {
            case ProviderRefundStatus.Processed:
                refund.MarkCompleted(update.Id, Now);
                break;
            case ProviderRefundStatus.Failed:
                refund.RecordFailure("The provider accepted the refund but could not complete it.", refused: true, Now);
                break;
            default:
                refund.MarkProcessing(update.Id, Now);
                break;
        }
    }

    // The provider refuses to refund the same money twice, which is how a refund made by hand shows up.
    private async Task<bool> IsAlreadyRefundedAsync(Refund refund, CancellationToken cancellationToken)
    {
        var payment = await gateway.GetPaymentAsync(refund.ProviderPaymentId, cancellationToken);
        return payment.IsSuccess && payment.Value.RefundedInPaise >= refund.Amount.AmountInPaise;
    }

    private void LogIfGivenUp(Refund refund)
    {
        if (refund.Status == RefundStatus.Failed)
        {
            logger.LogError("Refund {RefundId} for order {OrderId} needs an admin: {Reason}", refund.Id, refund.OrderId, refund.LastError);
        }
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;
}
