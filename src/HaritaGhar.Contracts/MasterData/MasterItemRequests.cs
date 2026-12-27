namespace HaritaGhar.Contracts.MasterData;

// Translations holds the name in other languages, for example { "hi": "ट्रैक्टर" }. Group is required for
// lists that are split into sections, such as units and reasons, and must be empty for the others.
public sealed record SaveMasterItemRequest(
    string Name,
    IReadOnlyDictionary<string, string>? Translations,
    string? Group,
    string? ImageUrl,
    int SortOrder);

public sealed record CreateMasterItemRequest(string Code, SaveMasterItemRequest Item);

public sealed record SetMasterItemActiveRequest(bool IsActive);
