using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Metrics;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>Progression's time filter and swiping between its sections.</summary>
public class ProgressionFilterTests : AppTestContext
{
    // Today is Thu 24 Dec 2026; this week is Mon 21 – Sun 27 Dec.
    public ProgressionFilterTests() => Time.SetUtcNow(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private async Task<Guid> Workout(int month, int day, string? exercise = null)
    {
        var w = await Workouts.CreatePastAsync(new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero));
        if (exercise is not null) await Workouts.AddSetAsync(w.Id, ExerciseId(exercise), 80, 8, false);
        return w.Id;
    }

    private IRenderedComponent<Progression> Open(string tab)
    {
        Nav.NavigateTo($"progression?tab={tab}");
        return Render<Progression>();
    }

    private static void Choose(IRenderedComponent<Progression> cut, PeriodChoice choice) =>
        cut.Find("[data-testid=period]").Change(choice.ToString());

    private static string Chosen(IRenderedComponent<Progression> cut) =>
        cut.Find("[data-testid=period]").GetAttribute("value")!;

    private static string Selected(IRenderedComponent<Progression> cut) =>
        cut.Find("[aria-pressed=true]").TextContent;

    private static List<string> Rows(IRenderedComponent<Progression> cut) =>
        cut.FindAll("[data-testid=history-row]").Select(r => r.GetAttribute("href")!).ToList();

    private static List<string> Names(IRenderedComponent<Progression> cut) =>
        cut.FindAll("[data-testid=exercise-name]").Select(e => e.TextContent.Trim()).ToList();

    private static TouchEventArgs Down() => new() { Touches = [new TouchPoint { ClientX = 200, ClientY = 300 }] };

    private static TouchEventArgs Up(double dx, double dy) =>
        new() { ChangedTouches = [new TouchPoint { ClientX = 200 + dx, ClientY = 300 + dy }] };

    private static void Swipe(IRenderedComponent<Progression> cut, double dx, double dy = 0)
    {
        cut.Find("[data-testid=swipe-area]").TouchStart(Down());
        cut.Find("[data-testid=swipe-area]").TouchEnd(Up(dx, dy));
    }

    [Theory]
    [InlineData(100, "Workouts", "animate-slide-from-left")]
    [InlineData(-100, "Muscles", "animate-slide-from-right")]
    public void Swipe_SelectsTheNeighbour_SlidesAndRemembersIt(double dx, string section, string slide)
    {
        var cut = Open("exercises");

        Swipe(cut, dx, 10);

        cut.WaitForAssertion(() => Assert.Equal(section, Selected(cut)));
        var key = section == "Workouts" ? "history" : section.ToLowerInvariant();
        Assert.EndsWith($"progression?tab={key}", Nav.Uri);
        Assert.Equal(["repwise.progressionSection", key],
            JSInterop.Invocations["localStorage.setItem"].Last().Arguments);
        Assert.NotEmpty(cut.FindAll($".{slide}"));
    }

    [Theory]
    [InlineData("history", "Workouts", 100, 0)]
    [InlineData("muscles", "Muscles", -100, 0)]
    [InlineData("exercises", "Exercises", 49, 0)]
    [InlineData("exercises", "Exercises", -80, 120)]
    public void Swipe_AtAnEnd_TooShort_OrMostlyVertical_DoesNothing(string tab, string section, double dx, double dy)
    {
        var cut = Open(tab);

        Swipe(cut, dx, dy);

        Assert.Equal(section, Selected(cut));
        Assert.EndsWith($"progression?tab={tab}", Nav.Uri);
    }

    [Fact]
    public void Tap_DoesNotSlide()
    {
        var cut = Open("exercises");
        Swipe(cut, -100);

        cut.Find("[data-testid=section-history]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Workouts", Selected(cut)));
        Assert.Empty(cut.FindAll("[class*=animate-slide]"));
    }

    [Theory]
    [InlineData("history", "[data-testid=period]")]
    [InlineData("history", "[data-testid=custom-from]")]
    [InlineData("history", "[data-testid=custom-to]")]
    [InlineData("history", "[data-testid=past-date]")]
    [InlineData("exercises", "input[type=search]")]
    public void Swipe_StartingOnAField_IsIgnored(string tab, string field)
    {
        var cut = Open(tab);
        Choose(cut, PeriodChoice.Custom);
        if (tab == "history") cut.Find("[data-testid=add-past]").Click();

        // bUnit throws when a stopped touch reaches no handler; the browser just drops it.
        try { cut.Find(field).TouchStart(Down()); }
        catch (MissingEventHandlerException) { }
        cut.Find("[data-testid=swipe-area]").TouchEnd(Up(-100, 0));

        Assert.EndsWith($"progression?tab={tab}", Nav.Uri);
    }

    [Theory]
    [InlineData(PeriodChoice.ThisWeek, 12, 21, 12, 20)]
    [InlineData(PeriodChoice.LastWeek, 12, 20, 12, 21)]
    [InlineData(PeriodChoice.FourWeeks, 11, 27, 11, 26)]
    public async Task History_ShowsOnlyWorkoutsInThePeriod(PeriodChoice choice, int inMonth, int inDay, int outMonth, int outDay)
    {
        var inside = await Workout(inMonth, inDay);
        await Workout(outMonth, outDay);
        var cut = Open("history");

        Choose(cut, choice);

        Assert.Equal([$"history/{inside}"], Rows(cut));
    }

    [Fact]
    public async Task Custom_DefaultsToTheLast14Days_AndIncludesBothDates()
    {
        var first = await Workout(12, 1);
        var last = await Workout(12, 10);
        await Workout(12, 11);
        var cut = Open("history");
        Choose(cut, PeriodChoice.Custom);
        Assert.Equal("2026-12-11", cut.Find("[data-testid=custom-from]").GetAttribute("value"));
        Assert.Equal("2026-12-24", cut.Find("[data-testid=custom-to]").GetAttribute("value"));

        cut.Find("[data-testid=custom-from]").Change("2026-12-01");
        cut.Find("[data-testid=custom-to]").Change("2026-12-10");

        Assert.Equal([$"history/{last}", $"history/{first}"], Rows(cut));
    }

    [Fact]
    public async Task History_NoWorkoutInThePeriod_SaysSo()
    {
        await Workout(12, 1);
        var cut = Open("history");

        Choose(cut, PeriodChoice.ThisWeek);

        Assert.Empty(Rows(cut));
        Assert.Equal("No workouts in this period.", cut.Find("[data-testid=history-none]").TextContent);
    }

    [Fact]
    public async Task Exercises_UseOnlyTheSessionsInThePeriod()
    {
        await Workout(12, 10, "Barbell Bench Press");
        await Workout(12, 22, "Barbell Bench Press");
        await Workout(12, 10, "Barbell Squat");
        var cut = Open("exercises");

        Choose(cut, PeriodChoice.ThisWeek);

        var row = Assert.Single(cut.FindAll("[data-testid=exercise-row]"));
        Assert.Contains("Barbell Bench Press", row.TextContent);
        Assert.Contains(new DateTime(2026, 12, 22).ToString("d MMM"), row.TextContent);
        Assert.Contains("1 session", row.TextContent);
        Assert.DoesNotContain("1 sessions", row.TextContent);
    }

    [Fact]
    public async Task Exercises_OrderByTheLatestSessionInThePeriod()
    {
        await Workout(12, 14, "Barbell Squat");
        await Workout(12, 15, "Barbell Bench Press");
        await Workout(12, 22, "Barbell Squat");
        var cut = Open("exercises");
        Assert.Equal(["Barbell Squat", "Barbell Bench Press"], Names(cut).Take(2));

        Choose(cut, PeriodChoice.LastWeek);

        Assert.Equal(["Barbell Bench Press", "Barbell Squat"], Names(cut));
    }

    [Fact]
    public async Task Exercises_SearchAndMuscleFilter_ApplyWithinThePeriod()
    {
        await Workout(12, 22, "Barbell Bench Press");
        await Workout(12, 22, "Barbell Squat");
        await Workout(12, 10, "Barbell Deadlift");
        var cut = Open("exercises");
        Choose(cut, PeriodChoice.ThisWeek);

        cut.Find("input[type=search]").Input("barbell");
        Assert.Equal(["Barbell Bench Press", "Barbell Squat"], Names(cut));

        cut.Find("[data-testid=filter-toggle]").Click();
        cut.Find("[data-testid=filter-legs]").Change(true);
        Assert.Equal(["Barbell Squat"], Names(cut));

        cut.Find("input[type=search]").Input("deadlift");
        Assert.Empty(Names(cut));
        Assert.Equal("No exercises match.", cut.Find("[data-testid=exercises-none]").TextContent);
    }

    [Fact]
    public async Task Exercises_AllTime_ShowsEveryExercise()
    {
        var count = (await Exercises.GetAllAsync()).Count;
        var cut = Open("exercises");
        Choose(cut, PeriodChoice.ThisWeek);

        Choose(cut, PeriodChoice.AllTime);

        Assert.Equal(count, Names(cut).Count);
    }

    [Fact]
    public async Task Choice_StaysAcrossSections_ByTapAndSwipe()
    {
        var inside = await Workout(12, 22, "Barbell Bench Press");
        await Workout(12, 10, "Barbell Squat");
        var cut = Open("history");
        Choose(cut, PeriodChoice.ThisWeek);

        cut.Find("[data-testid=section-exercises]").Click();
        cut.WaitForAssertion(() => Assert.Equal(["Barbell Bench Press"], Names(cut)));
        Swipe(cut, -100);
        cut.WaitForAssertion(() => Assert.Contains("this week", cut.Find("[data-testid=untrained]").TextContent));
        Assert.Single(cut.FindAll("[data-testid=muscle-exercise]"));
        Swipe(cut, 100);
        Swipe(cut, 100);

        cut.WaitForAssertion(() => Assert.Equal([$"history/{inside}"], Rows(cut)));
        Assert.Equal("ThisWeek", Chosen(cut));
    }

    [Fact]
    public async Task Choice_IsForgottenOnLeaving_AndDoesNotApplyToTheHistoryPage()
    {
        await Workout(12, 1);
        var cut = Open("history");
        Choose(cut, PeriodChoice.ThisWeek);

        Assert.Single(Render<History>().FindAll("[data-testid=history-row]"));
        Assert.Equal("AllTime", Chosen(Open("history")));
    }
}
