using Repwise.Core.Domain;
using Repwise.Core.Metrics;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Metrics;

public class ExerciseProgressTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);

    private static Exercise Ex(Equipment eq = Equipment.Barbell, bool lowerIsBetter = false) =>
        new() { Id = Guid.NewGuid(), Name = "X", Equipment = eq, LowerIsBetter = lowerIsBetter };

    /// <summary>Builds workouts (one per day) with the given sets for the exercise.</summary>
    private static (List<Workout> workouts, List<WorkoutSet> sets) History(Exercise ex, params WorkoutSet[][] sessions)
    {
        var workouts = new List<Workout>();
        var sets = new List<WorkoutSet>();
        for (var i = 0; i < sessions.Length; i++)
        {
            var w = W(Day1.AddDays(i * 7));
            workouts.Add(w);
            sets.AddRange(sessions[i].Select((s, n) => s with { WorkoutId = w.Id, ExerciseId = ex.Id, Order = n + 1 }));
        }
        return (workouts, sets);
    }

    [Fact]
    public void Weighted_OneEntryPerWorkout_OldestFirst_WithBestSetAndChange()
    {
        var ex = Ex();
        var (workouts, sets) = History(ex,
            [S(80, 8), S(80, 8)],
            [S(40, 10, warmup: true), S(85, 6), S(80, 8)]);

        var progress = ExerciseProgress.Build(ex, workouts, sets);

        Assert.Equal(2, progress.Count);
        var s2 = progress[1];
        Assert.Equal(workouts[1].Id, s2.WorkoutId);
        Assert.Equal((85m, 6), (s2.BestSet.WeightKg, s2.BestSet.Reps));
        Assert.Equal(102m, s2.BestScore);
        Assert.Equal(85m, s2.HeaviestKg);
        Assert.Equal(1150m, s2.VolumeKg);
        Assert.Equal(2, s2.WorkingSets.Count);
        Assert.Equal(0.67m, Math.Round(s2.ChangeFromPrevious!.Value, 2));
        Assert.True(s2.IsImprovement);
        Assert.Equal(PrimaryMetric.Score, s2.Metric);
    }

    [Fact]
    public void Bodyweight_PullUps_2Then4_IsRepsImprovement()
    {
        var ex = Ex(Equipment.Bodyweight);
        var (workouts, sets) = History(ex, [S(0, 2)], [S(0, 4)]);

        var progress = ExerciseProgress.Build(ex, workouts, sets);

        Assert.All(progress, p => Assert.Equal(PrimaryMetric.Reps, p.Metric));
        Assert.Equal([2m, 4m], progress.Select(p => p.PrimaryValue));
        Assert.Equal(2m, progress[1].ChangeFromPrevious);
        Assert.True(progress[1].IsImprovement);
        Assert.True(progress[1].HasPr);
        Assert.False(progress[0].HasPr);
    }

    [Fact]
    public void Bodyweight_MixedSession_FillsBothLines()
    {
        var ex = Ex(Equipment.Bodyweight);
        var (workouts, sets) = History(ex, [S(0, 10), S(10, 5)]);

        var p = Assert.Single(ExerciseProgress.Build(ex, workouts, sets));

        Assert.Equal(10, p.MaxReps);
        Assert.Equal(11.67m, Math.Round(p.BestScore!.Value, 2));
        Assert.Equal(PrimaryMetric.Reps, p.Metric);
    }

    [Fact]
    public void Assisted_LessAssistance_IsImprovement()
    {
        var ex = Ex(Equipment.Machine, lowerIsBetter: true);
        var (workouts, sets) = History(ex, [S(30, 8)], [S(25, 8)]);

        var progress = ExerciseProgress.Build(ex, workouts, sets);

        Assert.Equal(PrimaryMetric.Assistance, progress[1].Metric);
        Assert.Equal(-5m, progress[1].ChangeFromPrevious);
        Assert.True(progress[1].IsImprovement);
        Assert.Null(progress[1].BestScore);
        Assert.Null(progress[1].VolumeKg);
        Assert.Equal(25m, progress[1].LowestAssistanceKg);
    }

    [Fact]
    public void WarmupOnlySession_IsExcluded()
    {
        var ex = Ex();
        var (workouts, sets) = History(ex, [S(40, 10, warmup: true)], [S(80, 8)]);
        Assert.Single(ExerciseProgress.Build(ex, workouts, sets));
    }

    [Fact]
    public void DeletedWorkout_IsExcluded()
    {
        var ex = Ex();
        var (workouts, sets) = History(ex, [S(80, 8)], [S(85, 8)]);
        workouts[1] = workouts[1] with { DeletedAt = Day1 };
        Assert.Single(ExerciseProgress.Build(ex, workouts, sets));
    }

    [Fact]
    public void CurrentPr_IsBestSetOfAllSessions_NotTheNewestRecord()
    {
        var ex = Ex();
        var (workouts, sets) = History(ex, [S(82.5m, 8)], [S(85, 6)]);

        var pr = ExerciseProgress.CurrentPr(ex.ProgressionType, ExerciseProgress.Build(ex, workouts, sets));

        Assert.Equal(sets[0].Id, pr!.Id);
    }

    [Fact]
    public void CurrentPr_Tie_GoesToSetLoggedFirst()
    {
        var ex = Ex();
        var (workouts, sets) = History(ex, [S(80, 8), S(80, 8)], [S(80, 8)]);

        var pr = ExerciseProgress.CurrentPr(ex.ProgressionType, ExerciseProgress.Build(ex, workouts, sets));

        Assert.Equal(sets[0].Id, pr!.Id);
    }

    [Fact]
    public void CurrentPr_NoWorkingSets_IsNull()
    {
        var ex = Ex();
        var (workouts, sets) = History(ex, [S(100, 8, warmup: true)]);

        Assert.Null(ExerciseProgress.CurrentPr(ex.ProgressionType, ExerciseProgress.Build(ex, workouts, sets)));
    }

    [Fact]
    public void OtherExercisesSets_AreIgnored()
    {
        var ex = Ex();
        var (workouts, sets) = History(ex, [S(80, 8)]);
        sets.Add(S(200, 5, workout: workouts[0].Id, exercise: Guid.NewGuid()));
        Assert.Equal(80m, Assert.Single(ExerciseProgress.Build(ex, workouts, sets)).HeaviestKg);
    }
}
