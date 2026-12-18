using Repwise.Core.Domain;
using Repwise.Core.Logging;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Logging;

public class RecentSetsTests
{
    private static readonly Guid Bench = Guid.NewGuid();
    private static readonly DateTimeOffset Today = new(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);
    private static readonly Workout Current = W(Today) with { EndedAt = null };

    [Fact]
    public void ReturnsThreeNewestWorkingSets_AcrossWorkouts()
    {
        var older = W(Today.AddDays(-6));
        var newer = W(Today.AddDays(-3));
        WorkoutSet[] sets =
        [
            S(70, 10, workout: older.Id, exercise: Bench, order: 1),
            S(72.5m, 9, workout: older.Id, exercise: Bench, order: 2),
            S(80, 8, workout: newer.Id, exercise: Bench, order: 1),
            S(80, 7, workout: newer.Id, exercise: Bench, order: 2),
        ];

        var recent = RecentSets.For(Bench, Current, [Current, older, newer], sets);

        Assert.Equal([(80m, 7), (80m, 8), (72.5m, 9)], recent.Select(r => (r.Set.WeightKg, r.Set.Reps)));
        Assert.Equal([newer.StartedAt, newer.StartedAt, older.StartedAt], recent.Select(r => r.Date));
    }

    [Fact]
    public void LeavesOutWarmups_CurrentAndLaterWorkouts_AndDeleted()
    {
        var earlier = W(Today.AddDays(-2));
        var deleted = W(Today.AddDays(-1), deleted: true);
        var later = W(Today.AddDays(1));
        WorkoutSet[] sets =
        [
            S(60, 12, warmup: true, workout: earlier.Id, exercise: Bench, order: 2),
            S(80, 8, workout: earlier.Id, exercise: Bench, order: 1),
            S(80, 5, workout: earlier.Id, exercise: Bench, order: 3) with { DeletedAt = Today },
            S(85, 6, workout: deleted.Id, exercise: Bench),
            S(90, 6, workout: later.Id, exercise: Bench),
            S(95, 6, workout: Current.Id, exercise: Bench),
            S(100, 6, workout: earlier.Id, exercise: Guid.NewGuid()),
        ];

        var recent = RecentSets.For(Bench, Current, [Current, earlier, deleted, later], sets);

        Assert.Equal([(80m, 8)], recent.Select(r => (r.Set.WeightKg, r.Set.Reps)));
    }

    [Fact]
    public void NeverDone_IsEmpty() =>
        Assert.Empty(RecentSets.For(Bench, Current, [Current], []));
}
