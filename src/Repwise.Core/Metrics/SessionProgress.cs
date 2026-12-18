using Repwise.Core.Domain;

namespace Repwise.Core.Metrics;

/// <summary>The number a session is judged by.</summary>
public enum PrimaryMetric
{
    /// <summary>Best set score (higher is better).</summary>
    Score,
    /// <summary>Most reps in one set without added weight (higher is better).</summary>
    Reps,
    /// <summary>Least assistance used (lower is better).</summary>
    Assistance,
}

/// <summary>How one exercise went in one workout.</summary>
public sealed record SessionProgress(
    Guid WorkoutId,
    DateTimeOffset Date,
    IReadOnlyList<WorkoutSet> WorkingSets,
    WorkoutSet BestSet,
    decimal? BestScore,
    decimal? HeaviestKg,
    decimal? VolumeKg,
    int? MaxReps,
    int? TotalReps,
    decimal? LowestAssistanceKg,
    PrimaryMetric Metric,
    decimal PrimaryValue,
    decimal? ChangeFromPrevious,
    bool IsImprovement,
    bool HasPr);
