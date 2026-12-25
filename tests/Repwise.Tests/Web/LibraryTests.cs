using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class LibraryTests : AppTestContext
{
    private const string Key = "repwise.librarySection";

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private void Stored(string value) =>
        JSInterop.Setup<string?>("localStorage.getItem", Key).SetResult(value);

    private IRenderedComponent<Library> Open(string? tab = null)
    {
        Nav.NavigateTo(tab is null ? "library" : $"library?tab={tab}");
        return Render<Library>();
    }

    private static string Selected(IRenderedComponent<Library> cut) =>
        cut.Find("[aria-pressed=true]").TextContent;

    private static void Swipe(IRenderedComponent<Library> cut, double dx, double dy = 0)
    {
        cut.Find("[data-testid=swipe-area]").TouchStart(new TouchEventArgs { Touches = [new TouchPoint { ClientX = 300, ClientY = 300 }] });
        cut.Find("[data-testid=swipe-area]").TouchEnd(new TouchEventArgs { ChangedTouches = [new TouchPoint { ClientX = 300 + dx, ClientY = 300 + dy }] });
    }

    [Fact]
    public async Task Library_ListsFamilies_WithVariationCount()
    {
        var bench = (await Exercises.GetAsync(ExerciseId("Barbell Bench Press")))!;
        await Exercises.SaveAsync(bench with { IsArchived = true });

        var hammerId = ExerciseId("Dumbbell Hammer Curl");
        await Exercises.SaveAsync((await Exercises.GetAsync(hammerId))! with { IsArchived = true });

        var cut = Open("exercises");

        var rows = cut.FindAll("[data-testid=family-row]");
        Assert.Equal((await Families.GetAllAsync()).Count, rows.Count);
        var hammer = rows.Single(r => r.QuerySelector("span")!.TextContent == "Hammer Curl");
        Assert.Contains("5 variations", hammer.TextContent);
        Assert.EndsWith($"library/families/{(await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl").Id}", hammer.GetAttribute("href"));
        Assert.Equal("library/families/new", cut.Find("a[href='library/families/new']").GetAttribute("href"));
    }

    [Fact]
    public async Task RemovedFamilies_ShownInRemovedSection_NotInMainList()
    {
        var hammer = (await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl");
        var used = ExerciseId("Dumbbell Hammer Curl");
        var w = await Workouts.StartAsync();
        await Workouts.AddSetAsync(w.Id, used, 10, 8, false);
        await Families.RemoveAsync(hammer.Id);
        var twist = (await Families.GetAllAsync()).Single(f => f.Name == "Russian Twist");
        await Families.RemoveAsync(twist.Id);

        var cut = Open("exercises");

        var removed = cut.Find("[data-testid=removed-families]");
        Assert.Equal("Removed exercises (1)", removed.QuerySelector("summary")!.TextContent.Trim());
        Assert.Equal("Hammer Curl", removed.QuerySelector("[data-testid=family-row] span")!.TextContent);
        var main = cut.FindAll("[data-testid=family-row]").Where(r => !removed.Contains(r)).ToList();
        Assert.DoesNotContain(main, r => r.TextContent.Contains("Hammer Curl"));
        Assert.DoesNotContain(cut.FindAll("[data-testid=family-row]"), r => r.TextContent.Contains("Russian Twist"));
        Assert.NotNull(await Exercises.GetAsync(used));
        Assert.Contains(await Workouts.GetAllSetsAsync(), s => s.ExerciseId == used);
    }

    [Fact]
    public async Task RemovedFamily_ShowsArchivedCount_NotZeroVariations()
    {
        var hammer = (await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl");
        var w = await Workouts.StartAsync();
        await Workouts.AddSetAsync(w.Id, ExerciseId("Dumbbell Hammer Curl"), 10, 8, false);
        await Families.RemoveAsync(hammer.Id);
        var archivedCount = (await Exercises.GetAllAsync(includeArchived: true)).Count(e => e.FamilyId == hammer.Id && e.IsArchived);
        Assert.Equal(1, archivedCount);

        var cut = Open("exercises");

        var row = cut.Find("[data-testid=removed-families] [data-testid=family-row]");
        Assert.Contains($"{archivedCount} archived", row.TextContent);
        Assert.DoesNotContain("0 variations", row.TextContent);
    }

    [Fact]
    public async Task RemovedFamily_AddMatchingVariation_ComesBack()
    {
        var hammer = (await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl");
        var used = ExerciseId("Dumbbell Hammer Curl");
        var w = await Workouts.StartAsync();
        await Workouts.AddSetAsync(w.Id, used, 10, 8, false);
        await Families.RemoveAsync(hammer.Id);
        var cut = Open("exercises");
        Assert.Single(cut.FindAll("[data-testid=removed-families] [data-testid=family-row]"));
        var href = cut.Find("[data-testid=removed-families] [data-testid=family-row]").GetAttribute("href")!;
        Assert.EndsWith($"library/families/{hammer.Id}", href);
        var edit = Render<FamilyEdit>(p => p.Add(x => x.Id, hammer.Id));
        edit.Find("[data-testid=var-equipment]").Change(Equipment.Dumbbell.ToString());
        edit.Find("[data-testid=var-single]").Change(false);
        edit.Find("[data-testid=add-variation]").Click();
        edit.Find("[data-testid=save-family]").Click();

        var restored = await Exercises.GetAsync(used);
        Assert.False(restored!.IsArchived);
        var again = Open("exercises");
        Assert.Empty(again.FindAll("[data-testid=removed-families]"));
        Assert.Contains(again.FindAll("[data-testid=family-row]"), r => r.TextContent.Contains("Hammer Curl"));
    }

    private async Task SaveEverything()
    {
        await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "PPL", Days = [null] });
        var exId = ExerciseId("Barbell Bench Press");
        await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Live", ExerciseIds = [exId] });
        await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Old", ExerciseIds = [exId], IsArchived = true });
    }

    private static readonly (string Tab, string Row)[] Lists = [("plans", "plan-row"), ("routines", "routine-row"), ("exercises", "family-row")];

    [Fact]
    public async Task Library_Lists_HaveNoHandleNoRemove()
    {
        await SaveEverything();

        foreach (var (tab, id) in Lists)
        {
            var cut = Open(tab);
            Assert.NotEmpty(cut.FindAll($"[data-testid={id}]"));
            Assert.Empty(cut.FindAll("[data-testid=drag-handle]"));
            Assert.Empty(cut.FindAll("[data-testid=remove-item]"));
            Assert.Empty(cut.FindAll("button[aria-label=Remove]"));
        }
        Assert.Single(Open("plans").FindAll("[data-testid=archived-plans] [data-testid=plan-row]"));
    }

    [Fact]
    public async Task Library_Lists_UseSharedLook()
    {
        await SaveEverything();

        foreach (var (tab, id) in Lists)
            foreach (var link in Open(tab).FindAll($"[data-testid={id}]"))
            {
                Assert.Contains("h-14", link.ParentElement!.ClassName);
                Assert.Contains("rounded-2xl bg-stone-900", link.ParentElement.ParentElement!.ClassName);
            }
        Assert.Contains(Open("plans").FindAll("[data-testid=archived-plans] ol"), o => o.ClassName!.Contains("rounded-2xl bg-stone-900"));
    }

    [Fact]
    public async Task Library_Lists_HaveDividerLines()
    {
        await SaveEverything();

        foreach (var (tab, id) in Lists)
        {
            var cut = Open(tab);
            var rows = cut.FindAll($"[data-testid={id}]");
            Assert.NotEmpty(rows);
            foreach (var link in rows)
            {
                Assert.Contains("divide-y divide-stone-800", link.ParentElement!.ParentElement!.ClassName);
                Assert.DoesNotContain("rounded", link.ParentElement.ClassName);
                Assert.Contains("px-4", link.ParentElement.ParentElement.ClassName);
            }
        }
        Assert.All(Open("plans").FindAll("[data-testid=archived-plans] ol"), o => Assert.Contains("divide-y divide-stone-800", o.ClassName));
    }

    [Fact]
    public async Task Library_ListsRoutinesWithStatus()
    {
        using var _ = new Repwise.Tests.Support.CultureScope("en-GB");
        Task Save(string name, DateOnly? start, DateOnly? end) =>
            Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = name, StartDate = start, EndDate = end, Days = [null] });
        await Save("Draft", null, null);
        await Save("Next", new DateOnly(2027, 1, 1), null);
        await Save("Now", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        await Save("Past", new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        var cut = Open("routines");

        var rows = cut.FindAll("[data-testid=routine-row]").Select(r => r.TextContent.Trim()).ToList();
        Assert.Equal(4, rows.Count);
        Assert.Contains(rows, r => r.Contains("Draft") && r.Contains("Not scheduled"));
        Assert.Contains(rows, r => r.Contains("Next") && r.Contains("Starts 1 Jan 2027"));
        Assert.Contains(rows, r => r.Contains("Now") && r.Contains("Active"));
        Assert.Contains(rows, r => r.Contains("Past") && r.Contains("Ended 30 Nov 2026"));
        Assert.Equal("library/routines/new", cut.Find("[data-testid=new-routine]").GetAttribute("href"));
    }

    [Fact]
    public async Task RoutineRow_LinksToOverview()
    {
        var routine = await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "PPL", Days = [null] });

        var cut = Open("routines");

        Assert.Equal($"routine/{routine.Id}?from=library", cut.Find("[data-testid=routine-row]").GetAttribute("href"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nonsense")]
    public async Task NoRememberedTab_ShowsOnlyRoutines(string? stored)
    {
        await SaveEverything();
        if (stored is not null) Stored(stored);

        var cut = Open();

        Assert.Equal(["Routines", "Plans", "Exercises"], cut.FindAll("[aria-pressed]").Select(b => b.TextContent));
        Assert.Equal("Routines", Selected(cut));
        cut.Find("[data-testid=new-routine]");
        Assert.NotEmpty(cut.FindAll("[data-testid=routine-row]"));
        Assert.Empty(cut.FindAll("[data-testid=new-plan], [data-testid=plan-row], [data-testid=archived-plans], [data-testid=family-row], a[href='library/families/new']"));
    }

    [Fact]
    public async Task TappingTabs_ShowsOnlyThatList_AndRemembersIt()
    {
        await SaveEverything();
        var cut = Open();

        cut.Find("[data-testid=section-plans]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Plans", Selected(cut)));
        cut.Find("[data-testid=new-plan]");
        cut.Find("[data-testid=archived-plans]");
        Assert.Empty(cut.FindAll("[data-testid=new-routine], [data-testid=routine-row], [data-testid=family-row]"));
        Assert.EndsWith("library?tab=plans", Nav.Uri);
        Assert.Equal([Key, "plans"], JSInterop.Invocations["localStorage.setItem"].Last().Arguments);

        cut.Find("[data-testid=section-exercises]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Exercises", Selected(cut)));
        cut.Find("a[href='library/families/new']");
        Assert.NotEmpty(cut.FindAll("[data-testid=family-row]"));
        Assert.Empty(cut.FindAll("[data-testid=new-routine], [data-testid=new-plan], [data-testid=plan-row], [data-testid=routine-row]"));
        // Tapping does not slide, and each switch replaces the history entry (back leaves Library).
        Assert.DoesNotContain("animate-slide", cut.Markup);
        var entry = Assert.Single(((BunitNavigationManager)Nav).History);
        Assert.True(entry.Options.ReplaceHistoryEntry);
    }

    [Fact]
    public void Swipe_MovesBetweenTabs_WithSlide()
    {
        var cut = Open();

        Swipe(cut, -100);
        cut.WaitForAssertion(() => Assert.Equal("Plans", Selected(cut)));
        Assert.Contains("No plans yet.", cut.Find(".animate-slide-from-right").TextContent);
        cut.Find("[data-testid=new-plan]");

        Swipe(cut, 100);
        cut.WaitForAssertion(() => Assert.Equal("Routines", Selected(cut)));
        Assert.Contains("My Routines", cut.Find(".animate-slide-from-left").TextContent);
        cut.Find("[data-testid=new-routine]");
    }

    [Theory]
    [InlineData("routines", "Routines", 100, 0)]
    [InlineData("exercises", "Exercises", -100, 0)]
    [InlineData("plans", "Plans", -49, 0)]
    [InlineData("plans", "Plans", -100, 150)]
    public void Swipe_PastEnd_TooShort_OrVertical_KeepsTab(string tab, string expected, double dx, double dy)
    {
        var cut = Open(tab);

        Swipe(cut, dx, dy);

        Assert.Equal(expected, Selected(cut));
        Assert.EndsWith($"library?tab={tab}", Nav.Uri);
    }

    [Fact]
    public void RememberedTab_IsSelected()
    {
        Stored("exercises");

        Assert.Equal("Exercises", Selected(Open()));
    }

    [Theory]
    [InlineData("exercises", "plans", "Plans")]
    [InlineData("plans", "routines", "Routines")]
    public void TabInAddress_WinsOverRememberedTab(string stored, string tab, string expected)
    {
        Stored(stored);

        Assert.Equal(expected, Selected(Open(tab)));
    }

    [Fact]
    public void BlockedStorage_ShowsRoutines_AndTabsStillSwitch()
    {
        JSInterop.Setup<string?>("localStorage.getItem", Key).SetException(new JSException("blocked"));
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("blocked"));
        var cut = Open();
        Assert.Equal("Routines", Selected(cut));

        cut.Find("[data-testid=section-plans]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Plans", Selected(cut)));
    }

    private static readonly DateOnly Christmas = new(2026, 12, 25);

    /// <summary>"PPL" with the days Push, Pull, Rest, Legs; today is 25 Dec 2026.</summary>
    private async Task<(Routine Routine, WorkoutPlan Pull)> SavePpl(DateOnly? start)
    {
        Time.SetUtcNow(new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero));
        Task<WorkoutPlan> Plan(string name) =>
            Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = name, ExerciseIds = [ExerciseId("Barbell Bench Press")] });
        var push = await Plan("Push");
        var pull = await Plan("Pull");
        var legs = await Plan("Legs");
        var routine = await Routines.SaveAsync(new Routine
        {
            Id = Guid.NewGuid(), Name = "PPL", StartDate = start, Days = [push.Id, pull.Id, null, legs.Id],
        });
        return (routine, pull);
    }

    private static string CardText(IRenderedComponent<Library> cut, string part) =>
        cut.Find($"[data-testid=current-routine-{part}]").TextContent.Trim();

    [Fact]
    public void Tabs_ShareTheTitleRow_AndKeepTapHeight()
    {
        var cut = Open();

        var tabs = cut.Find("[data-testid=section-tabs]");
        Assert.Equal("Library", tabs.ParentElement!.QuerySelector("h1")!.TextContent);
        Assert.Contains("flex", tabs.ParentElement.ClassList);
        Assert.Contains("text-xs", tabs.ClassList);
        Assert.All(tabs.QuerySelectorAll("button"), b => Assert.Contains("min-h-11", b.ClassList));
    }

    [Theory]
    [InlineData("routines", "Routines")]
    [InlineData("plans", "Plans")]
    [InlineData("exercises", "Exercises")]
    public void Tabs_AreSmall_RightAligned_WithFullTouchArea(string tab, string selected)
    {
        var tabs = Open(tab).Find("[data-testid=section-tabs]");

        Assert.Contains("h-8", tabs.ClassList);
        Assert.Contains("ml-auto", tabs.ClassList);
        Assert.DoesNotContain("flex-1", tabs.ClassList);
        Assert.All(tabs.QuerySelectorAll("button"), b =>
        {
            Assert.Contains("min-h-11", b.ClassList);
            Assert.Contains("min-w-11", b.ClassList);
            Assert.Contains("h-7", b.QuerySelector("span")!.ClassList);
        });
        var pill = tabs.QuerySelector("[aria-pressed=true] span")!;
        Assert.Equal(selected, pill.TextContent);
        Assert.Contains("bg-stone-800", pill.ClassList);
        Assert.Contains("text-stone-100", pill.ClassList);
        Assert.All(tabs.QuerySelectorAll("[aria-pressed=false] span"), s => Assert.Contains("text-stone-400", s.ClassList));
    }

    [Theory]
    [InlineData("routines", "New routine", "library/routines/new")]
    [InlineData("plans", "New plan", "library/plans/new")]
    [InlineData("exercises", "New exercise", "library/families/new")]
    public async Task EachTab_HasOneFloatingAddButton(string tab, string label, string href)
    {
        await SaveEverything();

        var cut = Open(tab);

        var add = Assert.Single(cut.FindAll($"a[href$='/new']"));
        Assert.Equal(href, add.GetAttribute("href"));
        Assert.Equal(label, add.GetAttribute("aria-label"));
        Assert.All(["fixed", "right-4", "size-14", "rounded-full", "bg-accent-400", "text-stone-950", "z-30"],
            c => Assert.Contains(c, add.ClassList));
        Assert.DoesNotContain("+ New", cut.Markup);
        // Not inside the sliding wrapper: the button's parent is the page itself.
        Assert.Equal("swipe-area", add.ParentElement!.GetAttribute("data-testid"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MyRoutinesHeading_AboveList_OrEmptyMessage(bool saved)
    {
        if (saved) await SavePpl(new DateOnly(2026, 12, 24));

        var cut = Open("routines");

        Assert.Equal("My Routines", cut.Find("h2").TextContent);
        var heading = cut.Markup.IndexOf("My Routines", StringComparison.Ordinal);
        var below = cut.Markup.IndexOf(saved ? "data-testid=\"routine-row\"" : "No routines yet.", StringComparison.Ordinal);
        Assert.True(heading < below);
        if (saved) Assert.True(cut.Markup.IndexOf("current-routine", StringComparison.Ordinal) < heading);
    }

    [Theory]
    [InlineData(24, "Active · Day 2 of 4", "Pull")]
    [InlineData(23, "Active · Day 3 of 4", "Rest day")]
    [InlineData(21, "Active · Day 1 of 4", "Push")]
    public async Task CurrentRoutineCard_ShowsDayAndTodaysEntry(int startDay, string status, string entry)
    {
        var (routine, _) = await SavePpl(new DateOnly(2026, 12, startDay));

        var cut = Open("routines");

        Assert.Equal("PPL", CardText(cut, "name"));
        Assert.Equal(status, CardText(cut, "status"));
        Assert.Equal(entry, CardText(cut, "today"));
        var card = cut.Find("[data-testid=current-routine]");
        Assert.Equal($"routine/{routine.Id}?from=library", card.GetAttribute("href"));
        Assert.Empty(card.QuerySelectorAll("button, a"));
        Assert.True(cut.Markup.IndexOf("current-routine", StringComparison.Ordinal) < cut.Markup.IndexOf("My Routines", StringComparison.Ordinal));
        var row = cut.Find("[data-testid=routine-row]");
        Assert.Contains("PPL", row.TextContent);
        Assert.Contains("Active", row.TextContent);
    }

    [Fact]
    public async Task CurrentRoutineCard_SkippedToday()
    {
        var (routine, _) = await SavePpl(new DateOnly(2026, 12, 24));
        await Routines.SkipAsync(routine.Id, Christmas);

        Assert.Equal("Skipped", CardText(Open("routines"), "today"));
    }

    [Fact]
    public async Task CurrentRoutineCard_DeletedPlan()
    {
        var (_, pull) = await SavePpl(new DateOnly(2026, 12, 24));
        await Plans.DeleteAsync(pull.Id);

        Assert.Equal("Plan removed", CardText(Open("routines"), "today"));
    }

    [Fact]
    public async Task CurrentRoutineCard_NoneActive_ShowsNextUpcoming()
    {
        using var _ = new Repwise.Tests.Support.CultureScope("en-GB");
        await SavePpl(new DateOnly(2027, 2, 1));
        await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "Next", StartDate = new DateOnly(2027, 1, 5), EndDate = new DateOnly(2027, 1, 31), Days = [null] });

        var cut = Open("routines");

        Assert.Equal("Next", CardText(cut, "name"));
        Assert.Equal("Starts 5 Jan 2027", CardText(cut, "status"));
        Assert.Empty(cut.FindAll("[data-testid=current-routine-today]"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CurrentRoutineCard_NotShown_ForUnscheduledEndedOrNoRoutines(bool saved)
    {
        if (saved)
        {
            await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "Draft", Days = [null] });
            await Routines.SaveAsync(new Routine
            {
                Id = Guid.NewGuid(), Name = "Past", StartDate = new DateOnly(2026, 11, 1), EndDate = new DateOnly(2026, 11, 30), Days = [null],
            });
        }

        var cut = Open("routines");

        Assert.Empty(cut.FindAll("[data-testid=current-routine]"));
        Assert.Equal(saved ? 2 : 0, cut.FindAll("[data-testid=routine-row]").Count);
        Assert.Equal(!saved, cut.Markup.Contains("No routines yet."));
    }

    [Theory]
    [InlineData("plans")]
    [InlineData("exercises")]
    public async Task CurrentRoutineCard_OnlyOnRoutinesTab(string tab)
    {
        await SavePpl(new DateOnly(2026, 12, 24));

        Assert.Empty(Open(tab).FindAll("[data-testid=current-routine]"));
    }
}
