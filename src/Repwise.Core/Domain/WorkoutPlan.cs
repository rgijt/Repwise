namespace Repwise.Core.Domain;

/// <summary>A named starting list of exercises, in training order. Holds no targets.</summary>
public sealed record WorkoutPlan : Entity
{
    public required string Name { get; init; }
    public IReadOnlyList<Guid> ExerciseIds { get; init; } = [];
    /// <summary>Archived plans are hidden from the Start screen but kept.</summary>
    public bool IsArchived { get; init; }
}
