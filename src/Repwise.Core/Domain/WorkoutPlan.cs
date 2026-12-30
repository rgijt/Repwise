namespace Repwise.Core.Domain;

/// <summary>A named starting list of exercises, in training order, with the sets expected of each.</summary>
public sealed record WorkoutPlan : Entity
{
    public const int DefaultSets = 3;
    public const int MinSets = 1;
    public const int MaxSets = 10;

    public required string Name { get; init; }
    public IReadOnlyList<Guid> ExerciseIds { get; init; } = [];
    /// <summary>Expected sets per exercise id; an exercise without an entry expects <see cref="DefaultSets"/>.</summary>
    public IReadOnlyDictionary<Guid, int> SetsPerExercise { get; init; } = new Dictionary<Guid, int>();
    /// <summary>Archived plans are hidden from the Start screen but kept.</summary>
    public bool IsArchived { get; init; }

    public int SetsFor(Guid exerciseId) =>
        Math.Clamp(SetsPerExercise.GetValueOrDefault(exerciseId, DefaultSets), MinSets, MaxSets);
}
