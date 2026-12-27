namespace Repwise.Core.Domain;

public enum BodyPart { Chest, Back, Shoulders, Arms, Legs, Core }

public enum Muscle
{
    Chest,
    Lats, UpperBack, LowerBack, Traps,
    FrontDelts, SideDelts, RearDelts,
    Biceps, Triceps, Forearms,
    Quads, Hamstrings, Glutes, Calves, Adductors,
    Abs, Obliques,
}

/// <summary>Stored as numbers: existing values never change, new ones are appended.</summary>
public enum Equipment
{
    Barbell, Dumbbell, Machine, Cable, Bodyweight, Other,
    EzBar, MultiGripBar, TrapBar, SmithMachine, Kettlebell, ResistanceBand, AssistedMachine,
}

/// <summary>What is clipped to a cable. Only valid with <see cref="Equipment.Cable"/>; none = plain handle.</summary>
public enum Attachment { Rope, StraightBar, EzBar, VBar, LatBar, Cuff, Other }

/// <summary>Bench or body angle of a variation; none = not set. Stored as numbers: existing values never change, new ones are appended.</summary>
public enum Direction { Incline, Decline }

/// <summary>How progress is measured for an exercise.</summary>
public enum ProgressionType
{
    /// <summary>Heavier and/or more reps; measured with the set score.</summary>
    Weighted,
    /// <summary>Reps when no weight is added; set score when weight is added.</summary>
    Bodyweight,
    /// <summary>Logged weight is assistance: lower is better.</summary>
    Assisted,
}
