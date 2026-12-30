using System.Text.Json.Serialization;

namespace Repwise.Core.Domain;

public sealed record Workout : Entity
{
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? EndedAt { get; init; }
    public string? Notes { get; init; }

    /// <summary>The plan this workout started from, if any. Name is a copy so history survives plan edits.</summary>
    public Guid? PlanId { get; init; }
    public string? PlanName { get; init; }
    /// <summary>The plan's exercises as they were at start. Never changes afterwards.</summary>
    public IReadOnlyList<Guid> PlannedExerciseIds { get; init; } = [];
    /// <summary>
    /// Expected sets per planned exercise, copied from the plan at start. Never changes afterwards.
    /// Empty for workouts without a plan and for workouts saved before plans had sets.
    /// </summary>
    public IReadOnlyDictionary<Guid, int> ExpectedSets { get; init; } = new Dictionary<Guid, int>();
    /// <summary>This workout's own card list: starts as the plan, then follows swaps, removals and additions.</summary>
    public IReadOnlyList<Guid> ExerciseIds { get; init; } = [];

    [JsonIgnore]
    public bool IsActive => EndedAt is null;
}
