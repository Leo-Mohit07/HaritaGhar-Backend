using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Partners;

// One block of time a partner is normally available, for example Monday 08:00 to 13:00. ZigoNow tracked
// a live online flag and GPS pings for on-demand dispatch; gardeners, farm workers and equipment owners
// are booked ahead of time, so a weekly timetable is what scheduling actually needs.
public sealed class WorkingHours : ValueObject
{
    private WorkingHours(DayOfWeek day, TimeOnly start, TimeOnly end)
    {
        Day = day;
        Start = start;
        End = end;
    }

    // Needed by EF Core when reading the JSON column back.
    private WorkingHours()
    {
    }

    public DayOfWeek Day { get; private set; }

    public TimeOnly Start { get; private set; }

    public TimeOnly End { get; private set; }

    public static Result<WorkingHours> Create(DayOfWeek day, TimeOnly start, TimeOnly end)
    {
        if (!Enum.IsDefined(day))
        {
            return PartnerErrors.InvalidWorkingHours;
        }

        // Overnight shifts are entered as two blocks (until midnight, then from midnight) so every block
        // can be compared within a single day.
        if (end <= start)
        {
            return PartnerErrors.InvalidWorkingHours;
        }

        return new WorkingHours(day, start, end);
    }

    public bool Overlaps(WorkingHours other) => Day == other.Day && Start < other.End && other.Start < End;

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return Day;
        yield return Start;
        yield return End;
    }
}
