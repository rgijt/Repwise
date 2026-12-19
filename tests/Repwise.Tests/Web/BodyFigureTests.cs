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
}
