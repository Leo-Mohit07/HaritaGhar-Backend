namespace HaritaGhar.Domain.Payments;

public interface IPaymentRepository
{
    Task<Payment?> FindByOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<Payment?> FindByProviderOrderIdAsync(string providerOrderId, CancellationToken cancellationToken = default);

    void Add(Payment payment);
}

public interface IRefundRepository
{
    Task<Refund?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Refund?> FindByProviderPaymentIdAsync(string providerPaymentId, CancellationToken cancellationToken = default);

    void Add(Refund refund);
}
