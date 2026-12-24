using Repwise.Core.Domain;

namespace Repwise.Core.Metrics;

[Flags]
public enum PrKind
{
    None = 0,
    /// <summary>Highest set score ever (weighted).</summary>
    Score = 1,
    /// <summary>Most weight ever at this rep count (weighted).</summary>
    WeightAtReps = 2,
    /// <summary>Most reps ever at this weight (weighted).</summary>
    RepsAtWeight = 4,
    /// <summary>Most reps ever in one set (bodyweight, no added weight).</summary>
    MaxReps = 8,
    /// <summary>Least assistance ever at this rep count (assisted).</summary>
    LessAssistanceAtReps = 16,
    /// <summary>Most reps ever at this assistance (assisted).</summary>
    RepsAtAssistance = 32,
}

public static class PersonalRecords
{
    /// <summary>
    /// Which records <paramref name="candidate"/> breaks compared with earlier working sets of the same exercise.
    /// Nothing to compare against (first time) means no PR.
    /// </summary>
    public static PrKind Detect(ProgressionType type, IReadOnlyList<WorkoutSet> earlierWorkingSets, WorkoutSet candidate)
    {
        if (candidate.IsWarmup) return PrKind.None;
        var earlier = earlierWorkingSets.Where(s => !s.IsWarmup).ToList();

        return type switch
        {
            ProgressionType.Assisted => Assisted(earlier, candidate),
            ProgressionType.Bodyweight when candidate.WeightKg == 0 => MaxReps(earlier.Where(s => s.WeightKg == 0).ToList(), candidate),
            ProgressionType.Bodyweight => Weighted(earlier.Where(s => s.WeightKg > 0).ToList(), candidate),
            _ => Weighted(earlier, candidate),
        };
    }

    /// <summary>
    /// The one set to label as PR, on the workout screen and in the routine overview: the newest of
    /// <paramref name="orderedSets"/> (oldest first, one exercise) that is strictly better than every set before it,
    /// both <paramref name="earlierSets"/> and the ones preceding it in <paramref name="orderedSets"/>.
    /// Warm-ups and deleted sets are ignored; a set with nothing to compare against is not a record.
    /// Null when none qualifies.
    /// </summary>
    public static WorkoutSet? NewestRecord(ProgressionType type, IEnumerable<WorkoutSet> earlierSets, IEnumerable<WorkoutSet> orderedSets)
    {
        var previous = earlierSets.Where(Comparable).ToList();
        WorkoutSet? record = null;
        foreach (var set in orderedSets.Where(Comparable))
        {
            if (BeatsAll(type, previous, set)) record = set;
            previous.Add(set);
        }
        return record;

        static bool Comparable(WorkoutSet s) => !s.IsWarmup && s.DeletedAt is null;
    }

    /// <summary>
    /// Weighted: higher set score. Assisted: less assistance, or the same with more reps.
    /// Bodyweight: unweighted sets by reps and weighted sets by score, each only against its own kind.
    /// </summary>
    private static bool BeatsAll(ProgressionType type, List<WorkoutSet> previous, WorkoutSet c)
    {
        var rivals = type == ProgressionType.Bodyweight
            ? previous.Where(s => (s.WeightKg == 0) == (c.WeightKg == 0)).ToList()
            : previous;
        if (rivals.Count == 0) return false;

        return type switch
        {
            ProgressionType.Assisted => rivals.All(s => c.WeightKg < s.WeightKg || (c.WeightKg == s.WeightKg && c.Reps > s.Reps)),
            ProgressionType.Bodyweight when c.WeightKg == 0 => rivals.All(s => c.Reps > s.Reps),
            _ => rivals.All(s => SetScore.Calculate(c.WeightKg, c.Reps) > SetScore.Calculate(s.WeightKg, s.Reps)),
        };
    }

    private static PrKind Weighted(List<WorkoutSet> earlier, WorkoutSet c)
    {
        if (earlier.Count == 0) return PrKind.None;
        var pr = PrKind.None;
        if (SetScore.Calculate(c.WeightKg, c.Reps) > earlier.Max(s => SetScore.Calculate(s.WeightKg, s.Reps)))
            pr |= PrKind.Score;
        var sameReps = earlier.Where(s => s.Reps == c.Reps).ToList();
        if (sameReps.Count > 0 && c.WeightKg > sameReps.Max(s => s.WeightKg))
            pr |= PrKind.WeightAtReps;
        var sameWeight = earlier.Where(s => s.WeightKg == c.WeightKg).ToList();
        if (sameWeight.Count > 0 && c.Reps > sameWeight.Max(s => s.Reps))
            pr |= PrKind.RepsAtWeight;
        return pr;
    }

    private static PrKind MaxReps(List<WorkoutSet> earlier, WorkoutSet c) =>
        earlier.Count > 0 && c.Reps > earlier.Max(s => s.Reps) ? PrKind.MaxReps : PrKind.None;

    private static PrKind Assisted(List<WorkoutSet> earlier, WorkoutSet c)
    {
        if (earlier.Count == 0) return PrKind.None;
        var pr = PrKind.None;
        var sameReps = earlier.Where(s => s.Reps == c.Reps).ToList();
        if (sameReps.Count > 0 && c.WeightKg < sameReps.Min(s => s.WeightKg))
            pr |= PrKind.LessAssistanceAtReps;
        var sameAssist = earlier.Where(s => s.WeightKg == c.WeightKg).ToList();
        if (sameAssist.Count > 0 && c.Reps > sameAssist.Max(s => s.Reps))
            pr |= PrKind.RepsAtAssistance;
        return pr;
    }
}
