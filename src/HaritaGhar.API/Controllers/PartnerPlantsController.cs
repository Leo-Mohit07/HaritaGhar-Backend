using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Marketplace;
using HaritaGhar.Application.Taxes;
using HaritaGhar.Contracts.Marketplace;
using HaritaGhar.Domain.Marketplace;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/partners/me/plants")]
[Authorize(Policy = AuthorizationPolicies.Partner)]
public sealed class PartnerPlantsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<MyPlantResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        PlantListingStatus? parsedStatus = string.IsNullOrWhiteSpace(status) ? null : ParseEnum<PlantListingStatus>(status);
        return FromResult(await Sender.Send(new ListMyPlantsQuery(parsedStatus, page, pageSize), cancellationToken));
    }

    [HttpGet("{plantId:guid}")]
    [ProducesResponseType<MyPlantResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid plantId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetMyPlantQuery(plantId), cancellationToken));

    [HttpGet("tax-rules")]
    [ProducesResponseType<IReadOnlyList<TaxRuleResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListTaxRules(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListPlantTaxRulesQuery(), cancellationToken));

    [HttpPost]
    [ProducesResponseType<MyPlantResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreatePlantRequest request, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new CreatePlantCommand(ToInput(request.Plant), request.StockQuantity), cancellationToken);
        return Created(result, result.IsSuccess ? $"/api/v1/partners/me/plants/{result.Value.Id}" : string.Empty);
    }

    [HttpPut("{plantId:guid}")]
    [ProducesResponseType<MyPlantResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid plantId, SavePlantRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new UpdatePlantCommand(plantId, ToInput(request)), cancellationToken));

    [HttpPut("{plantId:guid}/stock")]
    [ProducesResponseType<MyPlantResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetStock(Guid plantId, SetPlantStockRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetPlantStockCommand(plantId, request.Quantity, request.ExpectedCurrentQuantity), cancellationToken));

    [HttpPost("{plantId:guid}/publish")]
    [ProducesResponseType<MyPlantResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Publish(Guid plantId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new PublishPlantCommand(plantId), cancellationToken));

    [HttpPost("{plantId:guid}/unpublish")]
    [ProducesResponseType<MyPlantResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Unpublish(Guid plantId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new UnpublishPlantCommand(plantId), cancellationToken));

    [HttpDelete("{plantId:guid}")]
    public async Task<IActionResult> Remove(Guid plantId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ArchivePlantCommand(plantId), cancellationToken));

    private static PlantInput ToInput(SavePlantRequest request) => new(
        request.Name,
        request.ScientificName,
        request.Description,
        ParseEnum<PlantCategory>(request.Category),
        ParseEnum<SunlightNeed>(request.Sunlight),
        ParseEnum<WateringNeed>(request.Watering),
        request.PriceInPaise,
        request.TaxRuleId,
        request.PhotoUrls ?? []);
}
