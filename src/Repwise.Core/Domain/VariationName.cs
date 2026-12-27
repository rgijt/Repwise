namespace Repwise.Core.Domain;

/// <summary>Builds "[Single Arm] [Seated] [Direction] [Attachment] [Equipment] [Family]" names.</summary>
public static class VariationName
{
    public static string For(string familyName, IReadOnlyList<MuscleTarget> familyTargets,
        Equipment equipment, Attachment? attachment, bool singleArm, bool seated, Direction? direction)
    {
        string?[] parts =
        [
            singleArm ? UnilateralLabel(familyTargets) : null,
            seated ? "Seated" : null,
            direction?.ToString(),
            EquipmentInfo.NameWord(attachment),
            EquipmentInfo.NameWord(equipment),
            familyName.Trim(),
        ];
        return string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    public static string UnilateralLabel(IReadOnlyList<MuscleTarget> familyTargets)
    {
        var primary = familyTargets.FirstOrDefault(t => t.Factor >= 1.0m);
        return primary is not null && MuscleGroups.BodyPartOf(primary.Muscle) == BodyPart.Legs
            ? "Single Leg" : "Single Arm";
    }
}
