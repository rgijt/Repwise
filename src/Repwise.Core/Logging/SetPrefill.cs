using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

public static class SetPrefill
{
    /// <summary>
    /// Values to prefill for the next set: the last set of this exercise in the current workout,
    /// else the first working set of the previous session, else 0 kg × 8.
    /// </summary>
    public static (decimal WeightKg, int Reps) For(Guid exerciseId, IReadOnlyList<WorkoutSet> currentWorkoutSets,
        IReadOnlyList<WorkoutSet> previousSessionSets)
    {
        var last = currentWorkoutSets.Where(s => s.ExerciseId == exerciseId).MaxBy(s => s.Order);
        if (last is not null) return (last.WeightKg, last.Reps);

        var first = previousSessionSets.Where(s => s.ExerciseId == exerciseId && !s.IsWarmup).MinBy(s => s.Order);
        return first is not null ? (first.WeightKg, first.Reps) : (0m, 8);
    }
}
