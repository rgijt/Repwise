namespace Repwise.Core.Domain;

/// <summary>
/// A repeating pattern of plan and rest days, counted from <see cref="StartDate"/>.
/// Without a start date it is a draft and never active.
/// </summary>
public sealed record Routine : Entity
{
    public required string Name { get; init; }
    public DateOnly? StartDate { get; init; }
    /// <summary>Inclusive. Null means the routine runs indefinitely.</summary>
    public DateOnly? EndDate { get; init; }
    /// <summary>The cycle, in order. A plan id is a training day, null a rest day. A plan may appear more than once.</summary>
    public IReadOnlyList<Guid?> Days { get; init; } = [];
    /// <summary>Changes to single dates. At most one per date; a trade is two entries pointing at each other.</summary>
    public IReadOnlyList<RoutineDayChange> Changes { get; init; } = [];
}

public enum DayChangeKind { Skip, Replace, Trade }

/// <summary>
/// One date's change. <see cref="PlanId"/> is for Replace only (null = rest);
/// <see cref="OtherDate"/> is for Trade only.
/// </summary>
public sealed record RoutineDayChange(DateOnly Date, DayChangeKind Kind, Guid? PlanId = null, DateOnly? OtherDate = null);

public enum RoutineDayKind { Train, Rest, Skipped }

/// <summary>
/// What a date holds. <see cref="DayNumber"/> is the 1-based position of the date in the cycle.
/// For a skipped day, <see cref="PlanId"/> is the plan that was skipped (null if it was a rest day).
/// </summary>
public sealed record RoutineDay(DateOnly Date, int DayNumber, RoutineDayKind Kind, Guid? PlanId, bool IsChanged);

public enum RoutineStatus { Draft, Upcoming, Active, Ended }
