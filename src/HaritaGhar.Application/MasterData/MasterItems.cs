using FluentValidation;
using HaritaGhar.Application.Abstractions.Caching;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Partners;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.MasterData;
using Microsoft.Extensions.Caching.Hybrid;

namespace HaritaGhar.Application.MasterData;

public sealed record MasterItemResponse(
    string Code,
    string Name,
    IReadOnlyDictionary<string, string> Translations,
    string? Group,
    string? ImageUrl,
    int SortOrder,
    bool IsActive)
{
    public static MasterItemResponse From(MasterItem item) =>
        new(item.Code, item.Name, item.Translations, item.Group, item.ImageUrl, item.SortOrder, item.IsActive);
}

public sealed record MasterItemInput(
    string Name,
    IReadOnlyDictionary<string, string> Translations,
    string? Group,
    string? ImageUrl,
    int SortOrder);

public sealed record ListMasterItemsQuery(MasterList List, bool IncludeInactive) : IQuery<IReadOnlyList<MasterItemResponse>>;

public sealed record CreateMasterItemCommand(MasterList List, string Code, MasterItemInput Item) : ICommand<MasterItemResponse>;

public sealed record UpdateMasterItemCommand(MasterList List, string Code, MasterItemInput Item) : ICommand<MasterItemResponse>;

public sealed record SetMasterItemActiveCommand(MasterList List, string Code, bool IsActive) : ICommand;

internal sealed class MasterItemInputValidator : AbstractValidator<MasterItemInput>
{
    private const int MaxLanguages = 30;

    public MasterItemInputValidator()
    {
        RuleFor(input => input.Name).NotEmpty().MaximumLength(MasterItem.NameMaxLength);
        RuleFor(input => input.Group).MaximumLength(MasterItem.GroupMaxLength);
        RuleFor(input => input.ImageUrl).MaximumLength(MasterItem.ImageUrlMaxLength).HttpsUrl();
        RuleFor(input => input.SortOrder).InclusiveBetween(0, MasterItem.MaxSortOrder);
        RuleFor(input => input.Translations).Cascade(CascadeMode.Stop).NotNull()
            .Must(names => names.Count <= MaxLanguages).WithMessage($"At most {MaxLanguages} languages are allowed.")
            .Must(names => names.Keys.All(IsLanguageCode)).WithMessage("Use two letter language codes such as \"hi\" or \"mr\".")
            .Must(names => names.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() == names.Count).WithMessage("Give each language once.")
            .Must(names => names.Values.All(name => !string.IsNullOrWhiteSpace(name) && name.Length <= MasterItem.NameMaxLength))
            .WithMessage($"Each translated name needs 1 to {MasterItem.NameMaxLength} characters.");
    }

    private static bool IsLanguageCode(string code) => code.Length == 2 && code.All(char.IsAsciiLetter);
}

internal sealed class ListMasterItemsQueryValidator : AbstractValidator<ListMasterItemsQuery>
{
    public ListMasterItemsQueryValidator() => RuleFor(query => query.List).IsInEnum();
}

internal sealed class CreateMasterItemCommandValidator : AbstractValidator<CreateMasterItemCommand>
{
    public CreateMasterItemCommandValidator()
    {
        RuleFor(command => command.List).IsInEnum();
        RuleFor(command => command.Code).NotEmpty().MaximumLength(MasterItem.CodeMaxLength).Matches("^[A-Z][A-Za-z0-9]*$")
            .WithMessage("Code must start with a capital letter and use only letters and digits, for example \"PowerTiller\".");
        RuleFor(command => command.Item).NotNull().SetValidator(new MasterItemInputValidator());
    }
}

internal sealed class UpdateMasterItemCommandValidator : AbstractValidator<UpdateMasterItemCommand>
{
    public UpdateMasterItemCommandValidator()
    {
        RuleFor(command => command.List).IsInEnum();
        RuleFor(command => command.Item).NotNull().SetValidator(new MasterItemInputValidator());
    }
}

internal sealed class SetMasterItemActiveCommandValidator : AbstractValidator<SetMasterItemActiveCommand>
{
    public SetMasterItemActiveCommandValidator() => RuleFor(command => command.List).IsInEnum();
}

internal sealed class MasterItemHandlers(IMasterItemRepository masterItemRepository, IUnitOfWork unitOfWork, HybridCache cache, TimeProvider timeProvider)
    : IQueryHandler<ListMasterItemsQuery, IReadOnlyList<MasterItemResponse>>,
      ICommandHandler<CreateMasterItemCommand, MasterItemResponse>,
      ICommandHandler<UpdateMasterItemCommand, MasterItemResponse>,
      ICommandHandler<SetMasterItemActiveCommand>
{
    public async Task<Result<IReadOnlyList<MasterItemResponse>>> Handle(ListMasterItemsQuery query, CancellationToken cancellationToken)
    {
        var items = await cache.GetOrCreateAsync(
            $"master-data:{query.List}:{query.IncludeInactive}",
            async token => (await masterItemRepository.ListAsync(query.List, query.IncludeInactive, token)).Select(MasterItemResponse.From).ToArray(),
            tags: [CacheTags.MasterData],
            cancellationToken: cancellationToken);

        return items;
    }

    public async Task<Result<MasterItemResponse>> Handle(CreateMasterItemCommand command, CancellationToken cancellationToken)
    {
        if (await masterItemRepository.GetAsync(command.List, command.Code, cancellationToken) is not null)
        {
            return MasterDataErrors.CodeTaken;
        }

        var item = MasterItem.Create(command.List, command.Code, ToDetails(command.Item), Now);
        if (item.IsFailure)
        {
            return item.Error;
        }

        masterItemRepository.Add(item.Value);
        await SaveAsync(cancellationToken);
        return MasterItemResponse.From(item.Value);
    }

    public async Task<Result<MasterItemResponse>> Handle(UpdateMasterItemCommand command, CancellationToken cancellationToken)
    {
        var item = await masterItemRepository.GetAsync(command.List, command.Code, cancellationToken);
        if (item is null)
        {
            return MasterDataErrors.NotFound;
        }

        var updated = item.Update(ToDetails(command.Item), Now);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await SaveAsync(cancellationToken);
        return MasterItemResponse.From(item);
    }

    public async Task<Result> Handle(SetMasterItemActiveCommand command, CancellationToken cancellationToken)
    {
        var item = await masterItemRepository.GetAsync(command.List, command.Code, cancellationToken);
        if (item is null)
        {
            return MasterDataErrors.NotFound;
        }

        item.SetActive(command.IsActive, Now);
        await SaveAsync(cancellationToken);
        return Result.Success();
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    private static MasterItemDetails ToDetails(MasterItemInput input) =>
        new(input.Name, input.Translations, input.Group, input.ImageUrl, input.SortOrder);

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.MasterData, cancellationToken);
    }
}
