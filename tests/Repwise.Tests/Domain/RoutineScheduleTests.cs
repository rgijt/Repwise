using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class RoutineScheduleTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid(), X = Guid.NewGuid();
    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    /// <summary>Pattern A, B, rest, C from 1 Dec 2026.</summary>
    private static Routine R(DateOnly? start = null, DateOnly? end = null, params RoutineDayChange[] changes) => new()
    {
        Id = Guid.NewGuid(),
        Name = "PPL",
        StartDate = start ?? D(12, 1),
        EndDate = end,
        Days = [A, B, null, C],
        Changes = changes,
    };

    private static RoutineDayChange Trade(DateOnly a, DateOnly b) => new(a, DayChangeKind.Trade, OtherDate: b);
    private static RoutineDayChange[] TradePair(DateOnly a, DateOnly b) => [Trade(a, b), Trade(b, a)];

    [Fact]
    public void Resolve_BeforeStart_IsNull() => Assert.Null(RoutineSchedule.Resolve(R(), D(11, 30)));

    [Fact]
    public void Resolve_AfterEnd_IsNull() => Assert.Null(RoutineSchedule.Resolve(R(end: D(12, 10)), D(12, 11)));

    [Fact]
    public void Resolve_OnEndDate_IsIncluded()
    {
        var day = RoutineSchedule.Resolve(R(end: D(12, 10)), D(12, 10));
        Assert.NotNull(day);
        Assert.Equal(2, day.DayNumber);
    }

    [Fact]
    public void Resolve_Draft_IsNull()
    {
        var draft = R() with { StartDate = null };
        Assert.Null(RoutineSchedule.Resolve(draft, D(12, 1)));
    }

    [Fact]
    public void Resolve_NoDays_IsNull()
    {
        var empty = R() with { Days = [] };
        Assert.Null(RoutineSchedule.Resolve(empty, D(12, 1)));
    }

    [Fact]
    public void Resolve_StartDate_IsDay1()
    {
        var day = RoutineSchedule.Resolve(R(), D(12, 1))!;
        Assert.Equal(new RoutineDay(D(12, 1), 1, RoutineDayKind.Train, A, false), day);
    }

    [Fact]
    public void Resolve_Cycles()
    {
        var r = R();
        var rest = RoutineSchedule.Resolve(r, D(12, 3))!;
        Assert.Equal(RoutineDayKind.Rest, rest.Kind);
        Assert.Null(rest.PlanId);
        Assert.Equal(3, rest.DayNumber);

        var again = RoutineSchedule.Resolve(r, D(12, 5))!;
        Assert.Equal((RoutineDayKind.Train, A, 1), (again.Kind, again.PlanId, again.DayNumber));

        var far = RoutineSchedule.Resolve(r, D(12, 1).AddDays(1600))!;
        Assert.Equal((A, 1), (far.PlanId, far.DayNumber));
    }

    [Fact]
    public void Resolve_Skip_KeepsBasePlan()
    {
        var day = RoutineSchedule.Resolve(R(changes: new RoutineDayChange(D(12, 2), DayChangeKind.Skip)), D(12, 2))!;
        Assert.Equal(new RoutineDay(D(12, 2), 2, RoutineDayKind.Skipped, B, true), day);
    }

    [Fact]
    public void Resolve_ReplaceWithPlan()
    {
        var day = RoutineSchedule.Resolve(R(changes: new RoutineDayChange(D(12, 3), DayChangeKind.Replace, X)), D(12, 3))!;
        Assert.Equal(new RoutineDay(D(12, 3), 3, RoutineDayKind.Train, X, true), day);
    }

    [Fact]
    public void Resolve_ReplaceWithRest()
    {
        var day = RoutineSchedule.Resolve(R(changes: new RoutineDayChange(D(12, 1), DayChangeKind.Replace)), D(12, 1))!;
        Assert.Equal(new RoutineDay(D(12, 1), 1, RoutineDayKind.Rest, null, true), day);
    }

    [Fact]
    public void Resolve_Trade_SwapsBaseDays()
    {
        var r = R(changes: TradePair(D(12, 2), D(12, 3)));
        Assert.Equal(new RoutineDay(D(12, 2), 2, RoutineDayKind.Rest, null, true), RoutineSchedule.Resolve(r, D(12, 2)));
        Assert.Equal(new RoutineDay(D(12, 3), 3, RoutineDayKind.Train, B, true), RoutineSchedule.Resolve(r, D(12, 3)));
    }

    [Fact]
    public void Resolve_Trade_UsesBaseNotResolved()
    {
        // 12-03 is traded with 12-02 and the other side's own change is a trade too: no chaining, base day is used.
        var r = R(changes: [.. TradePair(D(12, 2), D(12, 3)), new RoutineDayChange(D(12, 4), DayChangeKind.Replace, X)]);
        Assert.Equal(RoutineDayKind.Rest, RoutineSchedule.Resolve(r, D(12, 2))!.Kind);
        Assert.Equal(B, RoutineSchedule.Resolve(r, D(12, 3))!.PlanId);
        Assert.Equal(X, RoutineSchedule.Resolve(r, D(12, 4))!.PlanId);
    }

    [Fact]
    public void Resolve_TradeWithDateOutsideRange_IsIgnored()
    {
        var r = R(end: D(12, 2), changes: TradePair(D(12, 2), D(12, 3)));
        Assert.Equal(new RoutineDay(D(12, 2), 2, RoutineDayKind.Train, B, false), RoutineSchedule.Resolve(r, D(12, 2)));
    }

    [Fact]
    public void Resolve_ChangeOutsideRange_DoesNotAffectOthers()
    {
        var r = R(changes: new RoutineDayChange(D(11, 30), DayChangeKind.Replace, X));
        Assert.Null(RoutineSchedule.Resolve(r, D(11, 30)));
        Assert.Equal(new RoutineDay(D(12, 1), 1, RoutineDayKind.Train, A, false), RoutineSchedule.Resolve(r, D(12, 1)));
    }

    [Fact]
    public void Overlaps()
    {
        var first = R(D(12, 1), D(12, 10));
        Assert.True(RoutineSchedule.Overlaps(first, R(D(12, 10), D(12, 20))));
        Assert.False(RoutineSchedule.Overlaps(first, R(D(12, 11))));
        Assert.True(RoutineSchedule.Overlaps(R(D(12, 1)), R(D(3, 1, 2030), D(3, 2, 2030))));
        Assert.True(RoutineSchedule.Overlaps(R(D(12, 11)), first with { EndDate = null }));
        Assert.False(RoutineSchedule.Overlaps(first, R() with { StartDate = null }));
    }

    [Fact]
    public void Status()
    {
        var today = D(12, 18);
        Assert.Equal(RoutineStatus.Draft, RoutineSchedule.Status(R() with { StartDate = null }, today));
        Assert.Equal(RoutineStatus.Upcoming, RoutineSchedule.Status(R(D(1, 1, 2027)), today));
        Assert.Equal(RoutineStatus.Active, RoutineSchedule.Status(R(D(12, 1)), today));
        Assert.Equal(RoutineStatus.Active, RoutineSchedule.Status(R(D(12, 1), D(12, 18)), today));
        Assert.Equal(RoutineStatus.Ended, RoutineSchedule.Status(R(D(11, 1), D(11, 30)), today));
    }

    [Fact]
    public void Current_PrefersActive_ThenEarliestUpcoming()
    {
        var today = D(12, 18);
        var ended = R(D(11, 1), D(11, 30));
        var active = R(D(12, 1), D(12, 31));
        var later = R(D(3, 1, 2027));
        var sooner = R(D(1, 1, 2027), D(2, 1, 2027));

        Assert.Same(active, RoutineSchedule.Current([ended, later, active, sooner], today));
        Assert.Same(active, RoutineSchedule.ActiveOn([ended, later, active, sooner], today));
        Assert.Same(sooner, RoutineSchedule.Current([ended, later, sooner], today));
        Assert.Null(RoutineSchedule.ActiveOn([ended, later, sooner], today));
        Assert.Null(RoutineSchedule.Current([ended], today));
    }
}
