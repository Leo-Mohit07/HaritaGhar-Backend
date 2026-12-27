using HaritaGhar.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class PaymentRepository(ApplicationDbContext dbContext) : IPaymentRepository
{
    public Task<Payment?> FindByOrderAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        dbContext.Set<Payment>().FirstOrDefaultAsync(payment => payment.OrderId == orderId, cancellationToken);

    public Task<Payment?> FindByProviderOrderIdAsync(string providerOrderId, CancellationToken cancellationToken = default) =>
        dbContext.Set<Payment>().FirstOrDefaultAsync(payment => payment.ProviderOrderId == providerOrderId, cancellationToken);

    public void Add(Payment payment) => dbContext.Set<Payment>().Add(payment);
}

internal sealed class RefundRepository(ApplicationDbContext dbContext) : IRefundRepository
{
    public Task<Refund?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<Refund>().FirstOrDefaultAsync(refund => refund.Id == id, cancellationToken);

    public Task<Refund?> FindByProviderPaymentIdAsync(string providerPaymentId, CancellationToken cancellationToken = default) =>
        dbContext.Set<Refund>().FirstOrDefaultAsync(refund => refund.ProviderPaymentId == providerPaymentId, cancellationToken);

    public void Add(Refund refund) => dbContext.Set<Refund>().Add(refund);
}
