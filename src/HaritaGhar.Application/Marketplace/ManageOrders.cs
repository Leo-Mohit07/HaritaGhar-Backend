using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Marketplace;

public sealed record ListMyOrdersQuery(OrderStatus? Status, int Page, int PageSize) : IQuery<PagedResponse<OrderSummaryResponse>>;

public sealed record GetMyOrderQuery(Guid OrderId) : IQuery<OrderResponse>;

public sealed record ListSellerOrdersQuery(OrderStatus? Status, int Page, int PageSize) : IQuery<PagedResponse<OrderSummaryResponse>>;

public sealed record GetSellerOrderQuery(Guid OrderId) : IQuery<OrderResponse>;

public sealed record CancelOrderCommand(Guid OrderId) : ICommand<OrderResponse>;

// Sent by the background job, never by a user, so it has no ownership check. Do not expose it over HTTP.
public sealed record ExpireOrderCommand(Guid OrderId) : ICommand;

internal sealed class ListMyOrdersQueryValidator : AbstractValidator<ListMyOrdersQuery>
{
    public ListMyOrdersQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum();
        RuleFor(query => query.Page).InclusiveBetween(1, MarketplaceRules.MaxPage);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MarketplaceRules.MaxPageSize);
    }
}

internal sealed class ListSellerOrdersQueryValidator : AbstractValidator<ListSellerOrdersQuery>
{
    public ListSellerOrdersQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum();
        RuleFor(query => query.Page).InclusiveBetween(1, MarketplaceRules.MaxPage);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MarketplaceRules.MaxPageSize);
    }
}

// Somebody else's order is reported as not found rather than forbidden, so order ids cannot be probed.
internal sealed class ManageOrdersHandlers(
    IOrderRepository orderRepository,
    IOrderQueries orderQueries,
    IPlantListingRepository plantRepository,
    ICustomerRepository customerRepository,
    IPartnerRepository partnerRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : IQueryHandler<ListMyOrdersQuery, PagedResponse<OrderSummaryResponse>>,
      IQueryHandler<GetMyOrderQuery, OrderResponse>,
      IQueryHandler<ListSellerOrdersQuery, PagedResponse<OrderSummaryResponse>>,
      IQueryHandler<GetSellerOrderQuery, OrderResponse>,
      ICommandHandler<CancelOrderCommand, OrderResponse>,
      ICommandHandler<ExpireOrderCommand>
{
    public async Task<Result<PagedResponse<OrderSummaryResponse>>> Handle(ListMyOrdersQuery query, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        return customer is null
            ? CustomerErrors.NotFound
            : await orderQueries.ListForCustomerAsync(customer.Id, query.Status, query.Page, query.PageSize, cancellationToken);
    }

    public async Task<Result<OrderResponse>> Handle(GetMyOrderQuery query, CancellationToken cancellationToken)
    {
        var order = await GetCustomerOrderAsync(query.OrderId, cancellationToken);
        return order.IsFailure ? order.Error : OrderResponse.ForCustomer(order.Value);
    }

    public async Task<Result<PagedResponse<OrderSummaryResponse>>> Handle(ListSellerOrdersQuery query, CancellationToken cancellationToken)
    {
        var seller = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        return seller is null
            ? PartnerErrors.NotFound
            : await orderQueries.ListForSellerAsync(seller.Id, query.Status, query.Page, query.PageSize, cancellationToken);
    }

    public async Task<Result<OrderResponse>> Handle(GetSellerOrderQuery query, CancellationToken cancellationToken)
    {
        var seller = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (seller is null)
        {
            return PartnerErrors.NotFound;
        }

        var order = await orderRepository.GetAsync(query.OrderId, cancellationToken);
        return order is null || order.PartnerId != seller.Id ? OrderErrors.NotFound : OrderResponse.ForSeller(order);
    }

    public async Task<Result<OrderResponse>> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await GetCustomerOrderAsync(command.OrderId, cancellationToken);
        if (order.IsFailure)
        {
            return order.Error;
        }

        var closed = await CloseAsync(order.Value, item => item.Cancel(Now), cancellationToken);
        return closed.IsFailure ? closed.Error : OrderResponse.ForCustomer(order.Value);
    }

    public async Task<Result> Handle(ExpireOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orderRepository.GetAsync(command.OrderId, cancellationToken);
        return order is null ? OrderErrors.NotFound : await CloseAsync(order, item => item.Expire(Now), cancellationToken);
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    private async Task<Result<Order>> GetCustomerOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var order = await orderRepository.GetAsync(orderId, cancellationToken);
        return order is null || order.CustomerId != customer.Id ? OrderErrors.NotFound : order;
    }

    // Closing an unpaid order and putting its plants back on sale is one transaction. If a payment is
    // confirmed at the same moment, the order's row version lets only one of the two win.
    private async Task<Result> CloseAsync(Order order, Func<Order, Result> close, CancellationToken cancellationToken)
    {
        var result = close(order);
        if (result.IsFailure)
        {
            return result;
        }

        var plants = (await plantRepository.GetManyAsync([.. order.Items.Select(item => item.PlantId)], cancellationToken))
            .ToDictionary(plant => plant.Id);
        foreach (var item in order.Items)
        {
            plants[item.PlantId].Release(item.Quantity);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
