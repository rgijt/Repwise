using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Repwise.Core.Domain;
using Repwise.Web.Components;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>The rest circle beside the workout timer.</summary>
public class RestCircleTests : AppTestContext
{
    private const string Press = "Machine Incline Chest Press";

    private async Task<Workout> Start(params string[] exercises) => await Workouts.StartAsync(await Plans.SaveAsync(new WorkoutPlan
    {
        Id = Guid.NewGuid(),
        Name = "Plan",
        ExerciseIds = exercises.Select(ExerciseId).ToList(),
    }));

    private async Task SetRest(string exercise, int seconds)
    {
        var familyId = (await Exercises.GetAllAsync()).Single(e => e.Name == exercise).FamilyId!.Value;
        var family = (await Families.GetAsync(familyId))!;
        await Families.SaveAsync(family with { RestSeconds = seconds }, await Families.GetVariationsAsync(familyId));
    }

    private static void LogSet(IRenderedComponent<WorkoutPage> cut, bool warmUp = false)
    {
        cut.Find("[data-testid=weight-input]").Input("40");
        cut.Find("[data-testid=reps-input]").Input("8");
        if (warmUp) cut.Find("[data-testid=warmup-toggle]").Click();
        cut.Find("[data-testid=log-set]").Click();
    }

    private static void SwipeToNext(IRenderedComponent<WorkoutPage> cut)
    {
        cut.Find("[data-testid=focus-stage]").TouchStart(new TouchEventArgs { Touches = [new TouchPoint { ClientX = 300, ClientY = 300 }] });
        cut.Find("[data-testid=focus-stage]").TouchEnd(new TouchEventArgs { ChangedTouches = [new TouchPoint { ClientX = 100, ClientY = 300 }] });
    }

    private static void Tap(IRenderedComponent<WorkoutPage> cut) => cut.Find("[data-testid=rest-circle]").Click();

    private static string Tooltip(IRenderedComponent<WorkoutPage> cut) => cut.Find("[data-testid=rest-tooltip]").TextContent.Trim();

    private static string Ring(IRenderedComponent<WorkoutPage> cut) =>
        cut.Find("[data-testid=rest-ring]").GetAttribute("stroke-dasharray")!;

    [Fact]
    public async Task NoLoggedSets_NoCircle()
    {
        await Start(Press);

        var cut = Render<WorkoutPage>();

        Assert.Empty(cut.FindAll("[data-testid=rest-circle]"));
    }

    [Fact]
    public async Task FillsAndCountsDown_ThenStaysDoneUntilTheNextSet()
    {
        await Start(Press);
        var cut = Render<WorkoutPage>();
        LogSet(cut);

        Time.Advance(TimeSpan.FromSeconds(45));
        Tap(cut);
        cut.WaitForAssertion(() => Assert.Equal("1:15 left", Tooltip(cut)));
        Assert.Equal("37.5 100", Ring(cut));

        Time.Advance(TimeSpan.FromSeconds(75));
        cut.WaitForAssertion(() => Assert.Equal("Rest done", Tooltip(cut)));
        Assert.Equal("100 100", Ring(cut));

        Time.Advance(TimeSpan.FromMinutes(5));
        cut.WaitForAssertion(() => Assert.Equal("Rest done", Tooltip(cut)));

        LogSet(cut);
        cut.WaitForAssertion(() => Assert.Equal("2:00 left", Tooltip(cut)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnySet_RestartsWithThatExercisesRest(bool warmUp)
    {
        await SetRest("Dumbbell Fly", 180);
        var workout = await Start(Press, "Dumbbell Fly");
        var cut = Render<WorkoutPage>();
        LogSet(cut);
        Time.Advance(TimeSpan.FromSeconds(100));
        SwipeToNext(cut);

        LogSet(cut, warmUp);
        Tap(cut);

        Assert.Equal("3:00 left", Tooltip(cut));
        Assert.Equal(warmUp, (await Workouts.GetSetsAsync(workout.Id))[^1].IsWarmup);
    }

    [Theory]
    [InlineData("Barbell Bench Press")]
    [InlineData("Dumbbell Bench Press")]
    public async Task Variations_ShareTheRestTime(string variation)
    {
        await SetRest("Barbell Bench Press", 90);
        await Start(variation);
        var cut = Render<WorkoutPage>();

        LogSet(cut);
        Tap(cut);

        Assert.Equal("1:30 left", Tooltip(cut));
    }

    [Fact]
    public async Task OtherExerciseShown_KeepsCountingForTheLastSet()
    {
        await SetRest("Dumbbell Fly", 300);
        await Start(Press, "Dumbbell Fly");
        var cut = Render<WorkoutPage>();
        LogSet(cut);

        SwipeToNext(cut);
        Assert.Contains("Dumbbell Fly", cut.Find("[data-testid=exercise-card]").TextContent);
        Tap(cut);

        Assert.Equal("2:00 left", Tooltip(cut));
    }

    [Fact]
    public async Task Reopened_CountsFromTheStoredTime()
    {
        var workout = await Start(Press);
        await Workouts.AddSetAsync(workout.Id, ExerciseId(Press), 40, 8, false);
        Time.Advance(TimeSpan.FromSeconds(60));

        var cut = Render<WorkoutPage>();
        Tap(cut);

        Assert.Equal("1:00 left", Tooltip(cut));
    }

    [Fact]
    public async Task DeletingTheNewestSet_CountsFromTheOlderOne()
    {
        await Start(Press);
        var cut = Render<WorkoutPage>();
        LogSet(cut);
        Time.Advance(TimeSpan.FromSeconds(50));
        LogSet(cut);

        cut.FindAll("[data-testid=set-menu]").Last().Click();
        cut.Find("[data-testid=set-remove]").Click();
        Tap(cut);

        cut.WaitForAssertion(() => Assert.Equal("1:10 left", Tooltip(cut)));
    }

    [Fact]
    public async Task TappedTooltip_ClosesOnSecondTapOrPressElsewhere()
    {
        var cut = Render<RestCircle>(p => p.Add(x => x.LoggedAt, Time.GetUtcNow()).Add(x => x.RestSeconds, 120));

        cut.Find("[data-testid=rest-circle]").Click();
        Assert.Single(cut.FindAll("[data-testid=rest-tooltip]"));
        cut.Find("[data-testid=rest-circle]").Click();
        Assert.Empty(cut.FindAll("[data-testid=rest-tooltip]"));

        cut.Find("[data-testid=rest-circle]").Click();
        await cut.Instance.CloseTooltip(); // what tap-outside.js calls
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=rest-tooltip]")));
    }

    [Fact]
    public void MouseHover_ShowsTheTooltip_TouchDoesNot()
    {
        var cut = Render<RestCircle>(p => p.Add(x => x.LoggedAt, Time.GetUtcNow()).Add(x => x.RestSeconds, 120));

        cut.Find("[data-testid=rest-circle]").PointerEnter(new PointerEventArgs { PointerType = "touch" });
        Assert.Empty(cut.FindAll("[data-testid=rest-tooltip]"));

        cut.Find("[data-testid=rest-circle]").PointerEnter(new PointerEventArgs { PointerType = "mouse" });
        Assert.Equal("2:00 left", cut.Find("[data-testid=rest-tooltip]").TextContent.Trim());

        cut.Find("[data-testid=rest-circle]").PointerLeave(new PointerEventArgs { PointerType = "mouse" });
        Assert.Empty(cut.FindAll("[data-testid=rest-tooltip]"));
    }
}
