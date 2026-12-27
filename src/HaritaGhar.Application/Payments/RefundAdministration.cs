using FluentValidation;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Payments;

namespace HaritaGhar.Application.Payments;

public sealed record ListRefundsQuery(RefundStatus? Status, int Page, int PageSize) : IQuery<PagedResponse<RefundResponse>>;

public sealed record RetryRefundCommand(Guid RefundId) : ICommand;

internal sealed class ListRefundsQueryValidator : AbstractValidator<ListRefundsQuery>
{
    public ListRefundsQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum();
        RuleFor(query => query.Page).InclusiveBetween(1, 10_000);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

internal sealed class RefundAdministrationHandlers(
    IPaymentQueries paymentQueries, IRefundRepository refundRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    : IQueryHandler<ListRefundsQuery, PagedResponse<RefundResponse>>,
      ICommandHandler<RetryRefundCommand>
{
    public async Task<Result<PagedResponse<RefundResponse>>> Handle(ListRefundsQuery query, CancellationToken cancellationToken) =>
        await paymentQueries.ListRefundsAsync(query.Status, query.Page, query.PageSize, cancellationToken);

    // Only puts the refund back in the queue. The background job sends it within a minute.
    public async Task<Result> Handle(RetryRefundCommand command, CancellationToken cancellationToken)
    {
        var refund = await refundRepository.GetAsync(command.RefundId, cancellationToken);
        if (refund is null)
        {
            return PaymentErrors.RefundNotFound;
        }

        var retried = refund.Retry(timeProvider.GetUtcNow().UtcDateTime);
        if (retried.IsFailure)
        {
            return retried;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
