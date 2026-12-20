namespace Repwise.Core.Domain;

/// <summary>A movement such as "Hammer Curl"; its variations are exercises that point back to it.</summary>
public sealed record ExerciseFamily : Entity
{
    public required string Name { get; init; }
    public IReadOnlyList<MuscleTarget> Targets { get; init; } = [];
    public bool IsCustom { get; init; }
}
