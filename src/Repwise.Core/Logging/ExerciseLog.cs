using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

/// <summary>One workout's sets of an exercise, in the order they were logged.</summary>
public sealed record ExerciseLogSession(Workout Workout, IReadOnlyList<WorkoutSet> Sets);

/// <summary>Every logged set of an exercise, warm-ups included, grouped per workout.</summary>
public static class ExerciseLog
{
    /// <summary>Newest workout first. Deleted sets, deleted workouts and workouts without the exercise are left out.</summary>
    public static IReadOnlyList<ExerciseLogSession> For(Guid exerciseId, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> allSets)
    {
        var sets = allSets
            .Where(s => s.ExerciseId == exerciseId && s.DeletedAt is null)
            .ToLookup(s => s.WorkoutId);

        return workouts
            .Where(w => w.DeletedAt is null && sets.Contains(w.Id))
            .OrderByDescending(w => w.StartedAt)
            .Select(w => new ExerciseLogSession(w, sets[w.Id].OrderBy(s => s.Order).ToList()))
            .ToList();
    }
}
