using Repwise.Core.Domain;

namespace Repwise.Core.Metrics;

/// <summary>Which working set is the best one, per progression type. Shared by the Progress tab and the routine overview.</summary>
public static class BestSet
{
    /// <summary>
    /// The best of <paramref name="workingSets"/> (non-empty). Ties go to the first set in input order.
    /// Weighted: highest set score. Assisted: least assistance, then most reps.
    /// Bodyweight: most reps without added weight when there are such sets, else highest set score.
    /// </summary>
    public static WorkoutSet Pick(ProgressionType type, IReadOnlyList<WorkoutSet> workingSets)
    {
        if (type == ProgressionType.Assisted)
            return workingSets.OrderBy(s => s.WeightKg).ThenByDescending(s => s.Reps).First();

        if (type == ProgressionType.Bodyweight && workingSets.Any(s => s.WeightKg == 0))
            return workingSets.Where(s => s.WeightKg == 0).OrderByDescending(s => s.Reps).First();

        return workingSets.OrderByDescending(s => SetScore.Calculate(s.WeightKg, s.Reps)).First();
    }
}
