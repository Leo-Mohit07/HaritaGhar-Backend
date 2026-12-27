using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Locations;

// Everyone in India lives in a district, including farmers far from any city, so it is the level that
// ties a village's PIN code to a state.
public sealed class District : AggregateRoot
{
    public const int NameMaxLength = 100;

    private District(Guid id, Guid stateId, string name, int? lgdCode)
        : base(id)
    {
        StateId = stateId;
        Name = name;
        LgdCode = lgdCode;
    }

    private District()
    {
    }

    public Guid StateId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    // The government's own number in its Local Government Directory. Names get respelled, this does not.
    public int? LgdCode { get; private set; }

    public static District Create(Guid stateId, string name, int? lgdCode) =>
        new(Guid.CreateVersion7(), stateId, name.Trim(), lgdCode);

    public void Rename(string name) => Name = name.Trim();
}
