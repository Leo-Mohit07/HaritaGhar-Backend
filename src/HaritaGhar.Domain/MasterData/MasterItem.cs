using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.MasterData;

// One entry in a list that admins maintain, such as a unit or an equipment type. Every list has the same
// shape, so the rules live here once, but each list keeps its own table so that other tables can point a
// foreign key at exactly the list they mean.
public abstract class MasterItem : AggregateRoot
{
    public const int CodeMaxLength = 50;
    public const int NameMaxLength = 150;
    public const int GroupMaxLength = 30;
    public const int ImageUrlMaxLength = 1000;
    public const int MaxSortOrder = 100_000;

    // The code is what other records store and what the apps match on, so it can never change. The name
    // is only ever shown to people and is free to change.
    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    // Names in other languages, keyed by two letter language code such as "hi" or "mr".
    public IReadOnlyDictionary<string, string> Translations { get; private set; } = new Dictionary<string, string>();

    // Splits a long list into sections, for example reasons for cancelling and reasons for refunding.
    public string? Group { get; private set; }

    public string? ImageUrl { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<MasterItem> Create(MasterList list, string code, MasterItemDetails details, DateTime nowUtc)
    {
        MasterItem item = list switch
        {
            MasterList.PlantCategories => new PlantCategory(),
            MasterList.Units => new Unit(),
            MasterList.EquipmentTypes => new EquipmentType(),
            MasterList.WorkerSkills => new WorkerSkill(),
            MasterList.CareServices => new CareService(),
            MasterList.LandTypes => new LandType(),
            MasterList.SoilTypes => new SoilType(),
            MasterList.Crops => new Crop(),
            MasterList.Reasons => new Reason(),
            _ => throw new ArgumentOutOfRangeException(nameof(list), list, "Unknown master list.")
        };

        item.Code = code.Trim();
        item.IsActive = true;
        item.CreatedAtUtc = nowUtc;

        var updated = item.Update(details, nowUtc);
        return updated.IsFailure ? updated.Error : item;
    }

    public Result Update(MasterItemDetails details, DateTime nowUtc)
    {
        var group = string.IsNullOrWhiteSpace(details.Group) ? null : details.Group.Trim();
        if (!IsValidGroup(group))
        {
            return MasterDataErrors.InvalidGroup(AllowedGroups);
        }

        Name = details.Name.Trim();
        Translations = details.Translations.ToDictionary(entry => entry.Key.ToLowerInvariant(), entry => entry.Value.Trim());
        Group = group;
        ImageUrl = details.ImageUrl;
        SortOrder = details.SortOrder;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    // Entries are hidden rather than deleted, because existing records still show their name.
    public void SetActive(bool isActive, DateTime nowUtc)
    {
        IsActive = isActive;
        UpdatedAtUtc = nowUtc;
    }

    // Empty for lists that have no sections.
    protected abstract IReadOnlyList<string> AllowedGroups { get; }

    private bool IsValidGroup(string? group) =>
        AllowedGroups.Count == 0 ? group is null : group is not null && AllowedGroups.Contains(group);

    protected MasterItem()
        : base(Guid.CreateVersion7())
    {
    }
}

public sealed record MasterItemDetails(
    string Name,
    IReadOnlyDictionary<string, string> Translations,
    string? Group,
    string? ImageUrl,
    int SortOrder);
