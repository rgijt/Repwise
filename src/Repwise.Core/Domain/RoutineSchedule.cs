namespace Repwise.Core.Domain;

/// <summary>Works out what a routine holds on a date. The only place that logic lives.</summary>
public static class RoutineSchedule
{
    /// <summary>True when the routine is scheduled, has days, and the date is inside its range.</summary>
    public static bool Covers(Routine r, DateOnly date) =>
        r.StartDate is { } start && r.Days.Count > 0 && date >= start && (r.EndDate is not { } end || date <= end);

    public static RoutineDay? Resolve(Routine r, DateOnly date)
    {
        if (!Covers(r, date)) return null;

        var index = BaseIndex(r, date);
        var basePlan = r.Days[index];
        var number = index + 1;
        var change = r.Changes.FirstOrDefault(c => c.Date == date);

        switch (change?.Kind)
        {
            case DayChangeKind.Skip:
                return new RoutineDay(date, number, RoutineDayKind.Skipped, basePlan, true);
            case DayChangeKind.Replace:
                return Day(date, number, change.PlanId, true);
            default:
                return Day(date, number, basePlan, false);
        }
    }

    /// <summary>
    /// The training days from start to end, with skipped and replaced dates applied.
    /// Null without an end date: the routine has no fixed number of days.
    /// </summary>
    public static IEnumerable<RoutineDay>? TrainingDays(Routine r)
    {
        if (r.EndDate is not { } end) return null;
        if (r.StartDate is not { } start) return [];
        return Enumerable.Range(0, Math.Max(end.DayNumber - start.DayNumber + 1, 0))
            .Select(i => Resolve(r, start.AddDays(i)))
            .OfType<RoutineDay>()
            .Where(d => d.Kind == RoutineDayKind.Train);
    }

    /// <summary>How many workouts the routine holds from start to end; null without an end date.</summary>
    public static int? ExpectedWorkouts(Routine r) => TrainingDays(r)?.Count();

    public static bool Overlaps(Routine a, Routine b)
    {
        if (a.StartDate is not { } aStart || b.StartDate is not { } bStart) return false;
        var aEnd = a.EndDate ?? DateOnly.MaxValue;
        var bEnd = b.EndDate ?? DateOnly.MaxValue;
        return aStart <= bEnd && bStart <= aEnd;
    }

    public static RoutineStatus Status(Routine r, DateOnly today) => r switch
    {
        { StartDate: null } => RoutineStatus.Draft,
        { StartDate: { } start } when start > today => RoutineStatus.Upcoming,
        { EndDate: { } end } when end < today => RoutineStatus.Ended,
        _ => RoutineStatus.Active,
    };

    /// <summary>The routine that covers the date, if any.</summary>
    public static Routine? ActiveOn(IEnumerable<Routine> routines, DateOnly date) =>
        routines.FirstOrDefault(r => Covers(r, date));

    /// <summary>The active routine, else the upcoming one that starts first.</summary>
    public static Routine? Current(IEnumerable<Routine> routines, DateOnly today)
    {
        var list = routines.ToList();
        return ActiveOn(list, today)
            ?? list.Where(r => r.Days.Count > 0 && Status(r, today) == RoutineStatus.Upcoming)
                   .OrderBy(r => r.StartDate)
                   .FirstOrDefault();
    }

    private static int BaseIndex(Routine r, DateOnly date) =>
        (date.DayNumber - r.StartDate!.Value.DayNumber) % r.Days.Count;

    private static RoutineDay Day(DateOnly date, int number, Guid? planId, bool changed) =>
        new(date, number, planId is null ? RoutineDayKind.Rest : RoutineDayKind.Train, planId, changed);
}
