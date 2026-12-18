using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

/// <summary>Which exercise cards a workout shows, in which order, and how it differs from its plan.</summary>
public static class WorkoutLayout
{
    /// <summary>
    /// Active: the workout's own list, then any logged exercise not in it.
    /// Finished: the order exercises were actually done (first set), then unlogged exercises added
    /// outside the plan (planned ones that were not done appear in <see cref="Skipped"/> instead).
    /// </summary>
    public static IReadOnlyList<Guid> CardOrder(Workout workout, IReadOnlyList<WorkoutSet> sets)
    {
        var logged = DoneOrder(sets);
        if (workout.IsActive)
            return workout.ExerciseIds.Concat(logged).Distinct().ToList();

        var unloggedAdditions = workout.ExerciseIds
            .Where(id => !logged.Contains(id) && !workout.PlannedExerciseIds.Contains(id));
        return logged.Concat(unloggedAdditions).Distinct().ToList();
    }

    /// <summary>Planned exercises with no sets, in plan order. Empty while the workout is active.</summary>
    public static IReadOnlyList<Guid> Skipped(Workout workout, IReadOnlyList<WorkoutSet> sets)
    {
        if (workout.IsActive) return [];
        var logged = sets.Select(s => s.ExerciseId).ToHashSet();
        return workout.PlannedExerciseIds.Where(id => !logged.Contains(id)).ToList();
    }

    public static bool IsNotInPlan(Workout workout, Guid exerciseId) =>
        workout.PlanId is not null && !workout.PlannedExerciseIds.Contains(exerciseId);

    private static List<Guid> DoneOrder(IReadOnlyList<WorkoutSet> sets) =>
        sets.OrderBy(s => s.Order).Select(s => s.ExerciseId).Distinct().ToList();
}
