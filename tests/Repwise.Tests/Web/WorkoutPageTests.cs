using Bunit;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class WorkoutPageTests : AppTestContext
{
    private IRenderedComponent<WorkoutPage> StartAndAdd(string exercise)
    {
        var cut = Render<WorkoutPage>();
        cut.Find("[data-testid=start-workout]").Click();
        AddExercise(cut, exercise);
        return cut;
    }

    private static void AddExercise(IRenderedComponent<WorkoutPage> cut, string exercise)
    {
        cut.Find("[data-testid=add-exercise]").Click();
        cut.Find("[data-testid=picker-search]").Input(exercise);
        cut.FindAll("[data-testid=picker-item]").First(e => e.TextContent.Trim() == exercise).Click();
    }

    private static void LogSet(IRenderedComponent<WorkoutPage> cut, string weight, string reps)
    {
        cut.Find("[data-testid=weight-input]").Input(weight);
        cut.Find("[data-testid=reps-input]").Input(reps);
        cut.Find("[data-testid=log-set]").Click();
    }

    [Fact]
    public async Task StartWorkout_ThenLogSet_PersistsSetImmediately()
    {
        var cut = StartAndAdd("Bench Press");

        LogSet(cut, "80", "8");

        var active = await Workouts.GetActiveAsync();
        var set = Assert.Single(await Workouts.GetSetsAsync(active!.Id));
        Assert.Equal((80m, 8, false), (set.WeightKg, set.Reps, set.IsWarmup));
        Assert.Equal(ExerciseId("Bench Press"), set.ExerciseId);
    }

    [Fact]
    public async Task WeightInput_IsTypedOnly()
    {
        var cut = StartAndAdd("Bench Press");

        Assert.Empty(cut.FindAll("[data-testid=weight-minus], [data-testid=weight-plus]"));
        Assert.Equal("decimal", cut.Find("[data-testid=weight-input]").GetAttribute("inputmode"));
        LogSet(cut, "82,5", "6");

        var active = await Workouts.GetActiveAsync();
        Assert.Equal(82.5m, Assert.Single(await Workouts.GetSetsAsync(active!.Id)).WeightKg);
    }

    [Fact]
    public async Task ReopeningPage_ResumesActiveWorkout()
    {
        var w = await Workouts.StartAsync();
        await Workouts.AddSetAsync(w.Id, ExerciseId("Bench Press"), 80, 8, false);

        var cut = Render<WorkoutPage>();

        var logged = Assert.Single(cut.FindAll("[data-testid=logged-set]"));
        Assert.Contains("80", logged.TextContent);
        Assert.Empty(cut.FindAll("[data-testid=start-workout]"));
    }

    [Fact]
    public async Task NewExercise_PrefillsFromLastSession()
    {
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(past.Id, ExerciseId("Bench Press"), 82.5m, 6, false);

        var cut = StartAndAdd("Bench Press");

        Assert.Equal("82.5", cut.Find("[data-testid=weight-input]").GetAttribute("value")!.Replace(',', '.'));
        Assert.Equal("6", cut.Find("[data-testid=reps-input]").GetAttribute("value"));
        Assert.Contains("82", cut.Markup.Split("last time")[1]);
    }

    [Fact]
    public void FinishWorkout_ShowsSummaryWithBodyPartSets()
    {
        var cut = StartAndAdd("Bench Press");
        LogSet(cut, "80", "8");
        LogSet(cut, "80", "8");
        LogSet(cut, "80", "7");

        cut.Find("[data-testid=finish-workout]").Click();

        var summary = cut.Find("[data-testid=summary]").TextContent;
        Assert.Contains("Chest", summary);
        Assert.Contains("3", summary);
    }

    [Fact]
    public async Task WarmupToggle_LogsWarmupSet()
    {
        var cut = StartAndAdd("Bench Press");
        cut.Find("[data-testid=warmup-toggle]").Click();
        LogSet(cut, "40", "10");

        var active = await Workouts.GetActiveAsync();
        Assert.True(Assert.Single(await Workouts.GetSetsAsync(active!.Id)).IsWarmup);
    }

    [Fact]
    public async Task InvalidWeight_DoesNotLogAndShowsError()
    {
        var cut = StartAndAdd("Bench Press");
        LogSet(cut, "abc", "8");

        var active = await Workouts.GetActiveAsync();
        Assert.Empty(await Workouts.GetSetsAsync(active!.Id));
        Assert.NotEmpty(cut.FindAll("[data-testid=input-error]"));
    }
}
