using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Locations;

// Admin-managed list of where HaritaGhar operates. Ported from ZigoNow's State/City tree without the
// zone and cluster layers, which only made sense for minute-level dispatch of assistants.
public sealed class State : AggregateRoot
{
    public const int NameMaxLength = 100;
    public const int CodeMaxLength = 5;

    private State(Guid id, string name, string code)
        : base(id)
    {
        Name = name;
        Code = code;
        IsActive = true;
    }

    private State()
    {
    }

    public string Name { get; private set; } = string.Empty;

    // Short code such as "MH", used in URLs and reports.
    public string Code { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public static State Create(string name, string code) =>
        new(Guid.CreateVersion7(), name.Trim(), code.Trim().ToUpperInvariant());

    public void SetActive(bool isActive) => IsActive = isActive;
}
