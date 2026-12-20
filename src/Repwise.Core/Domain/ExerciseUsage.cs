namespace Repwise.Core.Domain;

public static class ExerciseUsage
{
    /// <summary>True when a logged set, a workout's exercise list or planned exercises, or a plan still points at the exercise.</summary>
    public static bool IsUsed(Guid exerciseId, IEnumerable<WorkoutSet> sets, IEnumerable<Workout> workouts, IEnumerable<WorkoutPlan> plans) =>
        sets.Any(s => s.DeletedAt is null && s.ExerciseId == exerciseId)
        || workouts.Any(w => w.DeletedAt is null && (w.ExerciseIds.Contains(exerciseId) || w.PlannedExerciseIds.Contains(exerciseId)))
        || plans.Any(p => p.DeletedAt is null && p.ExerciseIds.Contains(exerciseId));
}
