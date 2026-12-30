using Repwise.Core.Domain;

namespace Repwise.Core.Metrics;

/// <summary>A workout during a routine, with what the routine had scheduled on its date.</summary>
/// <param name="Day">The routine's day for the workout's local date (null if the routine says nothing about it).</param>
/// <param name="IsOffPlan">True unless the day is a training day and the workout started from that day's plan.</param>
public sealed record RoutineWorkout(Workout Workout, int WorkingSets, IReadOnlyList<string> ExerciseNames, RoutineDay? Day, bool IsOffPlan);

/// <summary>
/// A working set during a routine. <see cref="IsPr"/> marks the exercise's newest record within the routine
/// (see <see cref="PersonalRecords.NewestRecord"/>).
/// </summary>
public sealed record RoutineSet(WorkoutSet Set, DateOnly Date, bool IsPr);

/// <summary>An exercise done during a routine: its working sets, newest first, at most one of them the PR.</summary>
public sealed record RoutineExercise(Exercise Exercise, IReadOnlyList<RoutineSet> Sets)
{
    public RoutineSet? Pr => Sets.SingleOrDefault(s => s.IsPr);
}

/// <summary>Expected sets per cycle, weighted by target factor (primary 1.0, secondary 0.5).</summary>
public sealed record PlannedSpread(IReadOnlyDictionary<Muscle, decimal> PerMuscle, IReadOnlyDictionary<BodyPart, decimal> PerBodyPart);

/// <summary>An exercise and how many times it appears in one cycle of a routine.</summary>
public sealed record ExerciseUse(Exercise Exercise, int Times);

/// <summary>
/// One muscle's exercises in a routine's cycle. <see cref="Count"/> sums the expected sets of every occurrence of an
/// exercise with this muscle as a primary target; <see cref="Secondary"/> lists those that train it as a secondary target (not counted).
/// Both lists are A–Z with each exercise once.
/// </summary>
public sealed record MuscleExercises(Muscle Muscle, BodyPart BodyPart, int Count, IReadOnlyList<ExerciseUse> Primary, IReadOnlyList<ExerciseUse> Secondary);

/// <summary>An exercise in a routine's plans, with the plans it is in (in cycle order, each once).</summary>
public sealed record PlannedExercise(Exercise Exercise, IReadOnlyList<WorkoutPlan> Plans);

/// <param name="Range">The elapsed range, or null before the start or for a draft.</param>
/// <param name="ExpectedSets">The plans' expected sets over every training day from start to end, or null without an end date.</param>
public sealed record RoutineOverviewReport(
    Period? Range,
    IReadOnlyList<RoutineWorkout> Workouts,
    IReadOnlyList<RoutineExercise> Exercises,
    PlannedSpread Planned,
    IReadOnlyList<MuscleExercises> MuscleExercises,
    IReadOnlyList<PlannedExercise> PlannedExercises,
    int? ExpectedSets);

/// <summary>Everything the routine overview shows, from data the repositories already return.</summary>
public static class RoutineOverview
{
    /// <summary>Start .. min(today, end), or null for a draft or a routine that hasn't started.</summary>
    public static Period? ElapsedRange(Routine routine, DateOnly today)
    {
        if (routine.StartDate is not { } start || start > today) return null;
        var end = routine.EndDate is { } e && e < today ? e : today;
        return new Period(start, end);
    }

    public static RoutineOverviewReport Build(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets,
        IReadOnlyDictionary<Guid, Exercise> exercises, DateOnly today, TimeZoneInfo timeZone)
    {
        var range = ElapsedRange(routine, today);
        var inRoutine = range is null
            ? []
            : workouts
                .Where(w => w.DeletedAt is null && range.Contains(Periods.LocalDate(w.StartedAt, timeZone)))
                .OrderByDescending(w => w.StartedAt)
                .ToList();
        var setsByWorkout = sets.Where(s => s.DeletedAt is null).ToLookup(s => s.WorkoutId);

        var rows = inRoutine.Select(w =>
        {
            var ws = setsByWorkout[w.Id].OrderBy(s => s.Order).ToList();
            var names = ws.Select(s => s.ExerciseId).Distinct().Where(exercises.ContainsKey).Select(id => exercises[id].Name).ToList();
            var day = RoutineSchedule.Resolve(routine, Periods.LocalDate(w.StartedAt, timeZone));
            var offPlan = day is null || day.Kind != RoutineDayKind.Train || day.PlanId != w.PlanId;
            return new RoutineWorkout(w, ws.Count(s => !s.IsWarmup), names, day, offPlan);
        }).ToList();

        return new RoutineOverviewReport(range, rows, ExercisesOf(range, workouts, inRoutine, setsByWorkout, exercises, timeZone),
            PlannedOf(routine, plans, exercises),
            MuscleExercisesOf(routine, plans, exercises),
            PlannedExercisesOf(routine, plans, exercises),
            ExpectedSetsOf(routine, plans, exercises));
    }

    /// <summary>Unlike the per-cycle numbers, day changes are applied. Deleted plans and exercises add nothing.</summary>
    private static int? ExpectedSetsOf(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyDictionary<Guid, Exercise> exercises)
    {
        var setsPerPlan = plans.ToDictionary(p => p.Key, p => p.Value.ExerciseIds.Where(exercises.ContainsKey).Sum(p.Value.SetsFor));
        return RoutineSchedule.TrainingDays(routine)?.Sum(d => d.PlanId is { } id ? setsPerPlan.GetValueOrDefault(id) : 0);
    }

    /// <summary>
    /// Working sets per exercise, newest first. The PR is the newest set within the routine that beat every set
    /// before it, including those from before the start date.
    /// </summary>
    private static List<RoutineExercise> ExercisesOf(Period? range, IReadOnlyList<Workout> allWorkouts, List<Workout> inRoutine,
        ILookup<Guid, WorkoutSet> setsByWorkout, IReadOnlyDictionary<Guid, Exercise> exercises, TimeZoneInfo timeZone)
    {
        if (range is null) return [];
        var earlierByExercise = allWorkouts
            .Where(w => w.DeletedAt is null && Periods.LocalDate(w.StartedAt, timeZone) < range.Start)
            .OrderBy(w => w.StartedAt)
            .SelectMany(w => setsByWorkout[w.Id].Where(s => !s.IsWarmup).OrderBy(s => s.Order))
            .ToLookup(s => s.ExerciseId);

        var chronological = inRoutine
            .OrderBy(w => w.StartedAt)
            .SelectMany(w => setsByWorkout[w.Id]
                .Where(s => !s.IsWarmup && exercises.ContainsKey(s.ExerciseId))
                .OrderBy(s => s.Order)
                .Select(s => (Set: s, Date: Periods.LocalDate(w.StartedAt, timeZone))))
            .ToList();

        return chronological
            .GroupBy(x => x.Set.ExerciseId)
            .Select(g =>
            {
                var exercise = exercises[g.Key];
                var pr = PersonalRecords.NewestRecord(exercise.ProgressionType, earlierByExercise[g.Key], g.Select(x => x.Set));
                var newestFirst = g.Reverse().Select(x => new RoutineSet(x.Set, x.Date, ReferenceEquals(x.Set, pr))).ToList();
                return (Exercise: new RoutineExercise(exercise, newestFirst), LastIndex: chronological.FindLastIndex(x => x.Set.ExerciseId == g.Key));
            })
            .OrderByDescending(x => x.LastIndex)
            .Select(x => x.Exercise)
            .ToList();
    }

    /// <summary>
    /// Every exercise occurrence in one cycle of the current pattern: training days whose plan exists, each of its
    /// exercises that exists (archived included), with that plan's expected sets. Day changes are ignored.
    /// </summary>
    private static List<(Exercise Exercise, int Sets)> CycleExercises(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyDictionary<Guid, Exercise> exercises) =>
        routine.Days
            .Where(id => id is { } pid && plans.ContainsKey(pid))
            .Select(id => plans[id!.Value])
            .SelectMany(plan => plan.ExerciseIds
                .Where(exercises.ContainsKey)
                .Select(id => (exercises[id], plan.SetsFor(id))))
            .ToList();

    /// <summary>Each exercise in the cycle's plans once, A–Z, with the plans that contain it.</summary>
    private static List<PlannedExercise> PlannedExercisesOf(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyDictionary<Guid, Exercise> exercises)
    {
        var cyclePlans = routine.Days
            .Where(id => id is { } pid && plans.ContainsKey(pid))
            .Select(id => plans[id!.Value])
            .DistinctBy(p => p.Id)
            .ToList();
        return cyclePlans
            .SelectMany(p => p.ExerciseIds.Where(exercises.ContainsKey).Select(id => (Exercise: exercises[id], Plan: p)))
            .GroupBy(x => x.Exercise.Id)
            .Select(g => new PlannedExercise(g.First().Exercise, g.Select(x => x.Plan).DistinctBy(p => p.Id).ToList()))
            .OrderBy(p => p.Exercise.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static List<MuscleExercises> MuscleExercisesOf(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyDictionary<Guid, Exercise> exercises)
    {
        var cycle = CycleExercises(routine, plans, exercises);

        List<ExerciseUse> Uses(Muscle muscle, Func<decimal, bool> factor) => cycle
            .Select(x => x.Exercise)
            .Where(e => e.Targets.Any(t => t.Muscle == muscle && factor(t.Factor)))
            .GroupBy(e => e.Id)
            .Select(g => new ExerciseUse(g.First(), g.Count()))
            .OrderBy(u => u.Exercise.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return Enum.GetValues<Muscle>().Select(muscle =>
        {
            var primary = Uses(muscle, f => f >= 1.0m);
            var secondary = Uses(muscle, f => f < 1.0m);
            var ids = primary.Select(u => u.Exercise.Id).ToHashSet();
            var sets = cycle.Where(x => ids.Contains(x.Exercise.Id)).Sum(x => x.Sets);
            return new MuscleExercises(muscle, MuscleGroups.BodyPartOf(muscle), sets, primary, secondary);
        }).ToList();
    }

    /// <summary>
    /// One cycle of the current pattern: each expected set of a plan exercise adds its target factors.
    /// Day changes are ignored. Per body part a set counts once, with its largest factor there (as MuscleVolume does).
    /// </summary>
    private static PlannedSpread PlannedOf(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyDictionary<Guid, Exercise> exercises)
    {
        var planned = CycleExercises(routine, plans, exercises);

        var perMuscle = Enum.GetValues<Muscle>().ToDictionary(m => m, _ => 0m);
        foreach (var (exercise, sets) in planned)
            foreach (var target in exercise.Targets)
                perMuscle[target.Muscle] += target.Factor * sets;

        var perBodyPart = Enum.GetValues<BodyPart>().ToDictionary(part => part, part => planned.Sum(x => x.Sets * x.Exercise.Targets
            .Where(t => MuscleGroups.BodyPartOf(t.Muscle) == part)
            .Select(t => t.Factor)
            .DefaultIfEmpty(0m)
            .Max()));

        return new PlannedSpread(perMuscle, perBodyPart);
    }
}
