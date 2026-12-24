using Repwise.Core.Domain;
using Repwise.Core.Metrics;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Metrics;

public class MuscleVolumeTests
{
    private static readonly TimeZoneInfo Amsterdam = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");
    private static readonly Period Week = new(new(2026, 12, 14), new(2026, 12, 20));
    private static readonly DateTimeOffset InWeek = new(2026, 12, 16, 17, 0, 0, TimeSpan.Zero);
    private static readonly Dictionary<Guid, Exercise> Exercises = SeedCatalog.Exercises.ToDictionary(e => e.Id);

    private static Exercise Ex(string name) => SeedCatalog.Exercises.Single(e => e.Name == name);

    private readonly List<Workout> _workouts = [];
    private readonly List<WorkoutSet> _sets = [];

    private void Log(DateTimeOffset at, params (string name, int sets, bool warmup)[] entries)
    {
        var w = W(at);
        _workouts.Add(w);
        var order = 0;
        foreach (var (name, count, warmup) in entries)
            for (var i = 0; i < count; i++)
                _sets.Add(S(80, 8, warmup, w.Id, Ex(name).Id, ++order));
    }

    private MuscleReport Report(Period? period = null, Dictionary<Guid, Exercise>? exercises = null) =>
        MuscleVolume.Compute(period ?? Week, _workouts, _sets, exercises ?? Exercises, Amsterdam);

    [Fact]
    public void BenchPress3Sets_CountsSecondaryAsHalf()
    {
        Log(InWeek, ("Barbell Bench Press", 3, false));
        var r = Report();

        Assert.Equal(3m, r.SetsPerMuscle[Muscle.Chest]);
        Assert.Equal(1.5m, r.SetsPerMuscle[Muscle.Triceps]);
        Assert.Equal(1.5m, r.SetsPerMuscle[Muscle.FrontDelts]);
        var chest = r.BodyParts.Single(b => b.BodyPart == BodyPart.Chest);
        Assert.Equal(3m, chest.Sets);
        Assert.Equal(["Barbell Bench Press"], chest.ExerciseNames);
        var arms = r.BodyParts.Single(b => b.BodyPart == BodyPart.Arms);
        Assert.Equal(1.5m, arms.Sets);
        Assert.DoesNotContain("Barbell Bench Press", arms.ExerciseNames);
    }

    [Fact]
    public void BodyPartSets_CountEachSetOnce_UsingItsLargestFactorInThatPart()
    {
        // Squat: Quads 1.0, Glutes 0.5, Adductors 0.5 (all Legs), LowerBack 0.5 (Back).
        Log(InWeek, ("Barbell Squat", 4, false));
        var r = Report();

        Assert.Equal(4m, r.BodyParts.Single(b => b.BodyPart == BodyPart.Legs).Sets);
        Assert.Equal(2m, r.BodyParts.Single(b => b.BodyPart == BodyPart.Back).Sets);
        Assert.Equal(2m, r.SetsPerMuscle[Muscle.Glutes]);
    }

    [Fact]
    public void OwnerExample_ChestLastWeek()
    {
        Log(InWeek, ("Barbell Bench Press", 3, false), ("Barbell Incline Bench Press", 3, false));
        Log(InWeek.AddDays(2), ("Dumbbell Fly", 3, false));

        var chest = Report().BodyParts.Single(b => b.BodyPart == BodyPart.Chest);

        Assert.Equal(["Barbell Bench Press", "Barbell Incline Bench Press", "Dumbbell Fly"], chest.ExerciseNames);
        Assert.Equal(9m, chest.Sets);
    }

    [Fact]
    public void AllMusclesAndBodyParts_Present_InEnumOrder()
    {
        var r = Report();
        Assert.Equal(Enum.GetValues<Muscle>(), r.SetsPerMuscle.Keys.OrderBy(m => m));
        Assert.Equal(Enum.GetValues<BodyPart>(), r.BodyParts.Select(b => b.BodyPart));
    }

    [Fact]
    public void UntrainedMuscles_AndBodyParts_Listed()
    {
        Log(InWeek, ("Barbell Bench Press", 3, false));
        var r = Report();

        Assert.Equal([BodyPart.Back, BodyPart.Legs, BodyPart.Core], r.UntrainedBodyParts);
        Assert.Contains(Muscle.Calves, r.UntrainedMuscles);
        Assert.Contains(Muscle.RearDelts, r.UntrainedMuscles);
        Assert.DoesNotContain(Muscle.Triceps, r.UntrainedMuscles);
    }

    [Fact]
    public void WarmupsAndOutOfPeriod_Ignored()
    {
        Log(InWeek, ("Barbell Bench Press", 2, true));
        Log(InWeek.AddDays(-7), ("Barbell Bench Press", 3, false));

        Assert.Equal(0m, Report().SetsPerMuscle[Muscle.Chest]);
    }

    [Fact]
    public void DeletedSetsAndWorkouts_Ignored()
    {
        Log(InWeek, ("Barbell Bench Press", 2, false));
        _sets[0] = _sets[0] with { DeletedAt = InWeek };
        Log(InWeek, ("Barbell Squat", 2, false));
        _workouts[1] = _workouts[1] with { DeletedAt = InWeek };

        var r = Report();
        Assert.Equal(1m, r.SetsPerMuscle[Muscle.Chest]);
        Assert.Equal(0m, r.SetsPerMuscle[Muscle.Quads]);
    }

    [Fact]
    public void ArchivedExercise_StillCountsInVolume()
    {
        Log(InWeek, ("Barbell Bench Press", 3, false));
        var archived = Exercises.ToDictionary(kv => kv.Key, kv => kv.Value with { IsArchived = true });

        var chest = Report(exercises: archived).BodyParts.Single(b => b.BodyPart == BodyPart.Chest);

        Assert.Equal(3m, chest.Sets);
        Assert.Equal(["Barbell Bench Press"], chest.ExerciseNames);
    }

    [Fact]
    public void AverageSetsPerWeek_Over4Weeks()
    {
        Log(InWeek, ("Barbell Bench Press", 4, false));
        Log(InWeek.AddDays(-14), ("Barbell Bench Press", 4, false));

        var r = Report(Periods.LastFourWeeks(new(2026, 12, 18)));

        Assert.Equal(2m, r.AverageSetsPerWeek(Muscle.Chest));
    }

    private void LogBench(DateTimeOffset at, decimal kg)
    {
        var w = W(at);
        _workouts.Add(w);
        _sets.Add(S(kg, 8, false, w.Id, Ex("Barbell Bench Press").Id, 1));
    }

    private ExerciseStrength Bench(Period? period = null) =>
        Assert.Single(Report(period).BodyParts.Single(b => b.BodyPart == BodyPart.Chest).Exercises);

    [Fact]
    public void Strength_ComparesFirstSessionEver_WithLatestInPeriod()
    {
        LogBench(InWeek.AddDays(-30), 60);
        LogBench(InWeek.AddDays(-1), 65);
        LogBench(InWeek, 70);
        LogBench(InWeek.AddDays(14), 90); // after the period

        var bench = Bench();

        Assert.Equal(60m, bench.First.BestSet.WeightKg);
        Assert.Equal(70m, bench.Latest.BestSet.WeightKg);
    }

    [Fact]
    public void Strength_OneSession_IsBothFirstAndLatest()
    {
        LogBench(InWeek, 60);

        var bench = Bench();

        Assert.Equal(bench.First.WorkoutId, bench.Latest.WorkoutId);
    }

    [Fact]
    public void AllTime_IncludesEveryWorkout()
    {
        LogBench(InWeek.AddYears(-5), 60);
        LogBench(InWeek, 70);

        var report = Report(Periods.AllTime);

        Assert.Equal(2m, report.SetsPerMuscle[Muscle.Chest]);
        Assert.Equal(70m, Bench(Periods.AllTime).Latest.BestSet.WeightKg);
    }
}
