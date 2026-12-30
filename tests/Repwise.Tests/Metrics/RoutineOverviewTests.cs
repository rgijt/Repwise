using Repwise.Core.Domain;
using Repwise.Core.Metrics;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Metrics;

/// <summary>Today is Fri 18 Dec 2026. The routine "PPL" runs Chest A, Legs A, rest from Mon 14 Dec.</summary>
public class RoutineOverviewTests
{
    private static readonly TimeZoneInfo Amsterdam = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");
    private static readonly DateOnly Today = D(12, 18);
    private static readonly Dictionary<Guid, Exercise> Exercises = SeedCatalog.Exercises.ToDictionary(e => e.Id);

    private static DateOnly D(int month, int day) => new(2026, month, day);
    private static Exercise Ex(string name) => SeedCatalog.Exercises.Single(e => e.Name == name);

    /// <summary>18:00 Amsterdam time on the date.</summary>
    private static DateTimeOffset At(DateOnly date, int hour = 18) =>
        new(date.Year, date.Month, date.Day, hour, 0, 0, TimeSpan.FromHours(1));

    private readonly WorkoutPlan _chestA = new() { Id = Guid.NewGuid(), Name = "Chest A", ExerciseIds = [Ex("Barbell Bench Press").Id] };
    private readonly WorkoutPlan _legsA = new() { Id = Guid.NewGuid(), Name = "Legs A", ExerciseIds = [Ex("Barbell Squat").Id] };
    private readonly List<Workout> _workouts = [];
    private readonly List<WorkoutSet> _sets = [];

    private Dictionary<Guid, WorkoutPlan> Plans => new[] { _chestA, _legsA }.ToDictionary(p => p.Id);

    private Routine Ppl(DateOnly? start = null, DateOnly? end = null, bool draft = false, params RoutineDayChange[] changes) => new()
    {
        Id = Guid.NewGuid(),
        Name = "PPL",
        StartDate = draft ? null : start ?? D(12, 14),
        EndDate = end,
        Days = [_chestA.Id, _legsA.Id, null],
        Changes = changes,
    };

    /// <summary>Logs a workout with the given sets (kg × reps), all working unless marked.</summary>
    private Workout Log(DateTimeOffset at, WorkoutPlan? plan = null, bool deleted = false, bool active = false,
        params (string exercise, decimal kg, int reps, bool warmup)[] sets)
    {
        var w = W(at, deleted) with { PlanId = plan?.Id, PlanName = plan?.Name };
        if (active) w = w with { EndedAt = null };
        _workouts.Add(w);
        var order = 0;
        foreach (var (exercise, kg, reps, warmup) in sets)
            _sets.Add(S(kg, reps, warmup, w.Id, Ex(exercise).Id, ++order));
        return w;
    }

    private RoutineOverviewReport Build(Routine routine) =>
        RoutineOverview.Build(routine, Plans, _workouts, _sets, Exercises, Today, Amsterdam);

    [Fact]
    public void ElapsedRange_Draft_IsNull() => Assert.Null(RoutineOverview.ElapsedRange(Ppl(draft: true), Today));

    [Fact]
    public void ElapsedRange_StartsTomorrow_IsNull() => Assert.Null(RoutineOverview.ElapsedRange(Ppl(start: D(12, 19)), Today));

    [Fact]
    public void ElapsedRange_Active_IsStartToToday() =>
        Assert.Equal(new Period(D(12, 14), D(12, 18)), RoutineOverview.ElapsedRange(Ppl(), Today));

    [Fact]
    public void ElapsedRange_EndsLater_IsStartToToday() =>
        Assert.Equal(new Period(D(12, 14), D(12, 18)), RoutineOverview.ElapsedRange(Ppl(end: D(12, 31)), Today));

    [Fact]
    public void ElapsedRange_Ended_IsStartToEnd() =>
        Assert.Equal(new Period(D(12, 14), D(12, 16)), RoutineOverview.ElapsedRange(Ppl(end: D(12, 16)), Today));

    [Fact]
    public void ExpectedSets_NoEndDate_IsNull() => Assert.Null(Build(Ppl()).ExpectedSets);

    [Fact]
    public void ExpectedSets_SumsPlanSets_OverTrainingDays_WithDayChanges()
    {
        // 14-18 Dec: Chest, Legs, rest, Chest, Legs; one exercise of 3 sets (the default) in each plan.
        Assert.Equal(12, Build(Ppl(end: D(12, 18))).ExpectedSets);
        Assert.Equal(9, Build(Ppl(end: D(12, 18), changes: new RoutineDayChange(D(12, 14), DayChangeKind.Skip))).ExpectedSets);
        Assert.Equal(15, Build(Ppl(end: D(12, 18), changes: new RoutineDayChange(D(12, 16), DayChangeKind.Replace, _legsA.Id))).ExpectedSets);
    }

    [Fact]
    public void ExpectedSets_DeletedPlan_AddsNothing() =>
        Assert.Equal(0, Build(Ppl(end: D(12, 18)) with { Days = [Guid.NewGuid()] }).ExpectedSets);

    [Fact]
    public void Workouts_InsideRange_NewestFirst()
    {
        Log(At(D(12, 13)));
        var first = Log(At(D(12, 14)));
        var second = Log(At(D(12, 16)));
        Log(At(D(12, 19)));

        var r = Build(Ppl());

        Assert.Equal([second.Id, first.Id], r.Workouts.Select(w => w.Workout.Id));
        Assert.Equal(new Period(D(12, 14), D(12, 18)), r.Range);
    }

    [Fact]
    public void Workouts_LateEveningOnEndDate_Included()
    {
        var late = Log(new DateTimeOffset(2026, 12, 16, 23, 30, 0, TimeSpan.FromHours(1)));
        Log(new DateTimeOffset(2026, 12, 17, 0, 30, 0, TimeSpan.FromHours(1)));

        var r = Build(Ppl(end: D(12, 16)));

        Assert.Equal([late.Id], r.Workouts.Select(w => w.Workout.Id));
    }

    [Fact]
    public void Workouts_DeletedExcluded()
    {
        Log(At(D(12, 15)), deleted: true);
        Assert.Empty(Build(Ppl()).Workouts);
    }

    [Fact]
    public void Workouts_InProgressIncluded()
    {
        var active = Log(At(D(12, 18)), active: true);
        Assert.Equal([active.Id], Build(Ppl()).Workouts.Select(w => w.Workout.Id));
    }

    [Fact]
    public void Workouts_DraftOrUpcoming_Empty()
    {
        Log(At(D(12, 15)));
        Assert.Empty(Build(Ppl(draft: true)).Workouts);
        Assert.Empty(Build(Ppl(start: D(12, 19))).Workouts);
        Assert.Null(Build(Ppl(draft: true)).Range);
    }

    [Fact]
    public void Workouts_CountWorkingSetsAndNamesInOrder()
    {
        Log(At(D(12, 14)), sets:
        [
            ("Barbell Bench Press", 40, 10, true), ("Barbell Bench Press", 60, 5, true),
            ("Barbell Bench Press", 80, 8, false), ("Barbell Bench Press", 80, 8, false), ("Barbell Bench Press", 80, 7, false),
            ("Barbell Squat", 100, 5, false), ("Barbell Squat", 100, 5, false),
        ]);

        var w = Build(Ppl()).Workouts.Single();

        Assert.Equal(5, w.WorkingSets);
        Assert.Equal(["Barbell Bench Press", "Barbell Squat"], w.ExerciseNames);
    }

    [Fact]
    public void Workouts_OnPlan_NotOffPlan()
    {
        Log(At(D(12, 14)), _chestA);

        var w = Build(Ppl()).Workouts.Single();

        Assert.Equal(1, w.Day!.DayNumber);
        Assert.Equal(_chestA.Id, w.Day.PlanId);
        Assert.False(w.IsOffPlan);
    }

    [Fact]
    public void Workouts_OtherPlanSameDay_OffPlan()
    {
        Log(At(D(12, 14)), _chestA);
        Log(At(D(12, 14), 20), _legsA);

        var r = Build(Ppl());

        Assert.Equal([true, false], r.Workouts.Select(w => w.IsOffPlan));
    }

    [Fact]
    public void Workouts_NoPlanOnTrainingDay_OffPlan()
    {
        Log(At(D(12, 15)));
        Assert.True(Build(Ppl()).Workouts.Single().IsOffPlan);
    }

    [Fact]
    public void Workouts_OnRestDay_OffPlan()
    {
        Log(At(D(12, 16)), _chestA);
        var w = Build(Ppl()).Workouts.Single();
        Assert.Equal(RoutineDayKind.Rest, w.Day!.Kind);
        Assert.True(w.IsOffPlan);
    }

    [Fact]
    public void Workouts_OnSkippedDay_OffPlan()
    {
        Log(At(D(12, 15)), _legsA);
        var w = Build(Ppl(changes: [new RoutineDayChange(D(12, 15), DayChangeKind.Skip)])).Workouts.Single();
        Assert.Equal(RoutineDayKind.Skipped, w.Day!.Kind);
        Assert.True(w.IsOffPlan);
    }

    private static string Kg(RoutineSet s) => $"{s.Set.WeightKg}x{s.Set.Reps}";

    private static DateTimeOffset Cet(int month, int day, int hour, int minute) => new(2026, month, day, hour, minute, 0, TimeSpan.FromHours(1));

    [Fact]
    public void Exercises_ListsAllSetsNewestFirst()
    {
        Log(At(D(12, 10)), sets: [("Barbell Bench Press", 100, 5, false)]);
        Log(At(D(12, 14)), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(At(D(12, 16)), sets: [("Barbell Bench Press", 85, 8, false)]);

        var bench = Build(Ppl()).Exercises.Single();

        Assert.Equal("Barbell Bench Press", bench.Exercise.Name);
        Assert.Equal(["85x8", "80x8"], bench.Sets.Select(Kg));
    }

    [Fact]
    public void Exercises_SetsAfterEnd_Ignored()
    {
        Log(At(D(12, 15)), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(At(D(12, 17)), sets: [("Barbell Bench Press", 120, 8, false)]);

        var bench = Build(Ppl(end: D(12, 16))).Exercises.Single();

        Assert.Equal(["80x8"], bench.Sets.Select(Kg));
    }

    [Fact]
    public void Pr_RoutineBestBeatsEarlierBest()
    {
        Log(At(D(12, 1)), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(At(D(12, 15)), sets: [("Barbell Bench Press", 80, 10, false)]);
        Log(At(D(12, 16)), sets: [("Barbell Bench Press", 80, 12, false)]);

        var bench = Build(Ppl()).Exercises.Single();

        Assert.Equal([true, false], bench.Sets.Select(s => s.IsPr));
        Assert.Equal("80x12", Kg(bench.Pr!));
    }

    [Fact]
    public void Pr_EqualOrWorse_NoPr()
    {
        Log(At(D(12, 1)), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(At(D(12, 15)), sets: [("Barbell Bench Press", 80, 8, false), ("Barbell Bench Press", 75, 8, false)]);

        var bench = Build(Ppl()).Exercises.Single();

        Assert.Null(bench.Pr);
        Assert.DoesNotContain(bench.Sets, s => s.IsPr);
    }

    [Fact]
    public void Pr_FirstTimeInRoutine_NoPr()
    {
        Log(At(D(12, 15)), sets: [("Barbell Squat", 100, 5, false)]);
        Assert.Null(Build(Ppl()).Exercises.Single().Pr);
    }

    [Fact]
    public void Pr_EarlierOnlyWarmupsOrDeleted_NoPr()
    {
        Log(At(D(12, 1)), sets: [("Barbell Bench Press", 40, 10, true)]);
        Log(At(D(12, 2)), deleted: true, sets: [("Barbell Bench Press", 60, 8, false)]);
        var w = Log(At(D(12, 3)), sets: [("Barbell Bench Press", 60, 8, false)]);
        _sets[^1] = _sets[^1] with { DeletedAt = w.StartedAt };
        Log(At(D(12, 15)), sets: [("Barbell Bench Press", 80, 8, false)]);

        Assert.Null(Build(Ppl()).Exercises.Single().Pr);
    }

    [Fact]
    public void Pr_EarlierMeansBeforeStartDateLocal()
    {
        Log(Cet(12, 13, 23, 30), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(Cet(12, 14, 0, 30), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(At(D(12, 15)), sets: [("Barbell Bench Press", 80, 9, false)]);

        var bench = Build(Ppl()).Exercises.Single();

        Assert.Equal("80x9", Kg(bench.Pr!));
        Assert.Equal(2, bench.Sets.Count);
    }

    [Fact]
    public void Pr_SetJustAfterMidnightOnStartDate_IsBaselineForLaterRecord()
    {
        Log(Cet(12, 14, 0, 30), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(At(D(12, 15)), sets: [("Barbell Bench Press", 80, 9, false)]);

        Assert.Equal("80x9", Kg(Build(Ppl()).Exercises.Single().Pr!));
    }

    [Fact]
    public void Pr_Tie_EarliestRoutineSetIsTheRecord()
    {
        Log(At(D(12, 1)), sets: [("Barbell Bench Press", 70, 8, false)]);
        Log(At(D(12, 14)), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(At(D(12, 16)), sets: [("Barbell Bench Press", 80, 8, false)]);

        var bench = Build(Ppl()).Exercises.Single();

        Assert.Equal([D(12, 16), D(12, 14)], bench.Sets.Select(s => s.Date));
        Assert.Equal([false, true], bench.Sets.Select(s => s.IsPr));
    }

    [Fact]
    public void Pr_Assisted_LessAssistanceBeatsEarlier()
    {
        Log(At(D(12, 1)), sets: [("Assisted Dip", 30, 8, false)]);
        Log(At(D(12, 15)), sets: [("Assisted Dip", 20, 8, false)]);

        Assert.Equal("20x8", Kg(Build(Ppl()).Exercises.Single().Pr!));
    }

    [Fact]
    public void Pr_Bodyweight_UnloadedEarlier_LoadedCannotBeat()
    {
        Log(At(D(12, 1)), sets: [("Pull-Up", 0, 15, false)]);
        Log(At(D(12, 15)), sets: [("Pull-Up", 10, 10, false)]);

        Assert.Null(Build(Ppl()).Exercises.Single().Pr);
    }

    [Fact]
    public void Pr_Bodyweight_WeightedEarlier_UnweightedSetDoesNotBeatIt()
    {
        Log(At(D(12, 1)), sets: [("Pull-Up", 20, 8, false)]);
        Log(At(D(12, 15)), sets: [("Pull-Up", 0, 3, false)]);

        Assert.Null(Build(Ppl()).Exercises.Single().Pr);
    }

    [Fact]
    public void Pr_Bodyweight_WeightedEarlier_HeavierWeightedSetIsPr()
    {
        Log(At(D(12, 1)), sets: [("Pull-Up", 20, 8, false)]);
        Log(At(D(12, 15)), sets: [("Pull-Up", 0, 12, false), ("Pull-Up", 25, 8, false)]);

        Assert.Equal("25x8", Kg(Build(Ppl()).Exercises.Single().Pr!));
    }

    /// <summary>Issue #8: the routine runs 1 Jan - 1 Mar 2026, today is 2 Mar, one workout per set.</summary>
    [Fact]
    public void Pr_IssueExample_OnlyNewestRecordInRoutineIsMarked()
    {
        foreach (var (date, kg, reps) in new[]
        {
            (new DateOnly(2025, 12, 26), 23, 6), (new DateOnly(2026, 1, 28), 26, 6), (new DateOnly(2026, 2, 2), 11, 8),
            (new DateOnly(2026, 2, 3), 26, 8), (new DateOnly(2026, 2, 7), 26, 6), (new DateOnly(2026, 2, 13), 26, 8),
            (new DateOnly(2026, 2, 19), 28, 8), (new DateOnly(2026, 3, 2), 32, 8),
        })
            Log(At(date), sets: [("Barbell Bench Press", kg, reps, false)]);
        var routine = Ppl(start: new DateOnly(2026, 1, 1), end: new DateOnly(2026, 3, 1));

        var report = RoutineOverview.Build(routine, Plans, _workouts, _sets, Exercises, new DateOnly(2026, 3, 2), Amsterdam);

        var pr = report.Exercises.Single().Pr!;
        Assert.Equal(("28x8", new DateOnly(2026, 2, 19)), (Kg(pr), pr.Date));
    }

    [Fact]
    public void Pr_ExerciseFirstDoneDuringRoutine_LaterRecordCounts()
    {
        Log(At(D(12, 15)), sets: [("Barbell Bench Press", 26, 6, false)]);
        Log(At(D(12, 16)), sets: [("Barbell Bench Press", 26, 8, false)]);

        Assert.Equal("26x8", Kg(Build(Ppl()).Exercises.Single().Pr!));
    }

    [Fact]
    public void Pr_RecordsOnTwoExercises_BothCounted()
    {
        Log(At(D(12, 15)), sets: [("Barbell Bench Press", 80, 8, false), ("Barbell Squat", 100, 5, false)]);
        Log(At(D(12, 16)), sets: [("Barbell Bench Press", 85, 8, false), ("Barbell Squat", 110, 5, false)]);

        Assert.Equal(2, Build(Ppl()).Exercises.Count(e => e.Pr is not null));
    }

    [Fact]
    public void Exercises_WarmupsAndDeletedSetsExcluded()
    {
        Log(At(D(12, 14)), sets: [("Barbell Bench Press", 120, 8, true), ("Barbell Bench Press", 80, 8, false)]);
        var w = Log(At(D(12, 15)), sets: [("Barbell Bench Press", 130, 8, false)]);
        _sets[^1] = _sets[^1] with { DeletedAt = w.StartedAt };

        var bench = Build(Ppl()).Exercises.Single();

        Assert.Equal(["80x8"], bench.Sets.Select(Kg));
    }

    [Fact]
    public void Exercises_MissingExerciseIgnored()
    {
        var w = Log(At(D(12, 14)), sets: [("Barbell Bench Press", 80, 8, false)]);
        _sets.Add(S(50, 10, false, w.Id, Guid.NewGuid(), 2));

        var r = Build(Ppl());

        Assert.Equal(["Barbell Bench Press"], r.Exercises.Select(e => e.Exercise.Name));
    }

    [Fact]
    public void Exercises_OrderedByLastDone()
    {
        Log(At(D(12, 14)), sets: [("Barbell Bench Press", 80, 8, false)]);
        Log(At(D(12, 15)), sets: [("Barbell Squat", 100, 5, false)]);
        Log(At(D(12, 17)), sets: [("Barbell Bench Press", 80, 8, false)]);

        Assert.Equal(["Barbell Bench Press", "Barbell Squat"], Build(Ppl()).Exercises.Select(e => e.Exercise.Name));
    }

    [Fact]
    public void Exercises_DatesAreLocal()
    {
        Log(new DateTimeOffset(2026, 12, 16, 23, 30, 0, TimeSpan.FromHours(1)), sets: [("Barbell Squat", 100, 5, false)]);
        Assert.Equal(D(12, 16), Build(Ppl()).Exercises.Single().Sets.Single().Date);
    }

    private static Routine WithDays(params Guid?[] days) => new() { Id = Guid.NewGuid(), Name = "R", StartDate = D(12, 14), Days = days };

    private PlannedSpread Planned(Routine routine, Dictionary<Guid, WorkoutPlan>? plans = null, Dictionary<Guid, Exercise>? exercises = null) =>
        RoutineOverview.Build(routine, plans ?? Plans, _workouts, _sets, exercises ?? Exercises, Today, Amsterdam).Planned;

    [Fact]
    public void Planned_FourSets_AddTwoToASecondaryMuscle()
    {
        var bench = Ex("Barbell Bench Press");
        var plan = PlanOf("Four", bench) with { SetsPerExercise = new Dictionary<Guid, int> { [bench.Id] = 4 } };

        var p = Planned(WithDays(plan.Id), new() { [plan.Id] = plan });

        Assert.Equal(4m, p.PerMuscle[Muscle.Chest]);
        Assert.Equal(2m, p.PerMuscle[Muscle.Triceps]);
    }

    [Fact]
    public void Planned_CountsFactorsPerCycle()
    {
        var p = Planned(WithDays(_chestA.Id, null));

        Assert.Equal(3m, p.PerMuscle[Muscle.Chest]);
        Assert.Equal(1.5m, p.PerMuscle[Muscle.Triceps]);
        Assert.Equal(0m, p.PerMuscle[Muscle.Quads]);
        Assert.Equal(3m, p.PerBodyPart[BodyPart.Chest]);
        Assert.Equal(1.5m, p.PerBodyPart[BodyPart.Arms]);
        Assert.Equal(0m, p.PerBodyPart[BodyPart.Legs]);
    }

    [Fact]
    public void Planned_RepeatedPlanCountsTwice() =>
        Assert.Equal(6m, Planned(WithDays(_chestA.Id, _chestA.Id)).PerMuscle[Muscle.Chest]);

    [Fact]
    public void Planned_DeletedPlanAndMissingExerciseAddNothing()
    {
        var withGhost = _chestA with { ExerciseIds = [Ex("Barbell Bench Press").Id, Guid.NewGuid()] };
        var plans = new Dictionary<Guid, WorkoutPlan> { [withGhost.Id] = withGhost };

        var p = Planned(WithDays(withGhost.Id, Guid.NewGuid()), plans);

        Assert.Equal(3m, p.PerMuscle[Muscle.Chest]);
        Assert.Equal(3m, p.PerBodyPart.Values.Max());
    }

    [Fact]
    public void Planned_ArchivedPlanCounts()
    {
        var archived = _chestA with { IsArchived = true };
        var p = Planned(WithDays(archived.Id), new() { [archived.Id] = archived });
        Assert.Equal(3m, p.PerMuscle[Muscle.Chest]);
    }

    [Fact]
    public void Planned_IgnoresDayChanges()
    {
        var routine = WithDays(_chestA.Id) with { Changes = [new RoutineDayChange(D(12, 14), DayChangeKind.Replace, null)] };
        Assert.Equal(3m, Planned(routine).PerMuscle[Muscle.Chest]);
    }

    [Fact]
    public void Planned_BodyPartCountsExerciseOnceWithLargestFactor()
    {
        var p = Planned(WithDays(_legsA.Id));

        Assert.Equal(3m, p.PerBodyPart[BodyPart.Legs]);
        Assert.Equal(1.5m, p.PerBodyPart[BodyPart.Back]);
        Assert.Equal(3m, p.PerMuscle[Muscle.Quads]);
        Assert.Equal(1.5m, p.PerMuscle[Muscle.Glutes]);
    }

    [Fact]
    public void Planned_DraftWithoutStart_StillComputed() =>
        Assert.Equal(3m, Planned(WithDays(_chestA.Id) with { StartDate = null }).PerMuscle[Muscle.Chest]);

    [Fact]
    public void Planned_NoDays_AllZero()
    {
        var p = Planned(WithDays() with { StartDate = null });
        Assert.All(p.PerMuscle.Values, v => Assert.Equal(0m, v));
        Assert.Equal(Enum.GetValues<BodyPart>().Length, p.PerBodyPart.Count);
        Assert.All(p.PerBodyPart.Values, v => Assert.Equal(0m, v));
    }

    // ---- Exercises per muscle ----

    private static WorkoutPlan PlanOf(string name, params Exercise[] exercises) =>
        new() { Id = Guid.NewGuid(), Name = name, ExerciseIds = exercises.Select(e => e.Id).ToList() };

    private static Exercise Custom(string name, params (Muscle muscle, decimal factor)[] targets) => new()
    {
        Id = Guid.NewGuid(), Name = name, IsCustom = true, Targets = targets.Select(t => new MuscleTarget(t.muscle, t.factor)).ToList(),
    };

    private IReadOnlyList<MuscleExercises> Rows(Routine routine, IEnumerable<WorkoutPlan> plans, Dictionary<Guid, Exercise>? exercises = null) =>
        RoutineOverview.Build(routine, plans.ToDictionary(p => p.Id), _workouts, _sets, exercises ?? Exercises, Today, Amsterdam).MuscleExercises;

    private static MuscleExercises Row(IReadOnlyList<MuscleExercises> rows, Muscle muscle) => rows.Single(r => r.Muscle == muscle);
    private static List<string> Names(IReadOnlyList<ExerciseUse> uses) => uses.Select(u => u.Exercise.Name).ToList();

    [Fact]
    public void MuscleExercises_OneRowPerMuscle_WithBodyPart()
    {
        var rows = Rows(WithDays(), []);

        Assert.Equal(Enum.GetValues<Muscle>(), rows.Select(r => r.Muscle));
        Assert.Equal(BodyPart.Arms, Row(rows, Muscle.Triceps).BodyPart);
        Assert.All(rows, r => Assert.Equal(0, r.Count));
    }

    [Fact]
    public void MuscleExercises_PrimaryCounted_SecondaryListed()
    {
        var chest = PlanOf("Chest A", Ex("Barbell Bench Press"), Ex("Dip"));

        var rows = Rows(WithDays(chest.Id), [chest]);

        Assert.Equal(6, Row(rows, Muscle.Chest).Count);
        Assert.Equal(["Barbell Bench Press", "Dip"], Names(Row(rows, Muscle.Chest).Primary));
        Assert.Equal(0, Row(rows, Muscle.Triceps).Count);
        Assert.Empty(Row(rows, Muscle.Triceps).Primary);
        Assert.Equal(["Barbell Bench Press", "Dip"], Names(Row(rows, Muscle.Triceps).Secondary));
    }

    [Fact]
    public void MuscleExercises_SameExerciseInTwoPlans_CountsTwice_ListedOnce()
    {
        var a = PlanOf("Chest A", Ex("Barbell Bench Press"));
        var b = PlanOf("Chest B", Ex("Barbell Bench Press"));

        var chest = Row(Rows(WithDays(a.Id, b.Id), [a, b]), Muscle.Chest);

        Assert.Equal(6, chest.Count);
        Assert.Equal([("Barbell Bench Press", 2)], chest.Primary.Select(u => (u.Exercise.Name, u.Times)));
    }

    [Fact]
    public void MuscleExercises_PlanOnTwoDays_CountsTwice()
    {
        var a = PlanOf("Chest A", Ex("Barbell Bench Press"));
        Assert.Equal(6, Row(Rows(WithDays(a.Id, null, a.Id), [a]), Muscle.Chest).Count);
    }

    [Fact]
    public void MuscleExercises_TwoPrimaryMuscles_CountForBoth()
    {
        var both = Custom("Close Grip Press", (Muscle.Chest, 1.0m), (Muscle.Triceps, 1.0m));
        var plan = PlanOf("P", both);
        var exercises = new Dictionary<Guid, Exercise>(Exercises) { [both.Id] = both };

        var rows = Rows(WithDays(plan.Id), [plan], exercises);

        Assert.Equal(3, Row(rows, Muscle.Chest).Count);
        Assert.Equal(3, Row(rows, Muscle.Triceps).Count);
    }

    [Fact]
    public void MuscleExercises_DeletedPlanAndMissingExercise_Ignored()
    {
        var plan = PlanOf("Chest A", Ex("Barbell Bench Press")) with { ExerciseIds = [Ex("Barbell Bench Press").Id, Guid.NewGuid()] };

        var rows = Rows(WithDays(plan.Id, Guid.NewGuid()), [plan]);

        Assert.Equal(3, Row(rows, Muscle.Chest).Count);
        Assert.Equal(3, rows.Sum(r => r.Count));
    }

    [Fact]
    public void MuscleExercises_NamesSortedCaseInsensitive()
    {
        var fly = Custom("cable fly", (Muscle.Chest, 1.0m));
        var plan = PlanOf("P", fly, Ex("Barbell Bench Press"));
        var exercises = new Dictionary<Guid, Exercise>(Exercises) { [fly.Id] = fly };

        Assert.Equal(["Barbell Bench Press", "cable fly"], Names(Row(Rows(WithDays(plan.Id), [plan], exercises), Muscle.Chest).Primary));
    }

    [Fact]
    public void MuscleExercises_IgnoresDayChanges_AndDraftStillComputed()
    {
        var a = PlanOf("Chest A", Ex("Barbell Bench Press"));
        var routine = WithDays(a.Id) with { StartDate = null, Changes = [new RoutineDayChange(D(12, 14), DayChangeKind.Skip)] };

        Assert.Equal(3, Row(Rows(routine, [a]), Muscle.Chest).Count);
    }

    // ---- Expected sets ----

    [Fact]
    public void Sets_PlanNumberIsUsed_UnsetCountsThree()
    {
        var press = Custom("Press", (Muscle.Chest, 1.0m));
        var squat = Custom("Squat", (Muscle.Quads, 1.0m));
        var plan = PlanOf("P", press, squat) with { SetsPerExercise = new Dictionary<Guid, int> { [press.Id] = 4 } };
        var exercises = new Dictionary<Guid, Exercise> { [press.Id] = press, [squat.Id] = squat };

        var report = RoutineOverview.Build(WithDays(plan.Id), new Dictionary<Guid, WorkoutPlan> { [plan.Id] = plan }, _workouts, _sets, exercises, Today, Amsterdam);

        Assert.Equal(4, Row(report.MuscleExercises, Muscle.Chest).Count);
        Assert.Equal(3, Row(report.MuscleExercises, Muscle.Quads).Count);
        Assert.Equal(4m, report.Planned.PerMuscle[Muscle.Chest]);
        Assert.Equal(3m, report.Planned.PerMuscle[Muscle.Quads]);
    }

    [Fact]
    public void Sets_PlanOnTwoDays_AddsBoth_SecondaryCountsHalf()
    {
        var press = Custom("Press", (Muscle.Chest, 1.0m), (Muscle.Triceps, 0.5m));
        var plan = PlanOf("P", press) with { SetsPerExercise = new Dictionary<Guid, int> { [press.Id] = 4 } };
        var exercises = new Dictionary<Guid, Exercise> { [press.Id] = press };

        var report = RoutineOverview.Build(WithDays(plan.Id, null, plan.Id), new Dictionary<Guid, WorkoutPlan> { [plan.Id] = plan }, _workouts, _sets, exercises, Today, Amsterdam);

        Assert.Equal(8, Row(report.MuscleExercises, Muscle.Chest).Count);
        Assert.Equal(0, Row(report.MuscleExercises, Muscle.Triceps).Count);
        Assert.Equal(4m, report.Planned.PerMuscle[Muscle.Triceps]);
        Assert.Equal(4m, report.Planned.PerBodyPart[BodyPart.Arms]);
    }

    // ---- Exercises in the routine's plans ----

    [Fact]
    public void PlannedExercises_DistinctAZ_WithTheirPlans()
    {
        var a = PlanOf("Chest A", Ex("Dip"), Ex("Barbell Bench Press"));
        var b = PlanOf("Chest B", Ex("Barbell Bench Press"));

        var planned = RoutineOverview.Build(WithDays(a.Id, null, b.Id, a.Id), new[] { a, b }.ToDictionary(p => p.Id),
            _workouts, _sets, Exercises, Today, Amsterdam).PlannedExercises;

        Assert.Equal(["Barbell Bench Press", "Dip"], planned.Select(p => p.Exercise.Name));
        Assert.Equal(["Chest A", "Chest B"], planned[0].Plans.Select(p => p.Name));
        Assert.Equal(["Chest A"], planned[1].Plans.Select(p => p.Name));
    }

    [Fact]
    public void PlannedExercises_DeletedPlanAndMissingExercise_Ignored()
    {
        var a = PlanOf("Chest A", Ex("Barbell Bench Press")) with { ExerciseIds = [Ex("Barbell Bench Press").Id, Guid.NewGuid()] };

        var planned = RoutineOverview.Build(WithDays(a.Id, Guid.NewGuid()), new[] { a }.ToDictionary(p => p.Id),
            _workouts, _sets, Exercises, Today, Amsterdam).PlannedExercises;

        Assert.Equal(["Barbell Bench Press"], planned.Select(p => p.Exercise.Name));
    }
}
