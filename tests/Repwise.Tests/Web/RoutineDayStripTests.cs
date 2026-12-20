using Bunit;
using Repwise.Core.Domain;
using Repwise.Web.Components;

namespace Repwise.Tests.Web;

/// <summary>The row of day tiles shared by the Start screen and the routine overview.</summary>
public class RoutineDayStripTests : AppTestContext
{
    private static readonly DateOnly Today = new(2026, 12, 18); // a Friday

    private static readonly WorkoutPlan Legs = new() { Id = Guid.NewGuid(), Name = "Legs A" };
    private static readonly WorkoutPlan Push = new() { Id = Guid.NewGuid(), Name = "Push A" };

    /// <summary>Legs, rest, push, repeating from today.</summary>
    private static Routine Routine(DateOnly? start = null) => new()
    {
        Id = Guid.NewGuid(), Name = "PPL", StartDate = start ?? Today, Days = [Legs.Id, null, Push.Id],
    };

    private IRenderedComponent<RoutineDayStrip> Strip(Routine routine, int? days = null, bool? includeToday = null) =>
        Render<RoutineDayStrip>(p =>
        {
            p.Add(x => x.Routine, routine);
            p.Add(x => x.Plans, new Dictionary<Guid, WorkoutPlan> { [Legs.Id] = Legs, [Push.Id] = Push });
            p.Add(x => x.Today, Today);
            if (days is { } d) p.Add(x => x.Days, d);
            if (includeToday is { } t) p.Add(x => x.IncludeToday, t);
        });

    private static List<string> Tiles(IRenderedComponent<RoutineDayStrip> cut) =>
        cut.FindAll("[data-testid=next-day]")
            .Select(t => $"{t.QuerySelector("[data-testid=next-day-label]")!.TextContent} {t.QuerySelector("[data-testid=next-day-what]")!.TextContent}")
            .ToList();

    [Fact]
    public void StartsToday_AndHighlightsIt()
    {
        using var _ = new Repwise.Tests.Support.CultureScope("en-GB");
        var cut = Strip(Routine());

        Assert.Equal(["Today Legs A", "Sat Rest", "Sun Push A", "Mon Legs A", "Tue Rest"], Tiles(cut));
        var tiles = cut.FindAll("[data-testid=next-day]");
        Assert.Equal("date", tiles[0].GetAttribute("aria-current"));
        Assert.Contains("ring-accent-400", tiles[0].ClassName);
        Assert.All(tiles.Skip(1), t => Assert.Null(t.GetAttribute("aria-current")));
    }

    [Fact]
    public void WithoutToday_StartsTomorrow()
    {
        using var _ = new Repwise.Tests.Support.CultureScope("en-GB");
        var cut = Strip(Routine(), days: 3, includeToday: false);

        Assert.Equal(["Sat Rest", "Sun Push A", "Mon Legs A"], Tiles(cut));
        Assert.Empty(cut.FindAll("[aria-current]"));
    }

    [Fact]
    public void DaysSetsTheNumberOfTilesAndColumns()
    {
        var cut = Strip(Routine(), days: 7);

        Assert.Equal(7, cut.FindAll("[data-testid=next-day]").Count);
        Assert.Contains("repeat(7,", cut.Find("[data-testid=day-strip]").GetAttribute("style"));
    }

    [Fact]
    public void LaterStart_StartsOnTheStartDate()
    {
        var cut = Strip(Routine(start: Today.AddDays(3)), days: 2);

        Assert.Equal("2026-12-21", cut.FindAll("[data-testid=next-day]")[0].GetAttribute("data-date"));
        Assert.Empty(cut.FindAll("[aria-current]"));
    }

    [Fact]
    public void Unscheduled_ShowsNoTiles()
    {
        var cut = Strip(new Routine { Id = Guid.NewGuid(), Name = "Draft", Days = [Legs.Id] });

        Assert.Empty(cut.FindAll("[data-testid=next-day]"));
    }
}
