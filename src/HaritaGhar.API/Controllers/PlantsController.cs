using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Marketplace;
using HaritaGhar.Domain.Marketplace;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

// Open to everyone, so people can look around before they sign in.
[Route("api/v1/plants")]
[AllowAnonymous]
public sealed class PlantsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<PlantSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Browse(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] Guid? cityId,
        [FromQuery] Guid? sellerId,
        [FromQuery] long? minPriceInPaise,
        [FromQuery] long? maxPriceInPaise,
        [FromQuery] decimal? latitude,
        [FromQuery] decimal? longitude,
        [FromQuery] bool inStockOnly = false,
        [FromQuery] string sort = nameof(PlantSortOrder.Newest),
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        PlantCategory? parsedCategory = string.IsNullOrWhiteSpace(category) ? null : ParseEnum<PlantCategory>(category);
        return FromResult(await Sender.Send(
            new BrowsePlantsQuery(
                search,
                parsedCategory,
                cityId,
                sellerId,
                minPriceInPaise,
                maxPriceInPaise,
                inStockOnly,
                latitude,
                longitude,
                ParseEnum<PlantSortOrder>(sort),
                page,
                pageSize),
            cancellationToken));
    }

    [HttpGet("{plantId:guid}")]
    [ProducesResponseType<PlantDetailsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid plantId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetPlantQuery(plantId), cancellationToken));
}
