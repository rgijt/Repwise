using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class SeedExercisesTests
{
    private static Exercise Named(string name) => SeedExercises.All.Single(e => e.Name == name);

    [Fact]
    public void All_HasAtLeast40Exercises() => Assert.True(SeedExercises.All.Count >= 40);

    [Fact]
    public void Ids_AreUnique_AndNotEmpty()
    {
        var ids = SeedExercises.All.Select(e => e.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, ids);
    }

    [Fact]
    public void Names_AreUnique_CaseInsensitive()
    {
        var names = SeedExercises.All.Select(e => e.Name.ToLowerInvariant()).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void EveryExercise_HasAPrimaryTarget() =>
        Assert.All(SeedExercises.All, e => Assert.Contains(e.Targets, t => t.Factor == 1.0m));

    [Fact]
    public void Factors_AreOnlyHalfOrOne() =>
        Assert.All(SeedExercises.All.SelectMany(e => e.Targets), t => Assert.Contains(t.Factor, new[] { 0.5m, 1.0m }));

    [Fact]
    public void EveryBodyPart_HasAPrimaryExercise()
    {
        foreach (var part in Enum.GetValues<BodyPart>())
            Assert.Contains(SeedExercises.All, e => e.Targets.Any(t => t.Factor == 1.0m && MuscleGroups.BodyPartOf(t.Muscle) == part));
    }

    [Fact]
    public void BenchPress_MapsChestTricepsFrontDelts()
    {
        var targets = Named("Bench Press").Targets.OrderBy(t => t.Muscle).ToList();
        Assert.Equal(
            [new MuscleTarget(Muscle.Chest, 1.0m), new MuscleTarget(Muscle.FrontDelts, 0.5m), new MuscleTarget(Muscle.Triceps, 0.5m)],
            targets);
    }

    [Fact]
    public void AssistedExercises_AreLowerIsBetter()
    {
        Assert.True(Named("Assisted Pull-Up").LowerIsBetter);
        Assert.True(Named("Assisted Dip").LowerIsBetter);
    }

    [Fact]
    public void Ids_AreStableAcrossCalls() =>
        Assert.Equal(SeedExercises.All.Select(e => e.Id), SeedExercises.All.Select(e => e.Id));

    [Theory]
    [InlineData("Incline Chest Press", Equipment.Machine, Muscle.Chest)]
    [InlineData("Cable Chest Press", Equipment.Cable, Muscle.Chest)]
    [InlineData("Shoulder Press Machine", Equipment.Machine, Muscle.FrontDelts)]
    [InlineData("Bayesian Curl", Equipment.Cable, Muscle.Biceps)]
    [InlineData("Cable Hammer Curl", Equipment.Cable, Muscle.Biceps)]
    [InlineData("Cable Wrist Curl", Equipment.Cable, Muscle.Forearms)]
    [InlineData("Barbell Upright Row", Equipment.Barbell, Muscle.SideDelts)]
    [InlineData("Overhead Cable Triceps Extension", Equipment.Cable, Muscle.Triceps)]
    public void All_ContainsPlanExercises(string name, Equipment equipment, Muscle primary)
    {
        var exercise = Named(name);
        Assert.Equal(equipment, exercise.Equipment);
        Assert.Equal(primary, exercise.Targets.Single(t => t.Factor == 1.0m).Muscle);
    }
}
