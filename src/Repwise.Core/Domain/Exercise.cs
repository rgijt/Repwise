using System.Text.Json.Serialization;

namespace Repwise.Core.Domain;

/// <summary>A muscle an exercise trains. Factor 1.0 = primary, 0.5 = secondary.</summary>
public sealed record MuscleTarget(Muscle Muscle, decimal Factor);

public sealed record Exercise : Entity
{
    public required string Name { get; init; }
    public Equipment Equipment { get; init; }
    public IReadOnlyList<MuscleTarget> Targets { get; init; } = [];
    /// <summary>Assisted machines: the logged weight is assistance.</summary>
    public bool LowerIsBetter { get; init; }
    /// <summary>The family this is a variation of; null only before migration.</summary>
    public Guid? FamilyId { get; init; }
    public Attachment? Attachment { get; init; }
    public bool SingleArm { get; init; }
    public bool Seated { get; init; }
    public Direction? Direction { get; init; }
    public bool IsCustom { get; init; }
    public bool IsArchived { get; init; }

    [JsonIgnore]
    public ProgressionType ProgressionType =>
        LowerIsBetter || Equipment == Equipment.AssistedMachine ? ProgressionType.Assisted
        : Equipment == Equipment.Bodyweight ? ProgressionType.Bodyweight
        : ProgressionType.Weighted;
}
