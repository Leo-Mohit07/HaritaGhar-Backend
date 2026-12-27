using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.MasterData;

public static class MasterDataErrors
{
    public static readonly Error NotFound = Error.NotFound("MasterData.NotFound", "This entry does not exist.");

    public static readonly Error CodeTaken = Error.Conflict("MasterData.CodeTaken", "This list already has an entry with that code.");

    public static Error InvalidGroup(IReadOnlyList<string> allowed) => Error.Validation(
        "MasterData.InvalidGroup",
        allowed.Count == 0 ? "This list has no groups, so leave the group empty." : $"Group must be one of: {string.Join(", ", allowed)}.");
}
