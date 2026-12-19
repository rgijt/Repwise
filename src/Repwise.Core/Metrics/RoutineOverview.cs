using Repwise.Core.Domain;

namespace Repwise.Core.Metrics;

/// <summary>A workout during a routine, with what the routine had scheduled on its date.</summary>
/// <param name="Day">The routine's day for the workout's local date (null if the routine says nothing about it).</param>
/// <param name="IsOffPlan">True unless the day is a training day and the workout started from that day's plan.</param>
public sealed record RoutineWorkout(Workout Workout, int WorkingSets, IReadOnlyList<string> ExerciseNames, RoutineDay? Day, bool IsOffPlan);

/// <summary>
/// A working set during a routine. <see cref="IsPr"/> marks the exercise's best set within the routine,
/// when it beats the best set from before the routine started.
/// </summary>
public sealed record RoutineSet(WorkoutSet Set, DateOnly Date, bool IsPr);

/// <summary>An exercise done during a routine: its working sets, newest first, at most one of them the PR.</summary>
public sealed record RoutineExercise(Exercise Exercise, IReadOnlyList<RoutineSet> Sets)
{
    public RoutineSet? Pr => Sets.SingleOrDefault(s => s.IsPr);
}

/// <summary>Exercises per cycle, weighted by target factor (primary 1.0, secondary 0.5).</summary>
public sealed record PlannedSpread(IReadOnlyDictionary<Muscle, decimal> PerMuscle, IReadOnlyDictionary<BodyPart, decimal> PerBodyPart);

/// <summary>An exercise and how many times it appears in one cycle of a routine.</summary>
public sealed record ExerciseUse(Exercise Exercise, int Times);

/// <summary>
/// One muscle's exercises in a routine's cycle. <see cref="Count"/> counts every occurrence of an exercise with this
/// muscle as a primary target; <see cref="Secondary"/> lists those that train it as a secondary target (not counted).
/// Both lists are A–Z with each exercise once.
/// </summary>
public sealed record MuscleExercises(Muscle Muscle, BodyPart BodyPart, int Count, IReadOnlyList<ExerciseUse> Primary, IReadOnlyList<ExerciseUse> Secondary);

/// <summary>An exercise in a routine's plans, with the plans it is in (in cycle order, each once).</summary>
public sealed record PlannedExercise(Exercise Exercise, IReadOnlyList<WorkoutPlan> Plans);

/// <param name="Range">The elapsed range, or null before the start or for a draft.</param>
public sealed record RoutineOverviewReport(
    Period? Range,
    IReadOnlyList<RoutineWorkout> Workouts,
    IReadOnlyList<RoutineExercise> Exercises,
    PlannedSpread Planned,
    IReadOnlyList<MuscleExercises> MuscleExercises,
    IReadOnlyList<PlannedExercise> PlannedExercises);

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
            PlannedExercisesOf(routine, plans, exercises));
    }

    /// <summary>
    /// Working sets per exercise, newest first. The routine's best set (ties: earliest) is the PR when it is strictly
    /// better than the best working set from before the start date; no earlier set means no PR.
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
                var pr = PrOf(exercise.ProgressionType, earlierByExercise[g.Key].ToList(), g.Select(x => x.Set).ToList());
                var newestFirst = g.Reverse().Select(x => new RoutineSet(x.Set, x.Date, ReferenceEquals(x.Set, pr))).ToList();
                return (Exercise: new RoutineExercise(exercise, newestFirst), LastIndex: chronological.FindLastIndex(x => x.Set.ExerciseId == g.Key));
            })
            .OrderByDescending(x => x.LastIndex)
            .Select(x => x.Exercise)
            .ToList();
    }

    /// <summary>
    /// The routine's PR set: its best set when strictly better than the earlier best; null without earlier sets.
    /// Bodyweight sets are only compared like for like (with or without added weight), so an unweighted set
    /// never "beats" a weighted one or the other way round.
    /// </summary>
    private static WorkoutSet? PrOf(ProgressionType type, List<WorkoutSet> earlier, List<WorkoutSet> inRoutine)
    {
        if (earlier.Count == 0) return null;
        var earlierBest = BestSet.Pick(type, earlier);
        var candidates = type == ProgressionType.Bodyweight
            ? inRoutine.Where(s => (s.WeightKg == 0) == (earlierBest.WeightKg == 0)).ToList()
            : inRoutine;
        if (candidates.Count == 0) return null;
        var best = BestSet.Pick(type, candidates);
        return ReferenceEquals(BestSet.Pick(type, [earlierBest, best]), best) ? best : null;
    }

    /// <summary>
    /// Every exercise occurrence in one cycle of the current pattern: training days whose plan exists, each of its
    /// exercises that exists (archived included). Day changes are ignored.
    /// </summary>
    private static List<Exercise> CycleExercises(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyDictionary<Guid, Exercise> exercises) =>
        routine.Days
            .Where(id => id is { } pid && plans.ContainsKey(pid))
            .SelectMany(id => plans[id!.Value].ExerciseIds)
            .Where(exercises.ContainsKey)
            .Select(id => exercises[id])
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
            .Where(e => e.Targets.Any(t => t.Muscle == muscle && factor(t.Factor)))
            .GroupBy(e => e.Id)
            .Select(g => new ExerciseUse(g.First(), g.Count()))
            .OrderBy(u => u.Exercise.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return Enum.GetValues<Muscle>().Select(muscle =>
        {
            var primary = Uses(muscle, f => f >= 1.0m);
            var secondary = Uses(muscle, f => f < 1.0m);
            return new MuscleExercises(muscle, MuscleGroups.BodyPartOf(muscle), primary.Sum(u => u.Times), primary, secondary);
        }).ToList();
    }

    /// <summary>
    /// One cycle of the current pattern: each plan exercise adds its target factors. Day changes are ignored.
    /// Per body part an exercise counts once, with its largest factor there (as MuscleVolume counts a set).
    /// </summary>
    private static PlannedSpread PlannedOf(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyDictionary<Guid, Exercise> exercises)
    {
        var planned = CycleExercises(routine, plans, exercises);

        var perMuscle = Enum.GetValues<Muscle>().ToDictionary(m => m, _ => 0m);
        foreach (var target in planned.SelectMany(e => e.Targets))
            perMuscle[target.Muscle] += target.Factor;

        var perBodyPart = Enum.GetValues<BodyPart>().ToDictionary(part => part, part => planned.Sum(e => e.Targets
            .Where(t => MuscleGroups.BodyPartOf(t.Muscle) == part)
            .Select(t => t.Factor)
            .DefaultIfEmpty(0m)
            .Max()));

        return new PlannedSpread(perMuscle, perBodyPart);
    }
}
