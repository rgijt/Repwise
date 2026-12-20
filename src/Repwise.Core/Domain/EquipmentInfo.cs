namespace Repwise.Core.Domain;

/// <summary>Labels, name words and rules for equipment and cable attachments.</summary>
public static class EquipmentInfo
{
    public static IReadOnlyList<Equipment> UiOrder { get; } =
    [
        Equipment.Barbell, Equipment.EzBar, Equipment.MultiGripBar, Equipment.TrapBar, Equipment.SmithMachine,
        Equipment.Dumbbell, Equipment.Kettlebell, Equipment.Cable, Equipment.Machine, Equipment.AssistedMachine,
        Equipment.ResistanceBand, Equipment.Bodyweight, Equipment.Other,
    ];

    public static string Label(Equipment equipment) => equipment switch
    {
        Equipment.EzBar => "EZ Bar",
        Equipment.MultiGripBar => "Multi-Grip Bar",
        Equipment.TrapBar => "Trap Bar",
        Equipment.SmithMachine => "Smith Machine",
        Equipment.ResistanceBand => "Resistance Band",
        Equipment.AssistedMachine => "Assisted Machine",
        _ => equipment.ToString(),
    };

    /// <summary>The word the equipment adds to a variation name; null when it adds none.</summary>
    public static string? NameWord(Equipment equipment) => equipment switch
    {
        Equipment.Bodyweight or Equipment.Other => null,
        Equipment.AssistedMachine => "Assisted",
        _ => Label(equipment),
    };

    public static bool AllowsSingleArm(Equipment equipment) => equipment is
        Equipment.Dumbbell or Equipment.Machine or Equipment.Cable or Equipment.Bodyweight
        or Equipment.Other or Equipment.Kettlebell or Equipment.ResistanceBand;

    public static string Label(Attachment? attachment) => attachment switch
    {
        null => "Handle / none",
        Attachment.StraightBar => "Straight Bar",
        Attachment.EzBar => "EZ Bar",
        Attachment.VBar => "V-Bar",
        Attachment.LatBar => "Lat Bar",
        var a => a.ToString()!,
    };

    public static string? NameWord(Attachment? attachment) =>
        attachment is null or Attachment.Other ? null : Label(attachment);
}
