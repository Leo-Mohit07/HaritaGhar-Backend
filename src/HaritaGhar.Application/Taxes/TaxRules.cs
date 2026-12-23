using FluentValidation;
using HaritaGhar.Application.Abstractions.Caching;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Taxes;
using Microsoft.Extensions.Caching.Hybrid;

namespace HaritaGhar.Application.Taxes;

public sealed record TaxRuleResponse(
    Guid Id,
    string Name,
    string? HsnOrSacCode,
    decimal RatePercent,
    string Treatment,
    string AppliesTo,
    bool IsActive)
{
    public static TaxRuleResponse From(TaxRule rule) => new(
        rule.Id, rule.Name, rule.HsnOrSacCode, rule.RateBasisPoints / 100m, rule.Treatment.ToString(), rule.AppliesTo.ToString(), rule.IsActive);
}

public sealed record TaxPreviewResponse(
    long TaxableValueInPaise,
    long CgstInPaise,
    long SgstInPaise,
    long IgstInPaise,
    long TotalTaxInPaise,
    long TotalInPaise,
    decimal RatePercent);

// Rates are taken as a percentage with up to two decimals (for example 2.5) and stored as basis points.
public sealed record SaveTaxRuleCommand(Guid? Id, string Name, string? HsnOrSacCode, decimal RatePercent, TaxTreatment Treatment, TaxAppliesTo AppliesTo)
    : ICommand<TaxRuleResponse>;

public sealed record SetTaxRuleActiveCommand(Guid Id, bool IsActive) : ICommand;

public sealed record ListTaxRulesQuery(bool IncludeInactive) : IQuery<IReadOnlyList<TaxRuleResponse>>;

public sealed record PreviewTaxQuery(Guid Id, long AmountInPaise, bool IsInterState) : IQuery<TaxPreviewResponse>;

internal sealed class SaveTaxRuleCommandValidator : AbstractValidator<SaveTaxRuleCommand>
{
    public SaveTaxRuleCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(TaxRule.NameMaxLength);

        // HSN and SAC codes are 4 to 8 digits.
        RuleFor(command => command.HsnOrSacCode).Matches("^[0-9]{4,8}$").When(command => !string.IsNullOrWhiteSpace(command.HsnOrSacCode))
            .WithMessage("HSN or SAC code must be 4 to 8 digits.");
        RuleFor(command => command.RatePercent).InclusiveBetween(0m, TaxRule.MaxRateBasisPoints / 100m)
            .Must(rate => decimal.Round(rate, 2) == rate).WithMessage("GST rate can have at most two decimal places.");
        RuleFor(command => command.Treatment).IsInEnum();
        RuleFor(command => command.AppliesTo).IsInEnum();
    }
}

internal sealed class PreviewTaxQueryValidator : AbstractValidator<PreviewTaxQuery>
{
    public PreviewTaxQueryValidator() => RuleFor(query => query.AmountInPaise).InclusiveBetween(0, 100_000_000_000);
}

internal sealed class TaxRuleHandlers(ITaxRuleRepository taxRuleRepository, IUnitOfWork unitOfWork, HybridCache cache, TimeProvider timeProvider)
    : ICommandHandler<SaveTaxRuleCommand, TaxRuleResponse>,
      ICommandHandler<SetTaxRuleActiveCommand>,
      IQueryHandler<ListTaxRulesQuery, IReadOnlyList<TaxRuleResponse>>,
      IQueryHandler<PreviewTaxQuery, TaxPreviewResponse>
{
    public async Task<Result<TaxRuleResponse>> Handle(SaveTaxRuleCommand command, CancellationToken cancellationToken)
    {
        if (await taxRuleRepository.NameExistsAsync(command.Name.Trim(), command.Id, cancellationToken))
        {
            return TaxErrors.NameTaken;
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var basisPoints = (int)(command.RatePercent * 100m);
        var hsn = string.IsNullOrWhiteSpace(command.HsnOrSacCode) ? null : command.HsnOrSacCode;
        TaxRule rule;

        if (command.Id is { } id)
        {
            var existing = await taxRuleRepository.GetAsync(id, cancellationToken);
            if (existing is null)
            {
                return TaxErrors.NotFound;
            }

            var update = existing.Update(command.Name, hsn, basisPoints, command.Treatment, command.AppliesTo, nowUtc);
            if (update.IsFailure)
            {
                return update.Error;
            }

            rule = existing;
        }
        else
        {
            var created = TaxRule.Create(command.Name, hsn, basisPoints, command.Treatment, command.AppliesTo, nowUtc);
            if (created.IsFailure)
            {
                return created.Error;
            }

            rule = created.Value;
            taxRuleRepository.Add(rule);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.TaxRules, cancellationToken);
        return TaxRuleResponse.From(rule);
    }

    public async Task<Result> Handle(SetTaxRuleActiveCommand command, CancellationToken cancellationToken)
    {
        var rule = await taxRuleRepository.GetAsync(command.Id, cancellationToken);
        if (rule is null)
        {
            return TaxErrors.NotFound;
        }

        rule.SetActive(command.IsActive, timeProvider.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.TaxRules, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<TaxRuleResponse>>> Handle(ListTaxRulesQuery query, CancellationToken cancellationToken)
    {
        var rules = await cache.GetOrCreateAsync(
            $"tax-rules:{query.IncludeInactive}",
            async token => (await taxRuleRepository.ListAsync(query.IncludeInactive, token)).Select(TaxRuleResponse.From).ToArray(),
            tags: [CacheTags.TaxRules],
            cancellationToken: cancellationToken);

        return rules;
    }

    public async Task<Result<TaxPreviewResponse>> Handle(PreviewTaxQuery query, CancellationToken cancellationToken)
    {
        var rule = await taxRuleRepository.GetAsync(query.Id, cancellationToken);
        if (rule is null)
        {
            return TaxErrors.NotFound;
        }

        var breakdown = rule.Calculate(Money.FromValidated(query.AmountInPaise, Money.DefaultCurrency), query.IsInterState);

        return new TaxPreviewResponse(
            breakdown.TaxableValue.AmountInPaise,
            breakdown.Cgst.AmountInPaise,
            breakdown.Sgst.AmountInPaise,
            breakdown.Igst.AmountInPaise,
            breakdown.TotalTax.AmountInPaise,
            breakdown.Total.AmountInPaise,
            breakdown.RateBasisPoints / 100m);
    }
}
