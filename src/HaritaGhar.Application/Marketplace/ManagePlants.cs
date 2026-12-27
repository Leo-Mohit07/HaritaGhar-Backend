using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Partners;
using HaritaGhar.Application.Taxes;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.MasterData;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Taxes;

namespace HaritaGhar.Application.Marketplace;

public sealed record PlantInput(
    string Name,
    string? ScientificName,
    string Description,
    string Category,
    SunlightNeed Sunlight,
    WateringNeed Watering,
    long PriceInPaise,
    Guid? TaxRuleId,
    IReadOnlyList<string> PhotoUrls);

public sealed record CreatePlantCommand(PlantInput Plant, int StockQuantity) : ICommand<MyPlantResponse>;

public sealed record UpdatePlantCommand(Guid PlantId, PlantInput Plant) : ICommand<MyPlantResponse>;

public sealed record SetPlantStockCommand(Guid PlantId, int Quantity, int ExpectedCurrentQuantity) : ICommand<MyPlantResponse>;

public sealed record PublishPlantCommand(Guid PlantId) : ICommand<MyPlantResponse>;

public sealed record UnpublishPlantCommand(Guid PlantId) : ICommand<MyPlantResponse>;

public sealed record ArchivePlantCommand(Guid PlantId) : ICommand;

public sealed record ListMyPlantsQuery(PlantListingStatus? Status, int Page, int PageSize) : IQuery<PagedResponse<MyPlantResponse>>;

public sealed record GetMyPlantQuery(Guid PlantId) : IQuery<MyPlantResponse>;

// Sellers cannot reach the admin tax endpoints, but they need to pick a GST rule for each plant.
public sealed record ListPlantTaxRulesQuery : IQuery<IReadOnlyList<TaxRuleResponse>>;

internal sealed class PlantInputValidator : AbstractValidator<PlantInput>
{
    public PlantInputValidator()
    {
        RuleFor(input => input.Name).NotEmpty().MaximumLength(PlantListing.NameMaxLength);
        RuleFor(input => input.ScientificName).MaximumLength(PlantListing.NameMaxLength);
        RuleFor(input => input.Description).NotEmpty().MaximumLength(PlantListing.DescriptionMaxLength);
        RuleFor(input => input.Category).NotEmpty().MaximumLength(MasterItem.CodeMaxLength);
        RuleFor(input => input.Sunlight).IsInEnum();
        RuleFor(input => input.Watering).IsInEnum();
        RuleFor(input => input.PriceInPaise).InclusiveBetween(PlantListing.MinPriceInPaise, PlantListing.MaxPriceInPaise);
        RuleFor(input => input.TaxRuleId).NotEqual(Guid.Empty);
        RuleFor(input => input.PhotoUrls).NotNull().Must(urls => urls is null || urls.Count <= PlantListing.MaxPhotos)
            .WithMessage($"At most {PlantListing.MaxPhotos} photos are allowed.");
        RuleForEach(input => input.PhotoUrls).NotEmpty().HttpsUrl();
    }
}

internal sealed class CreatePlantCommandValidator : AbstractValidator<CreatePlantCommand>
{
    public CreatePlantCommandValidator()
    {
        RuleFor(command => command.Plant).NotNull().SetValidator(new PlantInputValidator());
        RuleFor(command => command.StockQuantity).InclusiveBetween(0, PlantListing.MaxStock);
    }
}

internal sealed class UpdatePlantCommandValidator : AbstractValidator<UpdatePlantCommand>
{
    public UpdatePlantCommandValidator() => RuleFor(command => command.Plant).NotNull().SetValidator(new PlantInputValidator());
}

internal sealed class SetPlantStockCommandValidator : AbstractValidator<SetPlantStockCommand>
{
    public SetPlantStockCommandValidator()
    {
        RuleFor(command => command.Quantity).InclusiveBetween(0, PlantListing.MaxStock);
        RuleFor(command => command.ExpectedCurrentQuantity).GreaterThanOrEqualTo(0);
    }
}

internal sealed class ListMyPlantsQueryValidator : AbstractValidator<ListMyPlantsQuery>
{
    public ListMyPlantsQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum();
        RuleFor(query => query.Page).InclusiveBetween(1, MarketplaceRules.MaxPage);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MarketplaceRules.MaxPageSize);
    }
}

// Everything a seller does with their own plants. The seller always comes from the token, and a plant
// that belongs to someone else is reported as not found so ids cannot be probed.
internal sealed class ManagePlantsHandlers(
    IPlantListingRepository plantRepository,
    IPlantQueries plantQueries,
    IPartnerRepository partnerRepository,
    ITaxRuleRepository taxRuleRepository,
    IMasterItemRepository masterItemRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<CreatePlantCommand, MyPlantResponse>,
      ICommandHandler<UpdatePlantCommand, MyPlantResponse>,
      ICommandHandler<SetPlantStockCommand, MyPlantResponse>,
      ICommandHandler<PublishPlantCommand, MyPlantResponse>,
      ICommandHandler<UnpublishPlantCommand, MyPlantResponse>,
      ICommandHandler<ArchivePlantCommand>,
      IQueryHandler<ListMyPlantsQuery, PagedResponse<MyPlantResponse>>,
      IQueryHandler<GetMyPlantQuery, MyPlantResponse>,
      IQueryHandler<ListPlantTaxRulesQuery, IReadOnlyList<TaxRuleResponse>>
{
    public async Task<Result<MyPlantResponse>> Handle(CreatePlantCommand command, CancellationToken cancellationToken)
    {
        var seller = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (seller is null)
        {
            return PartnerErrors.NotFound;
        }

        var allowed = seller.EnsureCanListPlants();
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var details = await ToDetailsAsync(command.Plant, cancellationToken);
        if (details.IsFailure)
        {
            return details.Error;
        }

        var plant = PlantListing.Create(seller.Id, details.Value, command.StockQuantity, Now);
        if (plant.IsFailure)
        {
            return plant.Error;
        }

        plantRepository.Add(plant.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return MyPlantResponse.From(plant.Value, seller);
    }

    public async Task<Result<MyPlantResponse>> Handle(UpdatePlantCommand command, CancellationToken cancellationToken)
    {
        var details = await ToDetailsAsync(command.Plant, cancellationToken);
        return details.IsFailure
            ? details.Error
            : await ChangeAsync(command.PlantId, (plant, _) => plant.Update(details.Value, Now), cancellationToken);
    }

    public Task<Result<MyPlantResponse>> Handle(SetPlantStockCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.PlantId, (plant, _) => plant.SetStock(command.Quantity, command.ExpectedCurrentQuantity, Now), cancellationToken);

    public Task<Result<MyPlantResponse>> Handle(PublishPlantCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.PlantId, (plant, seller) =>
        {
            var allowed = seller.EnsureCanPublishPlants();
            return allowed.IsFailure ? allowed : plant.Publish(Now);
        }, cancellationToken);

    public Task<Result<MyPlantResponse>> Handle(UnpublishPlantCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.PlantId, (plant, _) => plant.Unpublish(Now), cancellationToken);

    public async Task<Result> Handle(ArchivePlantCommand command, CancellationToken cancellationToken) =>
        await ChangeAsync(command.PlantId, (plant, _) =>
        {
            plant.Archive(Now);
            return Result.Success();
        }, cancellationToken);

    public async Task<Result<PagedResponse<MyPlantResponse>>> Handle(ListMyPlantsQuery query, CancellationToken cancellationToken)
    {
        var seller = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (seller is null)
        {
            return PartnerErrors.NotFound;
        }

        var page = await plantQueries.ListForSellerAsync(seller.Id, query.Status, query.Page, query.PageSize, cancellationToken);
        return new PagedResponse<MyPlantResponse>(
            [.. page.Items.Select(plant => MyPlantResponse.From(plant, seller))], page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<Result<MyPlantResponse>> Handle(GetMyPlantQuery query, CancellationToken cancellationToken)
    {
        var owned = await GetOwnedAsync(query.PlantId, cancellationToken);
        return owned.IsFailure ? owned.Error : MyPlantResponse.From(owned.Value.Plant, owned.Value.Seller);
    }

    public async Task<Result<IReadOnlyList<TaxRuleResponse>>> Handle(ListPlantTaxRulesQuery query, CancellationToken cancellationToken)
    {
        var rules = await taxRuleRepository.ListAsync(includeInactive: false, cancellationToken);
        return rules.Where(PlantListing.CanUse).Select(TaxRuleResponse.From).ToArray();
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    private async Task<Result<PlantDetails>> ToDetailsAsync(PlantInput input, CancellationToken cancellationToken)
    {
        if (await masterItemRepository.GetAsync(MasterList.PlantCategories, input.Category, cancellationToken) is not PlantCategory category)
        {
            return PlantErrors.CategoryNotFound;
        }

        TaxRule? taxRule = null;
        if (input.TaxRuleId is { } taxRuleId)
        {
            taxRule = await taxRuleRepository.GetAsync(taxRuleId, cancellationToken);
            if (taxRule is null)
            {
                return TaxErrors.NotFound;
            }
        }

        var price = Money.Create(input.PriceInPaise);
        if (price.IsFailure)
        {
            return price.Error;
        }

        return new PlantDetails(
            input.Name,
            input.ScientificName,
            input.Description,
            category,
            input.Sunlight,
            input.Watering,
            price.Value,
            taxRule,
            input.PhotoUrls);
    }

    private async Task<Result<(PlantListing Plant, Partner Seller)>> GetOwnedAsync(Guid plantId, CancellationToken cancellationToken)
    {
        var seller = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (seller is null)
        {
            return PartnerErrors.NotFound;
        }

        var plant = await plantRepository.GetAsync(plantId, cancellationToken);
        return plant is null || plant.PartnerId != seller.Id ? PlantErrors.NotFound : (plant, seller);
    }

    private async Task<Result<MyPlantResponse>> ChangeAsync(
        Guid plantId, Func<PlantListing, Partner, Result> change, CancellationToken cancellationToken)
    {
        var owned = await GetOwnedAsync(plantId, cancellationToken);
        if (owned.IsFailure)
        {
            return owned.Error;
        }

        var (plant, seller) = owned.Value;
        var allowed = seller.EnsureCanListPlants();
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var result = change(plant, seller);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return MyPlantResponse.From(plant, seller);
    }
}
