namespace Repwise.Core.Domain;

/// <summary>A movement such as "Hammer Curl"; its variations are exercises that point back to it.</summary>
public sealed record ExerciseFamily : Entity
{
    public const int DefaultRestSeconds = 120;
    public const int MinRestSeconds = 15;
    public const int MaxRestSeconds = 600;
    public const int RestStepSeconds = 15;

    public required string Name { get; init; }
    public IReadOnlyList<MuscleTarget> Targets { get; init; } = [];
    public bool IsCustom { get; init; }
    /// <summary>Rest after a set of any variation. Data saved before this existed reads as 2:00.</summary>
    public int RestSeconds { get; init; } = DefaultRestSeconds;
}
