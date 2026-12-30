using Bunit;
using Repwise.Core.Domain;
using Repwise.Core.Metrics;
using Repwise.Web.Components;

namespace Repwise.Tests.Web;

public class BodyFigureTests : BunitContext
{
    private static PlannedSpread Spread(params (Muscle muscle, decimal value)[] values)
    {
        var perMuscle = Enum.GetValues<Muscle>().ToDictionary(m => m, _ => 0m);
        foreach (var (muscle, value) in values) perMuscle[muscle] = value;
        return new PlannedSpread(perMuscle, Enum.GetValues<BodyPart>().ToDictionary(b => b, _ => 0m));
    }

    [Fact]
    public void Artwork_HasExpectedRegions()
    {
        var front = BodyFigureArtwork.Front.Select(r => r.Slug).ToList();
        var back = BodyFigureArtwork.Back.Select(r => r.Slug).ToList();

        Assert.Subset(front.ToHashSet(), new HashSet<string> { "chest", "deltoids", "biceps", "abs", "obliques", "quadriceps" });
        Assert.Subset(back.ToHashSet(), new HashSet<string> { "upper-back", "lower-back", "gluteal", "hamstring", "deltoids" });
        Assert.StartsWith("M", BodyFigureArtwork.FrontOutline.TrimStart());
        Assert.StartsWith("M", BodyFigureArtwork.BackOutline.TrimStart());
    }

    [Fact]
    public void Value_SumsMappedMuscles()
    {
        var planned = Spread((Muscle.Lats, 2), (Muscle.UpperBack, 1), (Muscle.FrontDelts, 1), (Muscle.SideDelts, 0.5m), (Muscle.RearDelts, 1));

        Assert.Equal(3m, BodyMap.Value("back", "upper-back", planned));
        Assert.Equal(1.5m, BodyMap.Value("front", "deltoids", planned));
        Assert.Equal(1.5m, BodyMap.Value("back", "deltoids", planned));
        Assert.Null(BodyMap.Value("front", "head", planned));
        Assert.Equal(3m, BodyMap.Max(planned));
    }

    [Theory]
    [InlineData(null, 4, "#292524")]
    [InlineData(0, 4, "#3a3533")]
    [InlineData(1, 4, "#ffd4b3")]
    [InlineData(2, 4, "#ffb07a")]
    [InlineData(3, 4, "#ff8a3d")]
    [InlineData(4, 4, "#f2711f")]
    [InlineData(0, 0, "#3a3533")]
    public void Fill_Buckets(int? value, int max, string expected) =>
        Assert.Equal(expected, BodyMap.Fill(value, max));

    [Fact]
    public void Component_RendersBothSidesAndFills()
    {
        var cut = Render<BodyFigure>(p => p.Add(x => x.Planned, Spread((Muscle.Chest, 4), (Muscle.Triceps, 2))));

        Assert.Equal(2, cut.FindAll("svg").Count);
        Assert.All(cut.FindAll("path[data-slug=chest]"), e => Assert.Equal("#f2711f", e.GetAttribute("fill")));
        Assert.Equal(["front", "back"], cut.FindAll("svg").Select(s => s.GetAttribute("data-side")));
        foreach (var side in new[] { "front", "back" })
            Assert.All(cut.FindAll($"svg[data-side={side}] path[data-slug=triceps]"), e => Assert.Equal("#ffb07a", e.GetAttribute("fill")));
        Assert.NotEmpty(cut.FindAll("svg[data-side=back] path[data-slug=triceps]"));
        Assert.All(cut.FindAll("path[data-slug=head]"), e => Assert.Equal("#292524", e.GetAttribute("fill")));
        Assert.StartsWith("Planned per cycle: Chest, Triceps", cut.Find("[role=img]").GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-testid=figure-empty]"));
    }

    [Fact]
    public void Component_FourAgainstThreeSets_UsesTheTwoStrongestColours()
    {
        var cut = Render<BodyFigure>(p => p.Add(x => x.Planned, Spread((Muscle.Chest, 4), (Muscle.Quads, 3))));

        Assert.All(cut.FindAll("path[data-slug=chest]"), e => Assert.Equal("#f2711f", e.GetAttribute("fill")));
        Assert.All(cut.FindAll("path[data-slug=quadriceps]"), e => Assert.Equal("#ff8a3d", e.GetAttribute("fill")));
        Assert.NotEmpty(cut.FindAll("path[data-slug=quadriceps]"));
    }

    [Fact]
    public void Component_OnlySideDelts_ColorsShoulders()
    {
        var cut = Render<BodyFigure>(p => p.Add(x => x.Planned, Spread((Muscle.SideDelts, 1))));

        var delts = cut.FindAll("path[data-slug=deltoids]");
        Assert.NotEmpty(delts);
        Assert.All(delts, e => Assert.Equal("#f2711f", e.GetAttribute("fill")));
        Assert.Empty(cut.FindAll("[data-testid=figure-empty]"));
        Assert.Equal("Planned per cycle: Shoulders", cut.Find("[role=img]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Component_AllZero_ShowsEmptyText()
    {
        var cut = Render<BodyFigure>(p => p.Add(x => x.Planned, Spread()));

        Assert.Equal("Add plan days to see which muscles this routine trains.", cut.Find("[data-testid=figure-empty]").TextContent.Trim());
        Assert.All(cut.FindAll("path[data-slug=chest]"), e => Assert.Equal("#3a3533", e.GetAttribute("fill")));
    }

    [Fact]
    public void LevelOf_StrongestTargetInRegionWins()
    {
        MuscleTarget[] bench = [new(Muscle.Chest, 1.0m), new(Muscle.Triceps, 0.5m), new(Muscle.FrontDelts, 0.5m)];

        Assert.Equal(BodyMap.TargetLevel.Primary, BodyMap.LevelOf("front", "chest", bench));
        Assert.Equal(BodyMap.TargetLevel.Secondary, BodyMap.LevelOf("front", "triceps", bench));
        Assert.Equal(BodyMap.TargetLevel.Secondary, BodyMap.LevelOf("front", "deltoids", bench));
        // Front delts are not on the back view; the back deltoids show rear and side delts only.
        Assert.Equal(BodyMap.TargetLevel.None, BodyMap.LevelOf("back", "deltoids", bench));
        Assert.Equal(BodyMap.TargetLevel.None, BodyMap.LevelOf("front", "quadriceps", bench));
        Assert.Equal(BodyMap.TargetLevel.Untracked, BodyMap.LevelOf("front", "head", bench));

        MuscleTarget[] mixed = [new(Muscle.SideDelts, 0.5m), new(Muscle.FrontDelts, 1.0m)];
        Assert.Equal(BodyMap.TargetLevel.Primary, BodyMap.LevelOf("front", "deltoids", mixed));
    }

    [Fact]
    public void ExerciseFigure_PaintsPrimaryBrighterThanSecondary_AndNamesThem()
    {
        MuscleTarget[] bench = [new(Muscle.Chest, 1.0m), new(Muscle.Triceps, 0.5m), new(Muscle.FrontDelts, 0.5m)];

        var cut = Render<ExerciseMuscleFigure>(p => p.Add(x => x.Targets, bench));

        string FillOf(string side, string slug) =>
            cut.Find($"svg[data-side={side}] path[data-slug={slug}]").GetAttribute("fill")!;
        Assert.Equal(BodyMap.PrimaryFill, FillOf("front", "chest"));
        Assert.Equal(BodyMap.SecondaryFill, FillOf("front", "triceps"));
        Assert.Equal(BodyMap.SecondaryFill, FillOf("back", "triceps"));
        Assert.Equal("#3a3533", FillOf("front", "quadriceps"));
        Assert.Contains("Chest", cut.Find("[data-testid=figure-primary]").TextContent);
        Assert.Contains("Front delts", cut.Find("[data-testid=figure-secondary]").TextContent);
        Assert.Contains("Triceps", cut.Find("[data-testid=figure-secondary]").TextContent);
        Assert.Equal("Primary: Chest. Secondary: Front delts, Triceps.", cut.Find("[data-testid=exercise-figure]").GetAttribute("aria-label"));
    }

    [Fact]
    public void ExerciseFigure_NoSecondaryRow_WhenOnlyPrimary()
    {
        var cut = Render<ExerciseMuscleFigure>(p => p.Add(x => x.Targets, [new MuscleTarget(Muscle.Biceps, 1.0m)]));

        Assert.Empty(cut.FindAll("[data-testid=figure-secondary]"));
    }
}
