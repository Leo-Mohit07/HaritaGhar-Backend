using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Payments;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Queries;

internal sealed class PaymentQueries(ApplicationDbContext dbContext) : IPaymentQueries
{
    public async Task<OrderPaymentResponse?> GetForCustomerAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken = default)
    {
        var row = await (
            from payment in dbContext.Set<Payment>().AsNoTracking()
            join order in dbContext.Set<Order>() on payment.OrderId equals order.Id
            where payment.OrderId == orderId && payment.CustomerId == customerId
            select new { OrderStatus = order.Status, payment.Status, payment.Amount, payment.Method, payment.PaidAtUtc })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var refunds = await dbContext.Set<Refund>().AsNoTracking()
            .Where(refund => refund.OrderId == orderId)
            .OrderBy(refund => refund.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return new OrderPaymentResponse(
            orderId,
            row.OrderStatus.ToString(),
            row.Status.ToString(),
            row.Amount.AmountInPaise,
            row.Method,
            row.PaidAtUtc,
            [.. refunds.Select(refund => new OrderRefundResponse(
                refund.Amount.AmountInPaise,
                refund.Reason.ToString(),
                // The customer cannot act on a failed refund and is still owed the money, so to them it is on its way.
                (refund.Status == RefundStatus.Failed ? RefundStatus.Processing : refund.Status).ToString(),
                refund.CreatedAtUtc,
                refund.CompletedAtUtc))]);
    }

    public Task<string?> GetPendingProviderOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        dbContext.Set<Payment>().AsNoTracking()
            .Where(payment => payment.OrderId == orderId && payment.Status == PaymentStatus.Pending)
            .Select(payment => payment.ProviderOrderId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListOrdersDueForCheckAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default) =>
        await dbContext.Set<Payment>().AsNoTracking()
            .Where(payment => payment.NextCheckAtUtc <= nowUtc)
            .OrderBy(payment => payment.NextCheckAtUtc)
            .Select(payment => payment.OrderId)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListRefundsDueAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default) =>
        await dbContext.Set<Refund>().AsNoTracking()
            .Where(refund => refund.NextAttemptAtUtc <= nowUtc)
            .OrderBy(refund => refund.NextAttemptAtUtc)
            .Select(refund => refund.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<PagedResponse<RefundResponse>> ListRefundsAsync(
        RefundStatus? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Set<Refund>().AsNoTracking();
        if (status is not null)
        {
            query = query.Where(refund => refund.Status == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(refund => refund.CreatedAtUtc).ThenBy(refund => refund.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Join(dbContext.Set<Order>(), refund => refund.OrderId, order => order.Id, (refund, order) => new { Refund = refund, order.OrderNumber })
            .OrderByDescending(row => row.Refund.CreatedAtUtc).ThenBy(row => row.Refund.Id)
            .ToListAsync(cancellationToken);

        return new PagedResponse<RefundResponse>(
            [.. rows.Select(row => new RefundResponse(
                row.Refund.Id,
                row.Refund.OrderId,
                row.OrderNumber,
                row.Refund.ProviderPaymentId,
                row.Refund.ProviderRefundId,
                row.Refund.Amount.AmountInPaise,
                row.Refund.Reason.ToString(),
                row.Refund.Status.ToString(),
                row.Refund.Attempts,
                row.Refund.LastError,
                row.Refund.CreatedAtUtc,
                row.Refund.NextAttemptAtUtc,
                row.Refund.CompletedAtUtc))],
            page,
            pageSize,
            totalCount);
    }
}
