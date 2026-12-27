using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Payments;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Payments;

namespace HaritaGhar.Application.Payments;

public sealed record StartPaymentCommand(Guid OrderId) : ICommand<PaymentCheckoutResponse>;

public sealed record ConfirmPaymentCommand(Guid OrderId, string ProviderPaymentId, string Signature) : ICommand<OrderPaymentResponse>;

public sealed record GetOrderPaymentQuery(Guid OrderId) : IQuery<OrderPaymentResponse>;

internal sealed class StartPaymentCommandValidator : AbstractValidator<StartPaymentCommand>
{
    public StartPaymentCommandValidator() => RuleFor(command => command.OrderId).NotEmpty();
}

internal sealed class ConfirmPaymentCommandValidator : AbstractValidator<ConfirmPaymentCommand>
{
    public ConfirmPaymentCommandValidator()
    {
        RuleFor(command => command.OrderId).NotEmpty();
        RuleFor(command => command.ProviderPaymentId).NotEmpty().MaximumLength(Payment.ProviderIdMaxLength);
        RuleFor(command => command.Signature).NotEmpty().MaximumLength(128);
    }
}

internal sealed class PayForOrderHandlers(
    IPaymentGateway gateway,
    IPaymentRepository paymentRepository,
    IPaymentQueries paymentQueries,
    IOrderRepository orderRepository,
    ICustomerRepository customerRepository,
    PaymentSettler settler,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<StartPaymentCommand, PaymentCheckoutResponse>,
      ICommandHandler<ConfirmPaymentCommand, OrderPaymentResponse>,
      IQueryHandler<GetOrderPaymentQuery, OrderPaymentResponse>
{
    public async Task<Result<PaymentCheckoutResponse>> Handle(StartPaymentCommand command, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var order = await orderRepository.GetAsync(command.OrderId, cancellationToken);
        if (order is null || order.CustomerId != customer.Id)
        {
            return OrderErrors.NotFound;
        }

        var payable = order.EnsureCanStartPayment(Now);
        if (payable.IsFailure)
        {
            return payable.Error;
        }

        var payment = await paymentRepository.FindByOrderAsync(order.Id, cancellationToken);
        if (payment is null)
        {
            var providerOrderId = await gateway.CreateOrderAsync(order.Id, order.OrderNumber, order.Total, cancellationToken);
            if (providerOrderId.IsFailure)
            {
                return providerOrderId.Error;
            }

            // A double tap can create two provider orders, but the unique index on the order lets only one
            // be saved. The other was never shown to the customer, so nobody can pay it.
            payment = Payment.Start(order, providerOrderId.Value, Now);
            paymentRepository.Add(payment);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new PaymentCheckoutResponse(
            order.Id,
            order.OrderNumber,
            gateway.PublicKey,
            payment.ProviderOrderId,
            payment.Amount.AmountInPaise,
            payment.Amount.Currency,
            order.CustomerName,
            order.CustomerPhone.Value,
            order.PaymentDueAtUtc);
    }

    // Lets the app show the result at once instead of waiting for the webhook. The signature only proves that
    // a payment was made, not that the money was collected, so the provider is still asked.
    public async Task<Result<OrderPaymentResponse>> Handle(ConfirmPaymentCommand command, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var current = await paymentQueries.GetForCustomerAsync(command.OrderId, customer.Id, cancellationToken);
        if (current is null)
        {
            return PaymentErrors.NotStarted;
        }

        var providerOrderId = await paymentQueries.GetPendingProviderOrderIdAsync(command.OrderId, cancellationToken);
        if (providerOrderId is null)
        {
            // The webhook got here first.
            return current;
        }

        if (!gateway.IsCheckoutSignatureValid(providerOrderId, command.ProviderPaymentId, command.Signature))
        {
            return PaymentErrors.InvalidSignature;
        }

        // If the provider cannot be reached the customer has still paid, so this is not an error for them.
        // They see Pending, and the webhook or the background check finishes the job.
        await settler.CheckAsync(command.OrderId, cancellationToken);
        return (await paymentQueries.GetForCustomerAsync(command.OrderId, customer.Id, cancellationToken))!;
    }

    public async Task<Result<OrderPaymentResponse>> Handle(GetOrderPaymentQuery query, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var payment = await paymentQueries.GetForCustomerAsync(query.OrderId, customer.Id, cancellationToken);
        return payment is null ? PaymentErrors.NotStarted : payment;
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;
}
