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
        Id = Guid.NewGuid(), Name = name, IsArchived = archived, ExerciseIds = [ExerciseId("Squat")],
    });

    private WorkoutPlan _chest = null!, _legs = null!;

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

    private static IElement Row(IRenderedComponent<RoutineUpcoming> cut, string date) =>
        cut.FindAll("[data-testid=upcoming-day]").Single(r => r.GetAttribute("data-date") == date);

    private static string What(IRenderedComponent<RoutineUpcoming> cut, string date) =>
        Row(cut, date).QuerySelector("[data-testid=day-what]")!.TextContent.Trim();

    private static void Open(IRenderedComponent<RoutineUpcoming> cut, string date) =>
        Row(cut, date).QuerySelector("[data-testid=day-change]")!.Click();

    private static void Pick(IRenderedComponent<RoutineUpcoming> cut, string list, string label) =>
        cut.FindAll($"[data-testid={list}]").First(e => e.TextContent.Trim() == label).Click();

    [Fact]
    public async Task Shows14DaysFromToday_InCycle()
    {
        using var _ = new CultureScope("en-GB");
        await Routine(start: D(12, 17));

        var cut = Render<RoutineUpcoming>();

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

        var cut = Render<RoutineUpcoming>();

        Assert.Equal(5, cut.FindAll("[data-testid=upcoming-day]").Count);
    }

    [Fact]
    public async Task FutureRoutine_StartsAtItsStartDate()
    {
        await Routine(start: D(1, 4, 2027));

        var cut = Render<RoutineUpcoming>();

        var rows = cut.FindAll("[data-testid=upcoming-day]");
        Assert.Equal(14, rows.Count);
        Assert.Equal("2027-01-04", rows[0].GetAttribute("data-date"));
    }

    [Fact]
    public void NoRoutine_ShowsEmptyState()
    {
        var cut = Render<RoutineUpcoming>();

        Assert.Equal("settings", cut.Find("[data-testid=no-routine] a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=upcoming-day]"));
    }

    [Fact]
    public async Task Skip_UpdatesRow_AndShowsUndo()
    {
        var routine = await Routine();
        var cut = Render<RoutineUpcoming>();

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
        var cut = Render<RoutineUpcoming>();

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
        var cut = Render<RoutineUpcoming>();

        Open(cut, "2026-12-20");
        cut.Find("[data-testid=change-replace]").Click();
        Assert.Equal(["Rest", "Chest A", "Legs A"], cut.FindAll("[data-testid=replace-option]").Select(e => e.TextContent.Trim()));
        Pick(cut, "replace-option", "Chest A");

        Assert.Equal("Chest A", What(cut, "2026-12-20"));
    }

    [Fact]
    public async Task Trade_MovesDays()
    {
        using var _ = new CultureScope("en-GB");
        await Routine();
        var cut = Render<RoutineUpcoming>();

        Open(cut, "2026-12-19");
        cut.Find("[data-testid=change-trade]").Click();
        Pick(cut, "trade-option", "Mon 21 Dec · Rest");

        Assert.Equal("Rest", What(cut, "2026-12-19"));
        Assert.Equal("Legs A", What(cut, "2026-12-21"));
        Assert.NotNull(Row(cut, "2026-12-19").QuerySelector("[data-testid=day-undo]"));
        Assert.NotNull(Row(cut, "2026-12-21").QuerySelector("[data-testid=day-undo]"));
    }

    [Fact]
    public async Task TradeOptions_ExcludeChangedDaysAndSelf()
    {
        using var _ = new CultureScope("en-GB");
        var routine = await Routine(end: D(12, 22));
        await Routines.SkipAsync(routine.Id, D(12, 20));
        var cut = Render<RoutineUpcoming>();

        Open(cut, "2026-12-19");
        cut.Find("[data-testid=change-trade]").Click();

        Assert.Equal(["Fri 18 Dec · Chest A", "Mon 21 Dec · Rest", "Tue 22 Dec · Chest A"],
            cut.FindAll("[data-testid=trade-option]").Select(e => e.TextContent.Trim()));
    }

    [Fact]
    public async Task Undo_Trade_RestoresBoth()
    {
        var routine = await Routine();
        await Routines.TradeAsync(routine.Id, D(12, 19), D(12, 21));
        var cut = Render<RoutineUpcoming>();

        Row(cut, "2026-12-21").QuerySelector("[data-testid=day-undo]")!.Click();

        Assert.Equal("Legs A", What(cut, "2026-12-19"));
        Assert.Equal("Rest", What(cut, "2026-12-21"));
        Assert.Empty((await Routines.GetAsync(routine.Id))!.Changes);
    }

    [Fact]
    public async Task DoubleTapSkip_AppliesOnce_WithoutError()
    {
        var routine = await Routine();
        var cut = Render<RoutineUpcoming>();
        Open(cut, "2026-12-19");
        Store.Hold();

        cut.Find("[data-testid=change-skip]").Click();
        cut.Find("[data-testid=change-skip]").Click();
        Store.Release();

        cut.WaitForAssertion(() => Assert.Equal("Skipped · Legs A", What(cut, "2026-12-19")));
        Assert.Empty(cut.FindAll("[data-testid=upcoming-error]"));
        Assert.Single((await Routines.GetAsync(routine.Id))!.Changes);
    }

    [Fact]
    public async Task ChangeQuery_OpensOptionsForThatDay()
    {
        await Routine();
        Services.GetRequiredService<NavigationManager>().NavigateTo("/routine?change=2026-12-18");

        var cut = Render<RoutineUpcoming>();

        Assert.NotNull(Row(cut, "2026-12-18").QuerySelector("[data-testid=change-skip]"));
        cut.Find("[data-testid=change-skip]").Click();
        Assert.Equal("Skipped · Chest A", What(cut, "2026-12-18"));
    }

    [Fact]
    public async Task ChangedDay_HasNoChangeButton()
    {
        var routine = await Routine();
        await Routines.SkipAsync(routine.Id, D(12, 18));

        var cut = Render<RoutineUpcoming>();

        Assert.Null(Row(cut, "2026-12-18").QuerySelector("[data-testid=day-change]"));
        Assert.NotNull(Row(cut, "2026-12-19").QuerySelector("[data-testid=day-change]"));
    }

    [Fact]
    public async Task DeletedPlan_ShowsPlanRemoved()
    {
        await Routine();
        await Plans.DeleteAsync(_legs.Id);

        var cut = Render<RoutineUpcoming>();

        Assert.Equal("Plan removed", What(cut, "2026-12-19"));
    }
}
