using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class SeedCatalogTests
{
    private static Exercise Named(string name) => SeedCatalog.Exercises.Single(e => e.Name == name);

    [Fact]
    public void Counts_AreFamiliesAndVariations()
    {
        Assert.Equal(43, SeedCatalog.Families.Count);
        Assert.Equal(123, SeedCatalog.Exercises.Count);
    }

    [Fact]
    public void EveryLegacyId_IsStillASeed()
    {
        Assert.Equal(54, LegacySeedTargets.ById.Count);
        var ids = SeedCatalog.Exercises.Select(e => e.Id).ToHashSet();
        Assert.Subset(ids, LegacySeedTargets.ById.Keys.ToHashSet());
    }

    [Fact]
    public void FamilyIds_AreUnique_AndEveryExerciseHasAKnownFamily()
    {
        var familyIds = SeedCatalog.Families.Select(f => f.Id).ToList();
        Assert.Equal(familyIds.Count, familyIds.Distinct().Count());
        Assert.All(SeedCatalog.Exercises, e => Assert.Contains(e.FamilyId!.Value, familyIds));
    }

    [Fact]
    public void Variations_AreUniqueWithinFamily()
    {
        var keys = SeedCatalog.Exercises.Select(e => (e.FamilyId, e.Equipment, e.Attachment, e.SingleArm, e.Seated, e.Direction)).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [Fact]
    public void AttachmentOnlyOnCable() =>
        Assert.All(SeedCatalog.Exercises.Where(e => e.Attachment is not null), e => Assert.Equal(Equipment.Cable, e.Equipment));

    [Fact]
    public void SingleArmOnlyWhereAllowed() =>
        Assert.All(SeedCatalog.Exercises.Where(e => e.SingleArm), e => Assert.True(EquipmentInfo.AllowsSingleArm(e.Equipment)));

    [Fact]
    public void ExercisesShareTheirFamilysTargets()
    {
        foreach (var e in SeedCatalog.Exercises)
            Assert.Equal(SeedCatalog.Families.Single(f => f.Id == e.FamilyId).Targets, e.Targets);
    }

    [Fact]
    public void Ids_AreUnique_AndNotEmpty()
    {
        var ids = SeedCatalog.Exercises.Select(e => e.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, ids);
    }

    [Fact]
    public void Names_AreUnique_CaseInsensitive()
    {
        var names = SeedCatalog.Exercises.Select(e => e.Name.ToLowerInvariant()).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void EveryFamily_HasAPrimaryTarget() =>
        Assert.All(SeedCatalog.Families, f => Assert.Contains(f.Targets, t => t.Factor == 1.0m));

    [Fact]
    public void Factors_AreOnlyHalfOrOne() =>
        Assert.All(SeedCatalog.Families.SelectMany(f => f.Targets), t => Assert.Contains(t.Factor, new[] { 0.5m, 1.0m }));

    [Fact]
    public void EveryBodyPart_HasAPrimaryExercise()
    {
        foreach (var part in Enum.GetValues<BodyPart>())
            Assert.Contains(SeedCatalog.Exercises, e => e.Targets.Any(t => t.Factor == 1.0m && MuscleGroups.BodyPartOf(t.Muscle) == part));
    }

    [Fact]
    public void Ids_AreStableAcrossCalls() =>
        Assert.Equal(SeedCatalog.Exercises.Select(e => e.Id), SeedCatalog.Exercises.Select(e => e.Id));

    [Fact]
    public void HammerCurl_HasTheOwnersSix()
    {
        var family = SeedCatalog.Families.Single(f => f.Name == "Hammer Curl");
        var names = SeedCatalog.Exercises.Where(e => e.FamilyId == family.Id).Select(e => e.Name).ToHashSet();
        Assert.Equal(
            new HashSet<string>
            {
                "Dumbbell Hammer Curl", "Single Arm Dumbbell Hammer Curl", "Rope Cable Hammer Curl",
                "Single Arm Cable Hammer Curl", "Single Arm Rope Cable Hammer Curl", "Multi-Grip Bar Hammer Curl",
            }, names);
    }

    [Theory]
    [InlineData("0f1d0e0a-486f-4056-b130-7ccd1c75bfea", "Barbell Bench Press")]
    [InlineData("a28b9249-37ae-4fdb-80f0-cc797d710507", "Rope Cable Hammer Curl")]
    [InlineData("f7885957-4f32-468f-9191-66ca0ce99721", "Cable Fly")]
    [InlineData("4caba955-c547-4d34-b61c-1cbc821937b2", "Barbell Shoulder Press")]
    [InlineData("480aacee-9ab5-4acc-ab4f-31a202fb3f8a", "Assisted Dip")]
    [InlineData("4a2903fe-5896-4245-ad36-36f2cf337b2b", "Machine Hip Adduction")]
    [InlineData("473c2d32-4531-4138-ac32-cd52321d0a9b", "Rope Cable Face Pull")]
    public void KeptIds_GetNewNames(string id, string name) =>
        Assert.Equal(name, SeedCatalog.Exercises.Single(e => e.Id == Guid.Parse(id)).Name);

    [Fact]
    public void AssistedVariations_AreAssistedMachine_AndLowerIsBetter()
    {
        foreach (var name in new[] { "Assisted Dip", "Assisted Pull-Up", "Assisted Chin-Up" })
        {
            var e = Named(name);
            Assert.Equal(Equipment.AssistedMachine, e.Equipment);
            Assert.True(e.LowerIsBetter);
        }
        Assert.Equal(3, SeedCatalog.Exercises.Count(e => e.LowerIsBetter));
    }

    [Fact]
    public void Row_HasUpperBackAndLatsPrimary()
    {
        var row = SeedCatalog.Families.Single(f => f.Name == "Row");
        Assert.Equal([Muscle.UpperBack, Muscle.Lats], row.Targets.Where(t => t.Factor == 1.0m).Select(t => t.Muscle).ToArray());
    }

    [Fact]
    public void BenchPress_MapsChestTricepsFrontDelts()
    {
        var targets = Named("Barbell Bench Press").Targets.OrderBy(t => t.Muscle).ToList();
        Assert.Equal(
            [new MuscleTarget(Muscle.Chest, 1.0m), new MuscleTarget(Muscle.FrontDelts, 0.5m), new MuscleTarget(Muscle.Triceps, 0.5m)],
            targets);
    }

    [Theory]
    [InlineData("Machine Incline Chest Press", Equipment.Machine, Muscle.Chest)]
    [InlineData("Cable Chest Press", Equipment.Cable, Muscle.Chest)]
    [InlineData("Machine Shoulder Press", Equipment.Machine, Muscle.FrontDelts)]
    [InlineData("Cable Bayesian Curl", Equipment.Cable, Muscle.Biceps)]
    [InlineData("Cable Wrist Curl", Equipment.Cable, Muscle.Forearms)]
    [InlineData("Barbell Upright Row", Equipment.Barbell, Muscle.SideDelts)]
    [InlineData("Cable Overhead Triceps Extension", Equipment.Cable, Muscle.Triceps)]
    [InlineData("Cuff Cable Hip Adduction", Equipment.Cable, Muscle.Adductors)]
    public void Catalog_ContainsPlanExercises(string name, Equipment equipment, Muscle primary)
    {
        var exercise = Named(name);
        Assert.Equal(equipment, exercise.Equipment);
        Assert.Equal(primary, exercise.Targets.First(t => t.Factor == 1.0m).Muscle);
    }
}
