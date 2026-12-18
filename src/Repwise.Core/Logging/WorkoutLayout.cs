using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

/// <summary>Which exercise cards a workout shows, in which order, and how it differs from its plan.</summary>
public static class WorkoutLayout
{
    /// <summary>
    /// Active: the workout's own list, then any logged exercise not in it.
    /// Finished: the order exercises were actually done (first set), then unlogged exercises added
    /// outside the plan (planned ones that were not done appear in <see cref="Skipped"/> instead).
    /// <paramref name="pinned"/>: exercises the user picked or edited on screen just now; they keep a card
    /// even without sets, so a skipped exercise can be logged afterwards.
    /// </summary>
    public static IReadOnlyList<Guid> CardOrder(Workout workout, IReadOnlyList<WorkoutSet> sets, IReadOnlyCollection<Guid>? pinned = null)
    {
        var logged = DoneOrder(sets);
        if (workout.IsActive)
            return workout.ExerciseIds.Concat(logged).Distinct().ToList();

        var unloggedAdditions = workout.ExerciseIds
            .Where(id => !logged.Contains(id) && !workout.PlannedExerciseIds.Contains(id));
        return logged.Concat(unloggedAdditions).Concat(pinned ?? []).Distinct().ToList();
    }

    /// <summary>Planned exercises with no sets and no pinned card, in plan order. Empty while the workout is active.</summary>
    public static IReadOnlyList<Guid> Skipped(Workout workout, IReadOnlyList<WorkoutSet> sets, IReadOnlyCollection<Guid>? pinned = null)
    {
        if (workout.IsActive) return [];
        var shown = sets.Select(s => s.ExerciseId).Concat(pinned ?? []).ToHashSet();
        return workout.PlannedExerciseIds.Where(id => !shown.Contains(id)).ToList();
    }

    public static bool IsNotInPlan(Workout workout, Guid exerciseId) =>
        workout.PlanId is not null && !workout.PlannedExerciseIds.Contains(exerciseId);

    private static List<Guid> DoneOrder(IReadOnlyList<WorkoutSet> sets) =>
        sets.OrderBy(s => s.Order).Select(s => s.ExerciseId).Distinct().ToList();
}
