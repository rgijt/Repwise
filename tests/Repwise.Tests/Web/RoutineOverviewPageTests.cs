using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Domain;
using Repwise.Tests.Support;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>Today is Fri 18 Dec 2026.</summary>
public class RoutineOverviewPageTests : AppTestContext
{
    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    private WorkoutPlan _chest = null!, _legs = null!;

    private async Task MakePlans()
    {
        _chest ??= await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Chest A", ExerciseIds = [ExerciseId("Bench Press")] });
        _legs ??= await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Legs A", ExerciseIds = [ExerciseId("Squat")] });
    }

    /// <summary>Chest A, Legs A, rest; from <paramref name="start"/> (default Thu 17 Dec). Null start = draft.</summary>
    private async Task<Routine> Routine(DateOnly? start = default, DateOnly? end = null, bool draft = false, string name = "PPL", bool noDays = false)
    {
        await MakePlans();
        return await Routines.SaveAsync(new Routine
        {
            Id = Guid.NewGuid(), Name = name, StartDate = draft ? null : start ?? D(12, 17), EndDate = end,
            Days = noDays ? [] : [_chest.Id, _legs.Id, null],
        });
    }

    /// <summary>A finished workout at 18:00 local on the date, with working sets of (exercise, kg, reps).</summary>
    protected async Task<Workout> Log(DateOnly date, WorkoutPlan? plan = null, params (string exercise, decimal kg, int reps)[] sets)
    {
        var w = await Workouts.CreatePastAsync(Repwise.Web.Services.LocalTime.FromLocal(date.ToDateTime(new TimeOnly(18, 0))));
        if (plan is not null) w = await Workouts.SaveAsync(w with { PlanId = plan.Id, PlanName = plan.Name });
        foreach (var (exercise, kg, reps) in sets)
            await Workouts.AddSetAsync(w.Id, ExerciseId(exercise), kg, reps, false);
        return w;
    }

    private IRenderedComponent<RoutineOverviewPage> Open(Routine? routine = null, string query = "")
    {
        var path = routine is null ? "/routine" : $"/routine/{routine.Id}";
        Services.GetRequiredService<NavigationManager>().NavigateTo(path + query);
        return routine is null
            ? Render<RoutineOverviewPage>()
            : Render<RoutineOverviewPage>(p => p.Add(x => x.Id, routine.Id));
    }

    private static string CurrentTab(IRenderedComponent<RoutineOverviewPage> cut) =>
        "tab-" + cut.Find("[data-testid=view-title]").GetAttribute("data-view");

    private static string Text(IRenderedComponent<RoutineOverviewPage> cut, string testId) =>
        cut.Find($"[data-testid={testId}]").TextContent.Trim();

    [Fact]
    public async Task Header_ShowsNameStatusAndEditLink()
    {
        var routine = await Routine();

        var cut = Open(routine);

        Assert.Equal("PPL", cut.Find("h1").TextContent.Trim());
        Assert.Equal("Active · Day 2 of 3", Text(cut, "routine-status"));
        Assert.Equal($"settings/routines/{routine.Id}?from=overview", cut.Find("[data-testid=routine-edit]").GetAttribute("href"));
    }

    [Fact]
    public async Task Header_StatusTexts()
    {
        using var _ = new CultureScope("en-GB");
        var upcoming = await Routine(start: D(12, 20), end: D(12, 31), name: "Up");
        var ended = await Routine(start: D(12, 1), end: D(12, 16), name: "Old");
        var draft = await Routine(draft: true, name: "Draft");

        Assert.Equal("Starts 20 Dec 2026", Text(Open(upcoming), "routine-status"));
        Assert.Equal("Ended 16 Dec 2026", Text(Open(ended), "routine-status"));
        Assert.Equal("Not scheduled", Text(Open(draft), "routine-status"));
    }

    [Fact]
    public async Task TabQuery_SelectsTab() =>
        Assert.Equal("tab-exercises", CurrentTab(Open(await Routine(), "?tab=exercises")));

    [Fact]
    public async Task DetailViews_HaveNoTabRow_AndShowTheirName()
    {
        var routine = await Routine();

        foreach (var (tab, name) in new[] { ("history", "History"), ("upcoming", "Upcoming"), ("exercises", "Exercises"), ("muscles", "Muscles") })
        {
            var cut = Open(routine, $"?tab={tab}");
            Assert.Empty(cut.FindAll("[data-testid^=tab-]"));
            Assert.Equal(name, Text(cut, "view-title"));
        }
    }

    [Fact]
    public async Task BareRoute_ShowsCurrentRoutine()
    {
        await Routine(start: D(12, 1), end: D(12, 10), name: "Old");
        await Routine(start: D(12, 11), name: "Now");

        var cut = Open();

        Assert.Equal("Now", cut.Find("h1").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-testid=routine-home]"));
    }

    [Fact]
    public void BareRoute_NoRoutine_ShowsNoRoutine()
    {
        var cut = Open();
        Assert.Equal("settings", cut.Find("[data-testid=no-routine] a").GetAttribute("href"));
    }

    [Fact]
    public async Task UnknownId_ShowsNotFound()
    {
        var routine = new Routine { Id = Guid.NewGuid(), Name = "Ghost" };

        var cut = Open(routine);

        Assert.StartsWith("Routine not found.", Text(cut, "routine-not-found"));
        Assert.Equal("settings", cut.Find("[data-testid=routine-not-found] a").GetAttribute("href"));
    }

    [Fact]
    public async Task DeletedRoutine_ShowsNotFound()
    {
        var routine = await Routine();
        await Routines.DeleteAsync(routine.Id);

        Assert.StartsWith("Routine not found.", Text(Open(routine), "routine-not-found"));
    }

    [Fact]
    public async Task Upcoming_EndedRoutine_ShowsEndedMessage()
    {
        using var _ = new CultureScope("en-GB");
        var routine = await Routine(start: D(12, 1), end: D(12, 16));

        var cut = Open(routine, "?change=2026-12-18");

        Assert.Equal("tab-upcoming", CurrentTab(cut));
        Assert.Equal("This routine ended on 16 Dec 2026.", Text(cut, "upcoming-ended"));
        Assert.Empty(cut.FindAll("[data-testid=day-menu]"));
    }

    [Fact]
    public async Task Upcoming_Draft_ShowsScheduleHint()
    {
        var routine = await Routine(draft: true);

        var cut = Open(routine, "?tab=upcoming");

        Assert.Equal("Set a start date to schedule this routine.", Text(cut, "upcoming-draft"));
    }

    [Fact]
    public async Task Upcoming_UsesRoutineFromRoute()
    {
        await Routine(start: D(12, 20), end: D(12, 31), name: "First");
        var second = await Routine(start: D(1, 4, 2027), name: "Second");

        var cut = Open(second, "?tab=upcoming");

        var first = cut.FindAll("[data-testid=upcoming-day]")[0];
        Assert.Equal("2027-01-04", first.GetAttribute("data-date"));
        first.QuerySelector("[data-testid=day-menu]")!.Click();
        cut.Find("[data-testid=change-skip]").Click();
        Assert.Single((await Routines.GetAsync(second.Id))!.Changes);
    }

    // ---- History tab ----

    [Fact]
    public async Task History_RowsLinkToWorkout_NewestFirst()
    {
        using var _ = new CultureScope("en-GB");
        var routine = await Routine();
        var first = await Log(D(12, 17), _chest, ("Bench Press", 80, 8), ("Bench Press", 80, 8), ("Bench Press", 80, 7));
        var second = await Log(D(12, 18), _legs, ("Squat", 100, 5));

        var rows = Open(routine, "?tab=history").FindAll("[data-testid=routine-workout]");

        Assert.Equal([$"history/{second.Id}", $"history/{first.Id}"], rows.Select(r => r.GetAttribute("href")));
        Assert.Contains("Thursday 17 December 2026", rows[1].TextContent);
        Assert.Contains("Chest A", rows[1].TextContent);
        Assert.Contains("3 sets", rows[1].TextContent);
        Assert.Contains("Bench Press", rows[1].TextContent);
    }

    [Fact]
    public async Task History_ShowsRoutineDayAndOffPlan()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8));
        await Log(D(12, 18), _chest, ("Bench Press", 80, 8));

        var rows = Open(routine, "?tab=history").FindAll("[data-testid=routine-workout]");

        var swapped = rows[0];
        Assert.Equal("Day 2 · Legs A", swapped.QuerySelector("[data-testid=routine-day]")!.TextContent.Trim());
        Assert.Equal("off plan", swapped.QuerySelector("[data-testid=off-plan]")!.TextContent.Trim());
        var onPlan = rows[1];
        Assert.Equal("Day 1 · Chest A", onPlan.QuerySelector("[data-testid=routine-day]")!.TextContent.Trim());
        Assert.Null(onPlan.QuerySelector("[data-testid=off-plan]"));
    }

    [Fact]
    public async Task History_RestDayWorkout_ShowsRest()
    {
        var routine = await Routine(start: D(12, 16));
        await Log(D(12, 18), _chest, ("Bench Press", 80, 8));

        var row = Open(routine, "?tab=history").Find("[data-testid=routine-workout]");

        Assert.Equal("Day 3 · Rest", row.QuerySelector("[data-testid=routine-day]")!.TextContent.Trim());
        Assert.NotNull(row.QuerySelector("[data-testid=off-plan]"));
    }

    [Fact]
    public async Task History_InProgress_Marked()
    {
        var routine = await Routine();
        await Workouts.StartAsync(_legs);

        var row = Open(routine, "?tab=history").Find("[data-testid=routine-workout]");

        Assert.Contains("in progress", row.TextContent);
    }

    [Fact]
    public async Task History_Empty()
    {
        using var _ = new CultureScope("en-GB");
        var active = await Routine(end: D(12, 19), name: "A");
        var upcoming = await Routine(start: D(12, 20), name: "U");

        Assert.Equal("No workouts yet in this routine.", Text(Open(active, "?tab=history"), "history-empty"));
        Assert.Equal("Starts 20 Dec 2026.", Text(Open(upcoming, "?tab=history"), "history-empty"));
    }

    // ---- Exercises tab ----

    [Fact]
    public async Task Exercises_ListsSetsNewestFirst_WithOnePrBadge()
    {
        using var _ = new CultureScope("en-GB");
        var routine = await Routine();
        await Log(D(12, 10), _chest, ("Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8), ("Bench Press", 85, 8));
        await Log(D(12, 18), _chest, ("Bench Press", 82.5m, 8));

        var card = Open(routine, "?tab=exercises").Find("[data-testid=routine-exercise]");

        Assert.Contains("Bench Press", card.TextContent);
        Assert.Contains("3 sets", card.TextContent);
        var sets = card.QuerySelectorAll("[data-testid=routine-set]");
        Assert.Equal(["Fri 18 Dec · 82.5 kg × 8", "Thu 17 Dec · 85 kg × 8", "Thu 17 Dec · 80 kg × 8"],
            sets.Select(e => e.QuerySelector("[data-testid=set-text]")!.TextContent.Trim()));
        Assert.Equal([false, true, false], sets.Select(e => e.QuerySelector("[data-testid=pr-badge]") is not null));
    }

    [Fact]
    public async Task Exercises_PrsOnlyFilter()
    {
        var routine = await Routine();
        await Log(D(12, 10), _chest, ("Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8), ("Bench Press", 85, 8), ("Squat", 100, 5));
        await Log(D(12, 18), _legs, ("Squat", 110, 5), ("Squat", 100, 5));

        var cut = Open(routine, "?tab=exercises");
        Assert.Equal(5, cut.FindAll("[data-testid=routine-set]").Count);

        cut.Find("[data-testid=filter-prs]").Click();
        Assert.Single(cut.FindAll("[data-testid=routine-exercise]"));
        var sets = cut.FindAll("[data-testid=routine-set]");
        Assert.Single(sets);
        Assert.Contains("85 kg × 8", sets[0].TextContent);
        Assert.NotNull(sets[0].QuerySelector("[data-testid=pr-badge]"));

        cut.Find("[data-testid=filter-all]").Click();
        Assert.Equal(5, cut.FindAll("[data-testid=routine-set]").Count);
    }

    [Fact]
    public async Task Exercises_NameLinksToLog()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8));

        var link = Open(routine, "?tab=exercises").Find("[data-testid=routine-exercise] a");

        Assert.Equal($"exercises/{ExerciseId("Bench Press")}/log", link.GetAttribute("href"));
    }

    [Fact]
    public async Task Exercises_Empty() =>
        Assert.Equal("No exercises yet in this routine.", Text(Open(await Routine(), "?tab=exercises"), "exercises-empty"));

    // ---- Muscles tab ----
    // Chest A (Bench Press) + Legs A (Squat) per cycle: Chest 1, Arms 0.5, Shoulders 0.5, Legs 1, Back 0.5 (total 3.5).

    private static IElement Card(IRenderedComponent<RoutineOverviewPage> cut, string bodyPart) =>
        cut.FindAll("[data-testid=bodypart-card]").Single(c => c.GetAttribute("data-bodypart") == bodyPart);

    private static string In(IElement e, string testId) => e.QuerySelector($"[data-testid={testId}]")!.TextContent.Trim();

    [Fact]
    public async Task Muscles_BodyPartCards_ShowPlannedAndDone()
    {
        using var _ = new CultureScope("en-GB");
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8), ("Bench Press", 80, 8), ("Bench Press", 80, 8));

        var cut = Open(routine, "?tab=muscles");

        Assert.Equal("1 per cycle", In(Card(cut, "Chest"), "planned"));
        Assert.Equal("3 sets", In(Card(cut, "Chest"), "done"));
        Assert.Equal("0.5 per cycle", In(Card(cut, "Arms"), "planned"));
        Assert.Equal("1.5 sets", In(Card(cut, "Arms"), "done"));
    }

    [Fact]
    public async Task Muscles_Expand_ShowsMuscleRows_WithoutWeeklyAverageForShortRange()
    {
        using var _ = new CultureScope("en-GB");
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8));

        var cut = Open(routine, "?tab=muscles");
        Card(cut, "Arms").QuerySelector("button")!.Click();

        var triceps = cut.FindAll("[data-testid=muscle-row]").Single(r => r.TextContent.Contains("Triceps"));
        Assert.Equal("0.5 per cycle", In(triceps, "planned"));
        Assert.Equal("0.5 sets", In(triceps, "done"));
        Assert.DoesNotContain("/wk", triceps.TextContent);
    }

    [Fact]
    public async Task Muscles_LongRange_ShowsWeeklyAverage()
    {
        using var _ = new CultureScope("en-GB");
        var routine = await Routine(start: D(12, 1));
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8));

        var cut = Open(routine, "?tab=muscles");
        Card(cut, "Chest").QuerySelector("button")!.Click();

        var chest = cut.FindAll("[data-testid=muscle-row]").Single(r => r.TextContent.Contains("Chest"));
        Assert.Contains("/wk", In(chest, "done"));
    }

    [Fact]
    public async Task Muscles_ShareBars()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8), ("Bench Press", 80, 8));

        var chest = Card(Open(routine, "?tab=muscles"), "Chest");

        // Planned: 1 of 3.5. Done: Chest 2, Arms 1, Shoulders 1 → 2 of 4.
        Assert.Contains("width:29%", chest.QuerySelector("[data-testid=planned-bar]")!.GetAttribute("style"));
        Assert.Contains("width:50%", chest.QuerySelector("[data-testid=done-bar]")!.GetAttribute("style"));
    }

    [Fact]
    public async Task Muscles_NotInRoutineWarning()
    {
        var routine = await Routine();

        var text = Text(Open(routine, "?tab=muscles"), "not-planned");

        Assert.StartsWith("Not in this routine:", text);
        Assert.Contains("Core", text);
        Assert.Contains("Biceps", text);
        Assert.DoesNotContain("Abs", text);
        Assert.DoesNotContain("Chest", text);
    }

    [Fact]
    public async Task Muscles_BeforeStart_DoneDashAndNoDoneBars()
    {
        var routine = await Routine(start: D(12, 20));

        var cut = Open(routine, "?tab=muscles");

        Assert.Equal("–", In(Card(cut, "Chest"), "done"));
        Assert.Empty(cut.FindAll("[data-testid=done-bar]"));
        Assert.Equal("1 per cycle", In(Card(cut, "Chest"), "planned"));
    }

    [Fact]
    public async Task Muscles_EmptyDraft_ZeroTotals_NoCrash()
    {
        var routine = await Routine(draft: true, noDays: true);

        var cut = Open(routine, "?tab=muscles");

        Assert.Equal("tab-muscles", CurrentTab(cut));
        Assert.Equal(6, cut.FindAll("[data-testid=bodypart-card]").Count);
        Assert.All(cut.FindAll("[data-testid=bodypart-card]"), c => Assert.Equal("0 per cycle", In(c, "planned")));
        Assert.All(cut.FindAll("[data-testid=planned-bar]"), b => Assert.Contains("width:0%", b.GetAttribute("style")));
    }

    [Fact]
    public async Task BackLink_FromSettings_GoesToSettings_AndTabsKeepIt()
    {
        var routine = await Routine();

        var cut = Open(routine, "?from=settings");

        var back = cut.Find("[data-testid=overview-back]");
        Assert.Equal("settings", back.GetAttribute("href"));
        Assert.Equal("‹ Settings", back.TextContent.Trim());
        Assert.All(cut.FindAll("[data-testid=home-link]"), a => Assert.EndsWith("&from=settings", a.GetAttribute("href")));
    }

    [Fact]
    public async Task BackLink_Default_GoesToWorkout()
    {
        var routine = await Routine();

        var back = Open(routine).Find("[data-testid=overview-back]");

        Assert.Equal("", back.GetAttribute("href"));
        Assert.Equal("‹ Workout", back.TextContent.Trim());
    }

    [Fact]
    public async Task Exercises_NoEarlierBest_NoBadge()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8), ("Bench Press", 85, 8));

        Assert.Empty(Open(routine, "?tab=exercises").FindAll("[data-testid=pr-badge]"));
    }

    [Fact]
    public async Task Exercises_PrsOnly_Empty()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8));

        var cut = Open(routine, "?tab=exercises");
        cut.Find("[data-testid=filter-prs]").Click();

        Assert.Equal("No PRs yet in this routine.", Text(cut, "exercises-empty"));
        Assert.NotNull(cut.Find("[data-testid=filter-all]"));
    }

    [Fact]
    public async Task Exercises_PrsQuery_PreselectsFilter()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8));

        var cut = Open(routine, "?tab=exercises&prs=1");

        Assert.Equal("true", cut.Find("[data-testid=filter-prs]").GetAttribute("aria-pressed"));
    }

    // ---- Overview (home) ----

    [Fact]
    public async Task Default_IsOverview_ForEveryStatus()
    {
        var active = await Routine(end: D(12, 19), name: "A");
        var upcoming = await Routine(start: D(12, 20), end: D(12, 31), name: "U");
        var ended = await Routine(start: D(12, 1), end: D(12, 16), name: "E");
        var draft = await Routine(draft: true, name: "D");

        foreach (var routine in new[] { active, upcoming, ended, draft })
        {
            var cut = Open(routine);
            Assert.NotNull(cut.Find("[data-testid=routine-home]"));
            Assert.Empty(cut.FindAll("[data-testid=view-title]"));
        }
    }

    [Fact]
    public async Task DetailView_HasOverviewBackLink()
    {
        var routine = await Routine();

        var cut = Open(routine, "?tab=history");
        var back = cut.Find("[data-testid=overview-back]");
        Assert.Equal("‹ Overview", back.TextContent.Trim());
        Assert.Equal($"routine/{routine.Id}", back.GetAttribute("href"));

        var fromSettings = Open(routine, "?tab=history&from=settings");
        Assert.Equal($"routine/{routine.Id}?from=settings", fromSettings.Find("[data-testid=overview-back]").GetAttribute("href"));
    }

    [Fact]
    public async Task Overview_NoSummaryLine()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Bench Press", 80, 8));

        Assert.Empty(Open(routine).FindAll("[data-testid=routine-summary]"));
    }

    private static List<(string Label, string What)> Tiles(IRenderedComponent<RoutineOverviewPage> cut) =>
        cut.FindAll("[data-testid=next-day]")
            .Select(t => (In(t, "next-day-label"), In(t, "next-day-what")))
            .ToList();

    [Fact]
    public async Task NextDays_FiveTilesFromToday()
    {
        using var _ = new CultureScope("en-GB");
        var routine = await Routine();

        var tiles = Tiles(Open(routine));

        Assert.Equal([("Today", "Legs A"), ("Sat", "Rest"), ("Sun", "Chest A"), ("Mon", "Legs A"), ("Tue", "Rest")], tiles);
    }

    [Fact]
    public async Task NextDays_CutAtEnd() =>
        Assert.Equal(3, Tiles(Open(await Routine(end: D(12, 20)))).Count);

    [Fact]
    public async Task NextDays_FutureStart_BeginsAtStart()
    {
        using var _ = new CultureScope("en-GB");
        var tiles = Tiles(Open(await Routine(start: D(1, 4, 2027))));

        Assert.Equal(5, tiles.Count);
        Assert.Equal(("Mon", "Chest A"), tiles[0]);
    }

    [Fact]
    public async Task NextDays_Ended()
    {
        using var _ = new CultureScope("en-GB");
        var cut = Open(await Routine(start: D(12, 1), end: D(12, 16)));

        Assert.Equal("Ended 16 Dec 2026.", Text(cut, "next-days-ended"));
        Assert.Empty(cut.FindAll("[data-testid=next-day]"));
    }

    [Fact]
    public async Task NextDays_Draft() =>
        Assert.Equal("Not scheduled.", Text(Open(await Routine(draft: true)), "next-days-draft"));

    [Fact]
    public async Task NextDays_ChangedDayHasDot()
    {
        var routine = await Routine();
        await Routines.SkipAsync(routine.Id, D(12, 19));

        var tile = Open(routine).FindAll("[data-testid=next-day]")[1];

        Assert.Equal("Skipped", In(tile, "next-day-what"));
        Assert.NotNull(tile.QuerySelector("[data-testid=next-day-changed]"));
    }

    [Fact]
    public async Task Counts_WorkoutsAndPrs()
    {
        var routine = await Routine();
        await Log(D(12, 10), _chest, ("Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Bench Press", 85, 8));
        await Log(D(12, 18), _legs, ("Squat", 100, 5));

        var cut = Open(routine);

        var workouts = cut.Find("[data-testid=count-workouts]");
        var prs = cut.Find("[data-testid=count-prs]");
        Assert.Equal("2", In(workouts, "count"));
        Assert.Equal("1", In(prs, "count"));
        Assert.Equal($"routine/{routine.Id}?tab=history", workouts.GetAttribute("href"));
        Assert.Equal($"routine/{routine.Id}?tab=exercises&prs=1", prs.GetAttribute("href"));
    }

    [Fact]
    public async Task Figure_Shown_AndLinksToMuscles()
    {
        var routine = await Routine();

        var link = Open(routine).Find("[data-testid=figure-link]");

        Assert.Equal($"routine/{routine.Id}?tab=muscles", link.GetAttribute("href"));
        Assert.StartsWith("Planned per cycle: ", link.QuerySelector("[role=img]")!.GetAttribute("aria-label"));
        Assert.Equal(2, link.QuerySelectorAll("svg").Length);
    }

    [Fact]
    public async Task BottomLinks()
    {
        var routine = await Routine();

        var links = Open(routine).FindAll("[data-testid=home-link]");

        Assert.Equal(["History", "Upcoming", "Exercises", "Muscles"], links.Select(a => a.TextContent.Replace("›", "").Trim()));
        Assert.Equal(new[] { "history", "upcoming", "exercises", "muscles" }.Select(t => $"routine/{routine.Id}?tab={t}"), links.Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public async Task BareRoute_LinksUseResolvedId()
    {
        var routine = await Routine();

        var cut = Open();

        Assert.Contains(routine.Id.ToString(), cut.Find("[data-testid=count-workouts]").GetAttribute("href"));
    }

    [Fact]
    public async Task ChangeQuery_StillOpensUpcoming()
    {
        var routine = await Routine();

        var cut = Open(null, "?change=2026-12-18");

        Assert.Equal("tab-upcoming", CurrentTab(cut));
        Assert.NotNull(cut.Find("[data-testid=change-skip]"));
    }

    [Fact]
    public async Task Exercises_TabLinkAfterPrsQuery_ShowsAllSets()
    {
        var routine = await Routine();
        await Log(D(12, 10), _chest, ("Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Bench Press", 85, 8), ("Bench Press", 80, 8));
        var nav = Services.GetRequiredService<NavigationManager>();

        var cut = Open(routine, "?tab=exercises&prs=1");
        Assert.Single(cut.FindAll("[data-testid=routine-set]"));

        nav.NavigateTo($"/routine/{routine.Id}?tab=exercises");
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-testid=routine-set]").Count));
        Assert.Equal("true", cut.Find("[data-testid=filter-all]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task ChangeQuery_BackLinkGoesToWorkout()
    {
        await Routine();

        var back = Open(null, "?change=2026-12-18").Find("[data-testid=overview-back]");

        Assert.Equal("‹ Workout", back.TextContent.Trim());
        Assert.Equal("", back.GetAttribute("href"));
    }

    [Fact]
    public async Task NextDays_CardLinksToUpcoming()
    {
        var routine = await Routine();

        Assert.Equal($"routine/{routine.Id}?tab=upcoming", Open(routine).Find("[data-testid=next-days]").GetAttribute("href"));
        Assert.Equal($"routine/{routine.Id}?tab=upcoming&from=settings",
            Open(routine, "?from=settings").Find("[data-testid=next-days]").GetAttribute("href"));
    }

    [Fact]
    public async Task Counts_HaveIcons()
    {
        var cut = Open(await Routine());

        Assert.NotNull(cut.Find("[data-testid=count-workouts] svg[data-icon=dumbbell]"));
        Assert.NotNull(cut.Find("[data-testid=count-prs] svg[data-icon=trophy]"));
    }
}
