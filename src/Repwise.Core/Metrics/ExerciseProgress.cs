using Repwise.Core.Domain;

namespace Repwise.Core.Metrics;

public static class ExerciseProgress
{
    /// <summary>
    /// One entry per non-deleted workout with at least one working set of <paramref name="exercise"/>, oldest first.
    /// </summary>
    public static IReadOnlyList<SessionProgress> Build(Exercise exercise, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets)
    {
        var type = exercise.ProgressionType;
        var setsByWorkout = sets
            .Where(s => s.ExerciseId == exercise.Id && !s.IsWarmup && s.DeletedAt is null)
            .GroupBy(s => s.WorkoutId)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.Order).ToList());

        var result = new List<SessionProgress>();
        var earlierSets = new List<WorkoutSet>();
        foreach (var workout in workouts.Where(w => w.DeletedAt is null).OrderBy(w => w.StartedAt))
        {
            if (!setsByWorkout.TryGetValue(workout.Id, out var working)) continue;

            var session = Summarize(type, workout, working, earlierSets);
            var previous = result.LastOrDefault(p => p.Metric == session.Metric);
            var change = previous is null ? (decimal?)null : session.PrimaryValue - previous.PrimaryValue;
            var improved = change is { } c && (session.Metric == PrimaryMetric.Assistance ? c < 0 : c > 0);
            result.Add(session with { ChangeFromPrevious = change, IsImprovement = improved });
            earlierSets.AddRange(working);
        }
        return result;
    }

    /// <summary>
    /// The set that holds the current record: the best of the sessions' best sets, ties going to the earliest.
    /// Null when there are no sessions. <paramref name="sessions"/> are those returned by <see cref="Build"/>.
    /// </summary>
    public static WorkoutSet? CurrentPr(ProgressionType type, IReadOnlyList<SessionProgress> sessions) =>
        sessions.Count > 0 ? BestSet.Pick(type, sessions.Select(s => s.BestSet).ToList()) : null;

    private static SessionProgress Summarize(ProgressionType type, Workout workout, List<WorkoutSet> working, List<WorkoutSet> earlier)
    {
        var hasPr = working.Any(s => PersonalRecords.Detect(type, earlier, s) != PrKind.None);

        if (type == ProgressionType.Assisted)
        {
            var best = BestSet.Pick(type, working);
            return new(workout.Id, workout.StartedAt, working, best, null, null, null, null, null,
                best.WeightKg, PrimaryMetric.Assistance, best.WeightKg, null, false, hasPr);
        }

        var loaded = type == ProgressionType.Bodyweight ? working.Where(s => s.WeightKg > 0).ToList() : working;
        var unloaded = type == ProgressionType.Bodyweight ? working.Where(s => s.WeightKg == 0).ToList() : [];

        var bestLoaded = loaded.Count > 0 ? BestSet.Pick(ProgressionType.Weighted, loaded) : null;
        decimal? bestScore = bestLoaded is null ? null : SetScore.Calculate(bestLoaded.WeightKg, bestLoaded.Reps);
        decimal? heaviest = loaded.Count > 0 ? loaded.Max(s => s.WeightKg) : null;
        decimal? volume = loaded.Count > 0 ? loaded.Sum(s => s.WeightKg * s.Reps) : null;

        var bestUnloaded = unloaded.Count > 0 ? BestSet.Pick(ProgressionType.Bodyweight, unloaded) : null;
        int? maxReps = bestUnloaded?.Reps;
        int? totalReps = unloaded.Count > 0 ? unloaded.Sum(s => s.Reps) : null;

        return bestUnloaded is not null
            ? new(workout.Id, workout.StartedAt, working, bestUnloaded, bestScore, heaviest, volume, maxReps, totalReps,
                null, PrimaryMetric.Reps, maxReps!.Value, null, false, hasPr)
            : new(workout.Id, workout.StartedAt, working, bestLoaded!, bestScore, heaviest, volume, null, null,
                null, PrimaryMetric.Score, bestScore!.Value, null, false, hasPr);
    }
}
