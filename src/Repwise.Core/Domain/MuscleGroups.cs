namespace Repwise.Core.Domain;

public static class MuscleGroups
{
    private static readonly Dictionary<BodyPart, Muscle[]> Groups = new()
    {
        [BodyPart.Chest] = [Muscle.Chest],
        [BodyPart.Back] = [Muscle.Lats, Muscle.UpperBack, Muscle.LowerBack, Muscle.Traps],
        [BodyPart.Shoulders] = [Muscle.FrontDelts, Muscle.SideDelts, Muscle.RearDelts],
        [BodyPart.Arms] = [Muscle.Biceps, Muscle.Triceps, Muscle.Forearms],
        [BodyPart.Legs] = [Muscle.Quads, Muscle.Hamstrings, Muscle.Glutes, Muscle.Calves, Muscle.Adductors],
        [BodyPart.Core] = [Muscle.Abs, Muscle.Obliques],
    };

    private static readonly Dictionary<Muscle, BodyPart> Owner =
        Groups.SelectMany(g => g.Value.Select(m => (m, g.Key))).ToDictionary(x => x.m, x => x.Key);

    public static BodyPart BodyPartOf(Muscle muscle) => Owner[muscle];

    public static IReadOnlyList<Muscle> MusclesOf(BodyPart bodyPart) => Groups[bodyPart];
}
