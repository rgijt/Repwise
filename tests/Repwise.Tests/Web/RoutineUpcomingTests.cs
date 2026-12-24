using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Domain;
using Repwise.Tests.Support;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>Today is Fri 18 Dec 2026.</summary>
public class RoutineUpcomingTests : AppTestContext
{

    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    private Task<WorkoutPlan> Plan(string name, bool archived = false) => Plans.SaveAsync(new WorkoutPlan
    {
        Id = Guid.NewGuid(), Name = name, IsArchived = archived, ExerciseIds = [ExerciseId("Barbell Squat")],
    });

    private WorkoutPlan _chest = null!, _legs = null!;

    /// <summary>Opens the routine on its Upcoming view (unless a "?change=" link is already being followed).</summary>
    private IRenderedComponent<RoutineOverviewPage> RenderUpcoming()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        if (!nav.Uri.Contains("change=")) nav.NavigateTo("/routine?tab=upcoming");
        return Render<RoutineOverviewPage>();
    }

    /// <summary>Chest A, Legs A, rest, rest, from <paramref name="start"/> (default today).</summary>
    private async Task<Routine> Routine(DateOnly? start = null, DateOnly? end = null)
    {
        _chest = await Plan("Chest A");
        _legs = await Plan("Legs A");
        return await Routines.SaveAsync(new Routine
        {
            Id = Guid.NewGuid(), Name = "PPL", StartDate = start ?? D(12, 18), EndDate = end, Days = [_chest.Id, _legs.Id, null, null],
        });
    }

    private static IElement Row(IRenderedComponent<RoutineOverviewPage> cut, string date) =>
        cut.FindAll("[data-testid=upcoming-day]").Single(r => r.GetAttribute("data-date") == date);

    private static string What(IRenderedComponent<RoutineOverviewPage> cut, string date) =>
        Row(cut, date).QuerySelector("[data-testid=day-what]")!.TextContent.Trim();

    /// <summary>Opens the day's ⋯ menu.</summary>
    private static void Open(IRenderedComponent<RoutineOverviewPage> cut, string date) =>
        Row(cut, date).QuerySelector("[data-testid=day-menu]")!.Click();

    private static void Pick(IRenderedComponent<RoutineOverviewPage> cut, string list, string label) =>
        cut.FindAll($"[data-testid={list}]").First(e => e.TextContent.Trim() == label).Click();

    [Fact]
    public async Task Shows14DaysFromToday_InCycle()
    {
        using var _ = new CultureScope("en-GB");
        await Routine(start: D(12, 17));

        var cut = RenderUpcoming();

        var rows = cut.FindAll("[data-testid=upcoming-day]");
        Assert.Equal(14, rows.Count);
        Assert.Equal("2026-12-18", rows[0].GetAttribute("data-date"));
        Assert.Equal("2026-12-31", rows[13].GetAttribute("data-date"));
        Assert.Equal("Fri 18 Dec", rows[0].QuerySelector("[data-testid=day-label]")!.TextContent.Trim());
        Assert.Equal(["Legs A", "Rest", "Rest", "Chest A"], rows.Take(4).Select(r => r.QuerySelector("[data-testid=day-what]")!.TextContent.Trim()));
    }

    [Fact]
    public async Task StopsAtEndDate()
    {
        await Routine(end: D(12, 22));

        var cut = RenderUpcoming();

        Assert.Equal(5, cut.FindAll("[data-testid=upcoming-day]").Count);
    }

    [Fact]
    public async Task FutureRoutine_StartsAtItsStartDate()
    {
        await Routine(start: D(1, 4, 2027));

        var cut = RenderUpcoming();

        var rows = cut.FindAll("[data-testid=upcoming-day]");
        Assert.Equal(14, rows.Count);
        Assert.Equal("2027-01-04", rows[0].GetAttribute("data-date"));
    }

    [Fact]
    public void NoRoutine_ShowsEmptyState()
    {
        var cut = RenderUpcoming();

        Assert.Equal("library?tab=routines", cut.Find("[data-testid=no-routine] a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=upcoming-day]"));
    }

    [Fact]
    public async Task Skip_UpdatesRow_AndShowsUndo()
    {
        var routine = await Routine();
        var cut = RenderUpcoming();

        Open(cut, "2026-12-19");
        cut.Find("[data-testid=change-skip]").Click();

        Assert.Equal("Skipped · Legs A", What(cut, "2026-12-19"));
        Assert.NotNull(Row(cut, "2026-12-19").QuerySelector("[data-testid=day-undo]"));
        Assert.NotNull(Row(cut, "2026-12-19").QuerySelector("[data-testid=day-changed]"));
        Assert.Equal(DayChangeKind.Skip, Assert.Single((await Routines.GetAsync(routine.Id))!.Changes).Kind);
    }

    [Fact]
    public async Task ReplaceWithRest()
    {
        await Routine();
        var cut = RenderUpcoming();

        Open(cut, "2026-12-18");
        cut.Find("[data-testid=change-replace]").Click();
        Pick(cut, "replace-option", "Rest");

        Assert.Equal("Rest", What(cut, "2026-12-18"));
    }

    [Fact]
    public async Task ReplaceWithPlan_OffersActivePlansOnly()
    {
        await Routine();
        await Plan("Old", archived: true);
        var cut = RenderUpcoming();

        Open(cut, "2026-12-20");
        cut.Find("[data-testid=change-replace]").Click();
        Assert.Equal(["Rest", "Chest A", "Legs A"], cut.FindAll("[data-testid=replace-option]").Select(e => e.TextContent.Trim()));
        Pick(cut, "replace-option", "Chest A");

        Assert.Equal("Chest A", What(cut, "2026-12-20"));
    }

    [Fact]
    public async Task DoubleTapSkip_AppliesOnce_WithoutError()
    {
        var routine = await Routine();
        var cut = RenderUpcoming();
        Open(cut, "2026-12-19");
        Store.Hold();

        cut.Find("[data-testid=change-skip]").Click();
        // The menu closes on the first tap, so a second tap has nothing to hit.
        Assert.Empty(cut.FindAll("[data-testid=change-skip]"));
        Store.Release();

        cut.WaitForAssertion(() => Assert.Equal("Skipped · Legs A", What(cut, "2026-12-19")));
        Assert.Empty(cut.FindAll("[data-testid=upcoming-error]"));
        Assert.Single((await Routines.GetAsync(routine.Id))!.Changes);
    }

    [Fact]
    public async Task Menu_OffersSkipAndReplaceOnly()
    {
        await Routine();
        var cut = RenderUpcoming();

        Assert.Equal("⋯", Row(cut, "2026-12-19").QuerySelector("[data-testid=day-menu]")!.TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=day-change]"));
        Assert.Empty(cut.FindAll("[role=menu]"));

        Open(cut, "2026-12-19");

        var menu = Row(cut, "2026-12-19").QuerySelector("[role=menu]")!;
        Assert.Equal(["Skip", "Replace…"], menu.QuerySelectorAll("[role=menuitem]").Select(e => e.TextContent.Trim()));
        Assert.Equal("true", Row(cut, "2026-12-19").QuerySelector("[data-testid=day-menu]")!.GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("[data-testid=change-trade]"));
    }

    [Fact]
    public async Task Menu_ClosesOnTapOutside_AndOnSecondTap()
    {
        await Routine();
        var cut = RenderUpcoming();

        Open(cut, "2026-12-19");
        cut.Find("[data-testid=menu-backdrop]").Click();
        Assert.Empty(cut.FindAll("[role=menu]"));

        Open(cut, "2026-12-19");
        Open(cut, "2026-12-19");
        Assert.Empty(cut.FindAll("[role=menu]"));
    }

    [Fact]
    public async Task Replace_ClosesMenu_AndShowsChoicesUnderTheDay()
    {
        await Routine();
        var cut = RenderUpcoming();

        Open(cut, "2026-12-19");
        cut.Find("[data-testid=change-replace]").Click();

        Assert.Empty(cut.FindAll("[role=menu]"));
        Assert.NotEmpty(Row(cut, "2026-12-19").QuerySelectorAll("[data-testid=replace-option]"));
        Assert.NotNull(Row(cut, "2026-12-19").QuerySelector("[data-testid=replace-cancel]"));
        Row(cut, "2026-12-19").QuerySelector("[data-testid=replace-cancel]")!.Click();
        Assert.Empty(cut.FindAll("[data-testid=replace-option]"));
    }

    [Fact]
    public async Task ChangeQuery_OpensOptionsForThatDay()
    {
        await Routine();
        Services.GetRequiredService<NavigationManager>().NavigateTo("/routine?change=2026-12-18");

        var cut = RenderUpcoming();

        Assert.NotNull(Row(cut, "2026-12-18").QuerySelector("[data-testid=change-skip]"));
        cut.Find("[data-testid=change-skip]").Click();
        Assert.Equal("Skipped · Chest A", What(cut, "2026-12-18"));
    }

    [Fact]
    public async Task ChangedDay_HasNoChangeButton()
    {
        var routine = await Routine();
        await Routines.SkipAsync(routine.Id, D(12, 18));

        var cut = RenderUpcoming();

        Assert.Null(Row(cut, "2026-12-18").QuerySelector("[data-testid=day-menu]"));
        Assert.NotNull(Row(cut, "2026-12-19").QuerySelector("[data-testid=day-menu]"));
    }

    [Fact]
    public async Task DeletedPlan_ShowsPlanRemoved()
    {
        await Routine();
        await Plans.DeleteAsync(_legs.Id);

        var cut = RenderUpcoming();

        Assert.Equal("Plan removed", What(cut, "2026-12-19"));
    }
}
