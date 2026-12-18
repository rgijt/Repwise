using Repwise.Core.Domain;
using Repwise.Core.Logging;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Logging;

public class ExerciseLogTests
{
    private static readonly Guid Dips = Guid.NewGuid();
    private static readonly DateTimeOffset Today = new(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EverySet_GroupedByWorkout_NewestWorkoutFirst_SetsInOrder()
    {
        var older = W(Today.AddDays(-7));
        var newer = W(Today.AddDays(-3));
        WorkoutSet[] sets =
        [
            S(10, 6, workout: newer.Id, exercise: Dips, order: 3),
            S(0, 10, warmup: true, workout: newer.Id, exercise: Dips, order: 1),
            S(10, 8, workout: newer.Id, exercise: Dips, order: 2),
            S(5, 8, workout: older.Id, exercise: Dips, order: 1),
        ];

        var log = ExerciseLog.For(Dips, [older, newer], sets);

        Assert.Equal([newer.Id, older.Id], log.Select(l => l.Workout.Id));
        Assert.Equal([(0m, 10, true), (10m, 8, false), (10m, 6, false)], log[0].Sets.Select(s => (s.WeightKg, s.Reps, s.IsWarmup)));
        Assert.Single(log[1].Sets);
    }

    [Fact]
    public void LeavesOutDeleted_OtherExercises_AndWorkoutsWithoutThisExercise()
    {
        var kept = W(Today.AddDays(-2));
        var deleted = W(Today.AddDays(-1), deleted: true);
        var other = W(Today.AddDays(-4));
        WorkoutSet[] sets =
        [
            S(10, 8, workout: kept.Id, exercise: Dips, order: 1),
            S(10, 5, workout: kept.Id, exercise: Dips, order: 2) with { DeletedAt = Today },
            S(10, 8, workout: deleted.Id, exercise: Dips),
            S(80, 8, workout: other.Id, exercise: Guid.NewGuid()),
        ];

        var log = ExerciseLog.For(Dips, [kept, deleted, other], sets);

        var session = Assert.Single(log);
        Assert.Equal(kept.Id, session.Workout.Id);
        Assert.Equal([(10m, 8)], session.Sets.Select(s => (s.WeightKg, s.Reps)));
    }

    [Fact]
    public void NeverDone_IsEmpty() => Assert.Empty(ExerciseLog.For(Dips, [W(Today)], []));
}
