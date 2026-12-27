using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Domain.Payments;

namespace HaritaGhar.Application.Payments;

public interface IPaymentQueries
{
    Task<OrderPaymentResponse?> GetForCustomerAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken = default);

    // Null when payment was never started, or is already settled and needs no checking.
    Task<string?> GetPendingProviderOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListOrdersDueForCheckAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListRefundsDueAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default);

    Task<PagedResponse<RefundResponse>> ListRefundsAsync(
        RefundStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
}
