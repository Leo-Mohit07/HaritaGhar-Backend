using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Marketplace;
using HaritaGhar.Contracts.Marketplace;
using HaritaGhar.Domain.Marketplace;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/orders")]
[Authorize(Policy = AuthorizationPolicies.Customer)]
public sealed class OrdersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Place(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(
            new PlaceOrderCommand(
                request.RequestId,
                request.AddressId,
                [.. (request.Items ?? []).Select(item => new OrderItemInput(item.PlantId, item.Quantity))]),
            cancellationToken);
        return Created(result, result.IsSuccess ? $"/api/v1/orders/{result.Value.Id}" : string.Empty);
    }

    [HttpGet]
    [ProducesResponseType<PagedResponse<OrderSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        OrderStatus? parsedStatus = string.IsNullOrWhiteSpace(status) ? null : ParseEnum<OrderStatus>(status);
        return FromResult(await Sender.Send(new ListMyOrdersQuery(parsedStatus, page, pageSize), cancellationToken));
    }

    [HttpGet("{orderId:guid}")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid orderId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetMyOrderQuery(orderId), cancellationToken));

    [HttpPost("{orderId:guid}/cancel")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid orderId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new CancelOrderCommand(orderId), cancellationToken));
}

[Route("api/v1/partners/me/orders")]
[Authorize(Policy = AuthorizationPolicies.Partner)]
public sealed class PartnerOrdersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<OrderSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        OrderStatus? parsedStatus = string.IsNullOrWhiteSpace(status) ? null : ParseEnum<OrderStatus>(status);
        return FromResult(await Sender.Send(new ListSellerOrdersQuery(parsedStatus, page, pageSize), cancellationToken));
    }

    [HttpGet("{orderId:guid}")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid orderId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetSellerOrderQuery(orderId), cancellationToken));
}
