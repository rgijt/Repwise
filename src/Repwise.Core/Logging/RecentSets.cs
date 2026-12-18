using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

public sealed record RecentSet(DateTimeOffset Date, WorkoutSet Set);

/// <summary>The latest sets of an exercise, warm-ups included, from workouts before the current one.</summary>
public static class RecentSets
{
    /// <summary>Newest first, across workouts. Deleted sets and deleted workouts are left out.</summary>
    public static IReadOnlyList<RecentSet> For(Guid exerciseId, Workout current, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> allSets, int count = 3)
    {
        var earlier = workouts
            .Where(w => w.DeletedAt is null && w.Id != current.Id && w.StartedAt < current.StartedAt)
            .ToDictionary(w => w.Id);

        return allSets
            .Where(s => s.ExerciseId == exerciseId && s.DeletedAt is null && earlier.ContainsKey(s.WorkoutId))
            .Select(s => new RecentSet(earlier[s.WorkoutId].StartedAt, s))
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.Set.Order)
            .Take(count)
            .ToList();
    }
}
