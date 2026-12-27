using System.Linq.Expressions;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Marketplace;
using HaritaGhar.Domain.Marketplace;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Queries;

internal sealed class OrderQueries(ApplicationDbContext dbContext) : IOrderQueries
{
    public Task<PagedResponse<OrderSummaryResponse>> ListForCustomerAsync(
        Guid customerId, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken = default) =>
        ListAsync(order => order.CustomerId == customerId, status, page, pageSize, cancellationToken);

    public Task<PagedResponse<OrderSummaryResponse>> ListForSellerAsync(
        Guid partnerId, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken = default) =>
        ListAsync(order => order.PartnerId == partnerId, status, page, pageSize, cancellationToken);

    public Task<bool> HasUnpaidOrderAsync(Guid customerId, Guid partnerId, CancellationToken cancellationToken = default) =>
        dbContext.Set<Order>().AnyAsync(
            order => order.CustomerId == customerId && order.PartnerId == partnerId && order.Status == OrderStatus.AwaitingPayment,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListPaymentOverdueAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default) =>
        await dbContext.Set<Order>().AsNoTracking()
            .Where(order => order.Status == OrderStatus.AwaitingPayment && order.PaymentDueAtUtc <= nowUtc)
            .OrderBy(order => order.PaymentDueAtUtc)
            .Select(order => order.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    private async Task<PagedResponse<OrderSummaryResponse>> ListAsync(
        Expression<Func<Order, bool>> owner, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = dbContext.Set<Order>().AsNoTracking().Where(owner);
        if (status is not null)
        {
            query = query.Where(order => order.Status == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(order => order.PlacedAtUtc).ThenBy(order => order.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(order => new
            {
                order.Id,
                order.OrderNumber,
                order.Status,
                order.SellerName,
                order.CustomerName,
                ItemCount = order.Items.Count,
                order.Total,
                order.PlacedAtUtc,
                order.PaymentDueAtUtc
            })
            .ToListAsync(cancellationToken);

        List<OrderSummaryResponse> items = [.. rows.Select(row => new OrderSummaryResponse(
            row.Id,
            row.OrderNumber,
            row.Status.ToString(),
            row.SellerName,
            row.CustomerName,
            row.ItemCount,
            row.Total.AmountInPaise,
            row.PlacedAtUtc,
            row.PaymentDueAtUtc))];

        return new PagedResponse<OrderSummaryResponse>(items, page, pageSize, totalCount);
    }
}
