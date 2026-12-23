using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Taxes;
using HaritaGhar.Contracts.Taxes;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Taxes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/tax-rules")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.TaxManage)]
public sealed class AdminTaxRulesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TaxRuleResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive = true, CancellationToken cancellationToken = default) =>
        FromResult(await Sender.Send(new ListTaxRulesQuery(includeInactive), cancellationToken));

    [HttpPost]
    [ProducesResponseType<TaxRuleResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveTaxRuleRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(ToCommand(null, request), cancellationToken), "/api/v1/admin/tax-rules");

    [HttpPut("{taxRuleId:guid}")]
    [ProducesResponseType<TaxRuleResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid taxRuleId, SaveTaxRuleRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(ToCommand(taxRuleId, request), cancellationToken));

    [HttpPut("{taxRuleId:guid}/active")]
    public async Task<IActionResult> SetActive(Guid taxRuleId, SetTaxRuleActiveRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetTaxRuleActiveCommand(taxRuleId, request.IsActive), cancellationToken));

    // Lets the admin panel show exactly what a customer would pay before a rule is attached to anything.
    [HttpGet("{taxRuleId:guid}/preview")]
    [ProducesResponseType<TaxPreviewResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Preview(Guid taxRuleId, [FromQuery] long amountInPaise, [FromQuery] bool interState = false, CancellationToken cancellationToken = default) =>
        FromResult(await Sender.Send(new PreviewTaxQuery(taxRuleId, amountInPaise, interState), cancellationToken));

    private static SaveTaxRuleCommand ToCommand(Guid? id, SaveTaxRuleRequest request) => new(
        id, request.Name, request.HsnOrSacCode, request.RatePercent, ParseEnum<TaxTreatment>(request.Treatment), ParseEnum<TaxAppliesTo>(request.AppliesTo));
}
