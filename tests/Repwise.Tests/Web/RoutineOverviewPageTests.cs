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
        _chest ??= await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Chest A", ExerciseIds = [ExerciseId("Barbell Bench Press")] });
        _legs ??= await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Legs A", ExerciseIds = [ExerciseId("Barbell Squat")] });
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
        Assert.Equal($"library/routines/{routine.Id}?from=overview", cut.Find("[data-testid=routine-edit]").GetAttribute("href"));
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
        Assert.Equal("library?tab=routines", cut.Find("[data-testid=no-routine] a").GetAttribute("href"));
    }

    [Fact]
    public async Task UnknownId_ShowsNotFound()
    {
        var routine = new Routine { Id = Guid.NewGuid(), Name = "Ghost" };

        var cut = Open(routine);

        Assert.StartsWith("Routine not found.", Text(cut, "routine-not-found"));
        Assert.Equal("library?tab=routines", cut.Find("[data-testid=routine-not-found] a").GetAttribute("href"));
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
        var first = await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8), ("Barbell Bench Press", 80, 8), ("Barbell Bench Press", 80, 7));
        var second = await Log(D(12, 18), _legs, ("Barbell Squat", 100, 5));

        var rows = Open(routine, "?tab=history").FindAll("[data-testid=routine-workout]");

        Assert.Equal([$"history/{second.Id}", $"history/{first.Id}"], rows.Select(r => r.GetAttribute("href")));
        Assert.Contains("Thursday 17 December 2026", rows[1].TextContent);
        Assert.Contains("Chest A", rows[1].TextContent);
        Assert.Contains("3 sets", rows[1].TextContent);
        Assert.Contains("Barbell Bench Press", rows[1].TextContent);
    }

    [Fact]
    public async Task History_ShowsRoutineDayAndOffPlan()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8));
        await Log(D(12, 18), _chest, ("Barbell Bench Press", 80, 8));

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
        await Log(D(12, 18), _chest, ("Barbell Bench Press", 80, 8));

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
        await Log(D(12, 10), _chest, ("Barbell Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8), ("Barbell Bench Press", 85, 8));
        await Log(D(12, 18), _chest, ("Barbell Bench Press", 82.5m, 8));

        var card = Open(routine, "?tab=exercises").Find("[data-testid=routine-exercise]");

        Assert.Contains("Barbell Bench Press", card.TextContent);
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
        await Log(D(12, 10), _chest, ("Barbell Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8), ("Barbell Bench Press", 85, 8), ("Barbell Squat", 100, 5));
        await Log(D(12, 18), _legs, ("Barbell Squat", 90, 5), ("Barbell Squat", 100, 5));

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
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8));

        var link = Open(routine, "?tab=exercises").Find("[data-testid=routine-exercise] a");

        Assert.Equal($"exercises/{ExerciseId("Barbell Bench Press")}/log", link.GetAttribute("href"));
    }

    [Fact]
    public async Task Exercises_Empty() =>
        Assert.Equal("No exercises yet in this routine.", Text(Open(await Routine(), "?tab=exercises"), "exercises-empty"));

    // ---- Muscles view ----

    private static string In(IElement e, string testId) => e.QuerySelector($"[data-testid={testId}]")!.TextContent.Trim();

    private async Task<WorkoutPlan> PlanOf(string name, params string[] exercises) =>
        await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = name, ExerciseIds = exercises.Select(ExerciseId).ToList() });

    /// <summary>Chest A (Bench, Incline Bench, Dip), Back A (Deadlift, Back Extension), Arms A (Skull Crusher), rest.</summary>
    private async Task<Routine> SplitRoutine(bool chestTwice = false)
    {
        var chest = await PlanOf("Chest A", "Barbell Bench Press", "Barbell Incline Bench Press", "Dip");
        var back = await PlanOf("Back A", "Barbell Deadlift", "Back Extension");
        var arms = await PlanOf("Arms A", "Barbell Skull Crusher");
        Guid?[] days = chestTwice ? [chest.Id, back.Id, arms.Id, chest.Id, null] : [chest.Id, back.Id, arms.Id, null];
        return await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "Split", StartDate = D(12, 17), Days = days });
    }

    private static List<string> MuscleNames(IRenderedComponent<RoutineOverviewPage> cut) =>
        cut.FindAll("[data-testid=muscle-row]").Select(r => In(r, "muscle-name")).ToList();

    private static IElement MuscleRow(IRenderedComponent<RoutineOverviewPage> cut, Muscle muscle) =>
        cut.FindAll("[data-testid=muscle-row]").Single(r => r.GetAttribute("data-muscle") == muscle.ToString());

    [Fact]
    public async Task Muscles_DefaultSort_MostSetsFirst()
    {
        var cut = Open(await SplitRoutine(), "?tab=muscles");

        var rows = cut.FindAll("[data-testid=muscle-row]");
        Assert.Equal(18, rows.Count);
        Assert.Equal(["Chest", "Lower back", "Triceps"], MuscleNames(cut).Take(3));
        Assert.Equal(["9", "6", "3"], rows.Take(3).Select(r => In(r, "muscle-count")));
        Assert.Contains("opacity-60", MuscleRow(cut, Muscle.Calves).ClassName);
        Assert.DoesNotContain("opacity-60", MuscleRow(cut, Muscle.Chest).ClassName);
        Assert.Equal("Count", cut.Find("[data-testid=sort]").GetAttribute("value"));
        Assert.Equal("All muscle groups", Text(cut, "filter-label"));
    }

    [Fact]
    public async Task Muscles_Row_ShowsExercisesAndAlso()
    {
        var routine = await SplitRoutine();
        var cut = Open(routine, "?tab=muscles");

        var triceps = MuscleRow(cut, Muscle.Triceps);
        var link = triceps.QuerySelector("[data-testid=primary-exercise]")!;
        Assert.Equal("Barbell Skull Crusher", link.TextContent.Trim());
        Assert.Equal($"exercises/{ExerciseId("Barbell Skull Crusher")}?routine={routine.Id}", link.GetAttribute("href"));
        Assert.Equal("Also: Barbell Bench Press, Barbell Incline Bench Press, Dip", In(triceps, "also"));
        var also = triceps.QuerySelectorAll("[data-testid=also-exercise]");
        Assert.Equal(["Barbell Bench Press", "Barbell Incline Bench Press", "Dip"], also.Select(e => e.TextContent.Trim()));
        Assert.Equal($"exercises/{ExerciseId("Dip")}?routine={routine.Id}", also[2].GetAttribute("href"));
    }

    [Fact]
    public async Task Muscles_FromLibrary_ExerciseLinksKeepIt()
    {
        var routine = await SplitRoutine();

        var cut = Open(routine, "?tab=muscles&from=library");

        var triceps = MuscleRow(cut, Muscle.Triceps);
        Assert.Equal($"exercises/{ExerciseId("Barbell Skull Crusher")}?routine={routine.Id}&from=library",
            triceps.QuerySelector("[data-testid=primary-exercise]")!.GetAttribute("href"));
        Assert.Equal($"exercises/{ExerciseId("Dip")}?routine={routine.Id}&from=library",
            triceps.QuerySelectorAll("[data-testid=also-exercise]")[2].GetAttribute("href"));
    }

    [Fact]
    public async Task Muscles_TimesSuffix()
    {
        var cut = Open(await SplitRoutine(chestTwice: true), "?tab=muscles");

        var chest = MuscleRow(cut, Muscle.Chest);
        Assert.Equal("18", In(chest, "muscle-count"));
        Assert.Contains("Bench Press ×2", chest.TextContent);
    }

    [Fact]
    public async Task Muscles_SortAZ_And_ZA()
    {
        var expected = Enum.GetValues<Muscle>().Select(Repwise.Web.Services.DisplayNames.Of)
            .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        var cut = Open(await SplitRoutine(), "?tab=muscles");

        cut.Find("[data-testid=sort]").Change("AZ");
        Assert.Equal(expected, MuscleNames(cut));

        cut.Find("[data-testid=sort]").Change("ZA");
        Assert.Equal(Enumerable.Reverse(expected), MuscleNames(cut));
        Assert.Equal("ZA", cut.Find("[data-testid=sort]").GetAttribute("value"));
    }

    [Fact]
    public async Task Muscles_SortLeastFirst()
    {
        var cut = Open(await SplitRoutine(), "?tab=muscles");

        cut.Find("[data-testid=sort]").Change("Least");

        var names = MuscleNames(cut);
        Assert.Equal(["Triceps", "Lower back", "Chest"], names.TakeLast(3));
        Assert.Equal("Abs", names[0]);
        Assert.Equal(["Most sets", "Fewest sets", "A–Z", "Z–A"],
            cut.FindAll("[data-testid=sort] option").Select(o => o.TextContent.Trim()));
    }

    [Fact]
    public async Task Muscles_FilterBodyPart()
    {
        var cut = Open(await SplitRoutine(), "?tab=muscles");
        Assert.Empty(cut.FindAll("[data-testid=filter-panel]"));

        cut.Find("[data-testid=filter-toggle]").Click();
        cut.Find("[data-testid=filter-arms]").Change(true);

        Assert.Equal(["Triceps", "Biceps", "Forearms"], MuscleNames(cut));
        Assert.True(cut.Find("[data-testid=filter-arms]").HasAttribute("checked"));
        Assert.Equal("Arms", Text(cut, "filter-label"));
        cut.Find("[data-testid=filter-clear]").Click();
        Assert.Equal(18, MuscleNames(cut).Count);
        Assert.Equal("All muscle groups", Text(cut, "filter-label"));
    }

    [Fact]
    public async Task Muscles_FilterSeveralBodyParts_AndUntick()
    {
        var cut = Open(await SplitRoutine(), "?tab=muscles");
        cut.Find("[data-testid=filter-toggle]").Click();

        cut.Find("[data-testid=filter-arms]").Change(true);
        cut.Find("[data-testid=filter-chest]").Change(true);
        Assert.Equal(["Chest", "Triceps", "Biceps", "Forearms"], MuscleNames(cut));
        Assert.Equal("Chest, Arms", Text(cut, "filter-label"));

        cut.Find("[data-testid=filter-core]").Change(true);
        Assert.Equal("3 muscle groups", Text(cut, "filter-label"));

        cut.Find("[data-testid=filter-arms]").Change(false);
        Assert.Equal(["Chest", "Abs", "Obliques"], MuscleNames(cut));
    }

    [Fact]
    public async Task Muscles_FilterPanel_ClosesOnDoneOrBackdrop_KeepingSelection()
    {
        var cut = Open(await SplitRoutine(), "?tab=muscles");

        cut.Find("[data-testid=filter-toggle]").Click();
        cut.Find("[data-testid=filter-arms]").Change(true);
        cut.Find("[data-testid=filter-done]").Click();
        Assert.Empty(cut.FindAll("[data-testid=filter-panel]"));
        Assert.Equal(3, MuscleNames(cut).Count);

        cut.Find("[data-testid=filter-toggle]").Click();
        cut.Find("[data-testid=filter-backdrop]").Click();
        Assert.Empty(cut.FindAll("[data-testid=filter-panel]"));
        Assert.Equal(3, MuscleNames(cut).Count);
    }

    [Fact]
    public async Task Muscles_FilterThenSortZA()
    {
        var cut = Open(await SplitRoutine(), "?tab=muscles");

        cut.Find("[data-testid=filter-toggle]").Click();
        cut.Find("[data-testid=filter-arms]").Change(true);
        cut.Find("[data-testid=sort]").Change("ZA");

        Assert.Equal(["Triceps", "Forearms", "Biceps"], MuscleNames(cut));
    }

    [Fact]
    public async Task Muscles_EmptyDraft_ShowsHint()
    {
        var routine = await Routine(draft: true, noDays: true);

        Assert.Equal("Add plan days to see which exercises train which muscles.", Text(Open(routine, "?tab=muscles"), "muscles-empty"));
    }

    [Fact]
    public async Task BackLink_FromLibrary_GoesToLibrary_AndTabsKeepIt()
    {
        var routine = await Routine();

        var cut = Open(routine, "?from=library");

        var back = cut.Find("[data-testid=overview-back]");
        Assert.Equal("library", back.GetAttribute("href"));
        Assert.Equal("‹ Library", back.TextContent.Trim());
        Assert.All(cut.FindAll("[data-testid=home-link]"), a => Assert.Contains("&from=library", a.GetAttribute("href")));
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
    public async Task Exercises_FirstDoneInRoutine_BadgesOnlyTheLaterRecord()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8), ("Barbell Bench Press", 85, 8));

        var sets = Open(routine, "?tab=exercises").FindAll("[data-testid=routine-set]");

        Assert.Equal([true, false], sets.Select(e => e.QuerySelector("[data-testid=pr-badge]") is not null));
        Assert.Contains("85 kg × 8", sets[0].TextContent);
    }

    [Fact]
    public async Task IssueExample_CountsOnePr_AndListsOnlyThatSet()
    {
        using var _ = new CultureScope("en-GB");
        // The clock cannot go back to 2 Mar; the routine has ended by "today", so the range is the same.
        var routine = await Routine(start: D(1, 1), end: D(3, 1));
        foreach (var (date, kg, reps) in new (DateOnly, decimal, int)[]
        {
            (D(12, 26, 2025), 23, 6), (D(1, 28), 26, 6), (D(2, 2), 11, 8), (D(2, 3), 26, 8),
            (D(2, 7), 26, 6), (D(2, 13), 26, 8), (D(2, 19), 28, 8), (D(3, 2), 32, 8),
        })
            await Log(date, _chest, ("Barbell Bench Press", kg, reps));

        Assert.Equal("1", Open(routine).Find("[data-testid=count-prs] [data-testid=count]").TextContent.Trim());
        var set = Assert.Single(Open(routine, "?tab=exercises&view=prs").FindAll("[data-testid=routine-set]"));
        Assert.Equal("Thu 19 Feb · 28 kg × 8", set.QuerySelector("[data-testid=set-text]")!.TextContent.Trim());
    }

    [Fact]
    public async Task Exercises_PrsOnly_Empty()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8));

        var cut = Open(routine, "?tab=exercises");
        cut.Find("[data-testid=filter-prs]").Click();

        Assert.Equal("No PRs yet in this routine.", Text(cut, "exercises-empty"));
        Assert.NotNull(cut.Find("[data-testid=filter-all]"));
    }

    [Fact]
    public async Task Exercises_PrsQuery_PreselectsFilter()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8));

        var cut = Open(routine, "?tab=exercises&view=prs");

        Assert.Equal("true", cut.Find("[data-testid=filter-prs]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task Exercises_PlansQuery_PreselectsInPlans()
    {
        var routine = await SplitRoutine();

        var cut = Open(routine, "?tab=exercises&view=plans");

        Assert.Equal("true", cut.Find("[data-testid=filter-plans]").GetAttribute("aria-pressed"));
        Assert.NotEmpty(cut.FindAll("[data-testid=planned-exercise]"));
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

        var fromLibrary = Open(routine, "?tab=history&from=library");
        Assert.Equal($"routine/{routine.Id}?from=library", fromLibrary.Find("[data-testid=overview-back]").GetAttribute("href"));
    }

    [Fact]
    public async Task Overview_NoSummaryLine()
    {
        var routine = await Routine();
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8));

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
        await Log(D(12, 10), _chest, ("Barbell Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 85, 8));
        await Log(D(12, 18), _legs, ("Barbell Squat", 100, 5));

        var cut = Open(routine);

        var workouts = cut.Find("[data-testid=count-workouts]");
        var prs = cut.Find("[data-testid=count-prs]");
        Assert.Equal("2", In(workouts, "count"));
        Assert.Equal("1", In(prs, "count"));
        Assert.Equal($"routine/{routine.Id}?tab=history", workouts.GetAttribute("href"));
        Assert.Equal($"routine/{routine.Id}?tab=exercises&view=prs", prs.GetAttribute("href"));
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
        Assert.Equal(new[] { "history", "upcoming", "exercises&view=plans", "muscles" }.Select(t => $"routine/{routine.Id}?tab={t}"), links.Select(a => a.GetAttribute("href")));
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
        await Log(D(12, 10), _chest, ("Barbell Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 85, 8), ("Barbell Bench Press", 80, 8));
        var nav = Services.GetRequiredService<NavigationManager>();

        var cut = Open(routine, "?tab=exercises&view=prs");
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
        Assert.Equal($"routine/{routine.Id}?tab=upcoming&from=library",
            Open(routine, "?from=library").Find("[data-testid=next-days]").GetAttribute("href"));
    }

    [Fact]
    public async Task Counts_SetsDone_BetweenWorkoutsAndPrs()
    {
        var routine = await Routine();
        await Log(D(12, 10), _chest, ("Barbell Bench Press", 80, 8));
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 85, 8), ("Barbell Bench Press", 80, 8));
        await Log(D(12, 18), _legs, ("Barbell Squat", 100, 5));

        var cut = Open(routine);

        var sets = cut.Find("[data-testid=count-sets]");
        Assert.Equal("3", In(sets, "count"));
        Assert.Equal($"routine/{routine.Id}?tab=exercises&view=all", sets.GetAttribute("href"));
        Assert.NotNull(sets.QuerySelector("svg[data-icon=layers]"));
        Assert.Equal(["count-workouts", "count-sets", "count-prs"],
            cut.FindAll("[data-testid^=count-]").Select(e => e.GetAttribute("data-testid")));
    }

    private static string[] CycleDays(IRenderedComponent<RoutineOverviewPage> cut) =>
        cut.FindAll("[data-testid=cycle-day]").Select(d => $"{In(d, "cycle-day-label")}: {In(d, "cycle-day-what")}").ToArray();

    [Fact]
    public async Task CycleDays_ListsEveryDay_TodayMarked()
    {
        var cut = Open(await Routine());

        Assert.Equal(["Day 1: Chest A", "Day 2: Legs A", "Day 3: Rest"], CycleDays(cut));
        // Started Thu 17 Dec, so Fri 18 Dec is day 2.
        var today = Assert.Single(cut.FindAll("[data-testid=cycle-day][aria-current=date]"));
        Assert.Equal("Day 2", In(today, "cycle-day-label"));
        Assert.Equal("Today", In(today, "cycle-day-today"));
        Assert.Single(cut.FindAll("[data-testid=cycle-day-today]"));
    }

    [Fact]
    public async Task CycleDays_BetweenFigureAndLinks()
    {
        var days = Open(await Routine()).Find("[data-testid=cycle-days]");

        Assert.Equal("figure-link", days.PreviousElementSibling!.GetAttribute("data-testid"));
        Assert.NotNull(days.NextElementSibling!.QuerySelector("[data-testid=home-link]"));
    }

    [Fact]
    public async Task CycleDays_IgnoreChangesToSingleDates()
    {
        var routine = await Routine();
        await Routines.SkipAsync(routine.Id, D(12, 18));

        Assert.Equal(["Day 1: Chest A", "Day 2: Legs A", "Day 3: Rest"], CycleDays(Open(routine)));
    }

    [Fact]
    public async Task CycleDays_Draft_ListedWithoutToday()
    {
        var cut = Open(await Routine(draft: true));

        Assert.Equal(3, CycleDays(cut).Length);
        Assert.Empty(cut.FindAll("[data-testid=cycle-day][aria-current]"));
    }

    [Fact]
    public async Task CycleDays_NoDays_ShowsHint()
    {
        var cut = Open(await Routine(draft: true, noDays: true));

        Assert.Empty(cut.FindAll("[data-testid=cycle-day]"));
        Assert.Equal("No days yet.", cut.Find("[data-testid=cycle-days-empty]").TextContent.Trim());
    }

    [Fact]
    public async Task CycleDays_DeletedPlan_ReadsPlanRemoved()
    {
        var routine = await Routine();
        await Plans.DeleteAsync(_legs.Id);

        Assert.Equal("Day 2: Plan removed", CycleDays(Open(routine))[1]);
    }

    [Fact]
    public async Task Counts_WorkoutsExpected_WithEndDate()
    {
        // Chest, Legs, rest from 17 Dec: training on 17, 18, 20, 21, 23 and 24 Dec.
        var routine = await Routine(end: D(12, 25));
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8));

        var workouts = Open(routine).Find("[data-testid=count-workouts]");

        Assert.Equal("1", In(workouts, "count"));
        Assert.Equal("/ 6", In(workouts, "expected"));
        Assert.Null(workouts.QuerySelector("svg[data-icon=infinity]"));
    }

    [Fact]
    public async Task Counts_SetsExpected_WithEndDate()
    {
        // Six training days of one exercise with the default 3 sets.
        var routine = await Routine(end: D(12, 25));
        await Log(D(12, 17), _chest, ("Barbell Bench Press", 80, 8));

        var sets = Open(routine).Find("[data-testid=count-sets]");

        Assert.Equal("1", In(sets, "count"));
        Assert.Equal("/ 18", In(sets, "expected"));
    }

    [Fact]
    public async Task Counts_WorkoutsAndSetsExpected_NoEndDate_ShowInfinityIcon()
    {
        var cut = Open(await Routine());

        Assert.NotNull(cut.Find("[data-testid=count-sets] [data-testid=expected] svg[data-icon=infinity]"));
        var icon = cut.Find("[data-testid=count-workouts]").QuerySelector("[data-testid=expected] svg[data-icon=infinity]");
        Assert.NotNull(icon);
        Assert.Equal("no end date", icon.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Counts_HaveIcons()
    {
        var cut = Open(await Routine());

        Assert.NotNull(cut.Find("[data-testid=count-workouts] svg[data-icon=dumbbell]"));
        Assert.NotNull(cut.Find("[data-testid=count-prs] svg[data-icon=trophy]"));
    }

    [Fact]
    public async Task Exercises_InPlans_ListsPlanExercises_EvenWithoutWorkouts()
    {
        var routine = await SplitRoutine();

        var cut = Open(routine, "?tab=exercises");
        cut.Find("[data-testid=filter-plans]").Click();

        var rows = cut.FindAll("[data-testid=planned-exercise]");
        Assert.Equal(["Back Extension", "Barbell Bench Press", "Barbell Deadlift", "Barbell Incline Bench Press", "Barbell Skull Crusher", "Dip"],
            rows.Select(r => r.QuerySelector("a")!.TextContent.Trim()));
        Assert.Equal($"exercises/{ExerciseId("Dip")}/log", rows[5].QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Chest A", In(rows[5], "planned-in"));
        Assert.Empty(cut.FindAll("[data-testid=routine-set]"));
        Assert.Equal("true", cut.Find("[data-testid=filter-plans]").GetAttribute("aria-pressed"));
        Assert.Equal(["All sets", "PRs only", "In plans"],
            new[] { "filter-all", "filter-prs", "filter-plans" }.Select(id => cut.Find($"[data-testid={id}]").TextContent.Trim()));
    }

    [Fact]
    public async Task Exercises_InPlans_NoPlanDays_ShowsHint()
    {
        var routine = await Routine(draft: true, noDays: true);

        var cut = Open(routine, "?tab=exercises");
        cut.Find("[data-testid=filter-plans]").Click();

        Assert.Equal("No exercises in this routine's plans yet.", Text(cut, "exercises-empty"));
    }
}
