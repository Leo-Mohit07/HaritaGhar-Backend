using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Payments;
using HaritaGhar.Domain.Auditing;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Payments;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.UnitTests;

// One object plays every persistence role the payment handlers need. Row versions and unique indexes are the
// database's job and are not imitated here.
public sealed class InMemoryStore(Customer customer, Order order)
    : IOrderRepository, IPaymentRepository, IRefundRepository, ICustomerRepository, IPaymentQueries, IUnitOfWork, ICurrentUser, IAuditLog
{
    public List<Payment> Payments { get; } = [];

    public List<Refund> Refunds { get; } = [];

    public Guid UserId { get; set; } = customer.UserId;

    public bool IsAuthenticated => true;

    public bool IsStaff => false;

    public Guid? SessionId => null;

    public string? IpAddress => null;

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

    Task<Order?> IOrderRepository.GetAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(order.Id == id ? order : null);

    public Task<Order?> FindByRequestIdAsync(Guid customerId, Guid requestId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public void Add(Order item) => throw new NotSupportedException();

    public Task<Customer?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(customer.UserId == userId ? customer : null);

    public Task<bool> ExistsForUserAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public void Add(Customer item) => throw new NotSupportedException();

    public Task<Payment?> FindByOrderAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Payments.SingleOrDefault(payment => payment.OrderId == orderId));

    public Task<Payment?> FindByProviderOrderIdAsync(string providerOrderId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Payments.SingleOrDefault(payment => payment.ProviderOrderId == providerOrderId));

    public void Add(Payment payment) => Payments.Add(payment);

    Task<Refund?> IRefundRepository.GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Refunds.SingleOrDefault(refund => refund.Id == id));

    public Task<Refund?> FindByProviderPaymentIdAsync(string providerPaymentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Refunds.SingleOrDefault(refund => refund.ProviderPaymentId == providerPaymentId));

    public void Add(Refund refund) => Refunds.Add(refund);

    public Task<OrderPaymentResponse?> GetForCustomerAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Payments.Where(payment => payment.OrderId == orderId && payment.CustomerId == customerId)
            .Select(payment => new OrderPaymentResponse(
                orderId, order.Status.ToString(), payment.Status.ToString(), payment.Amount.AmountInPaise, payment.Method, payment.PaidAtUtc, []))
            .SingleOrDefault());

    public Task<string?> GetPendingProviderOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Payments.SingleOrDefault(payment => payment.OrderId == orderId && payment.Status == PaymentStatus.Pending)?.ProviderOrderId);

    public Task<IReadOnlyList<Guid>> ListOrdersDueForCheckAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Guid>> ListRefundsDueAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<PagedResponse<RefundResponse>> ListRefundsAsync(
        RefundStatus? status, int page, int pageSize, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    // Customers are not audited, so these handlers must never get here.
    public void Add(AuditEntry entry) => throw new NotSupportedException();

    public void Discard(AuditEntry entry) => throw new NotSupportedException();
}
