namespace Repwise.Core.Domain;

public sealed record WorkoutSet : Entity
{
    public Guid WorkoutId { get; init; }
    public Guid ExerciseId { get; init; }
    public int Order { get; init; }
    /// <summary>Weight in kg. Bodyweight exercises: added weight. Assisted: assistance.</summary>
    public decimal WeightKg { get; init; }
    public int Reps { get; init; }
    public bool IsWarmup { get; init; }
    public DateTimeOffset CompletedAt { get; init; }
}
