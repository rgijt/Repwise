using Bunit;
using Repwise.Core.Storage;
using Repwise.Web.Components;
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
        if (cut.FindAll("[data-testid=add-exercise]").Count == 0) cut.Find("[data-testid=exercise-list-button]").Click();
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
        var cut = StartAndAdd("Barbell Bench Press");

        LogSet(cut, "80", "8");

        var active = await Workouts.GetActiveAsync();
        var set = Assert.Single(await Workouts.GetSetsAsync(active!.Id));
        Assert.Equal((80m, 8, false), (set.WeightKg, set.Reps, set.IsWarmup));
        Assert.Equal(ExerciseId("Barbell Bench Press"), set.ExerciseId);
    }

    [Fact]
    public async Task WeightInput_IsTypedOnly()
    {
        var cut = StartAndAdd("Barbell Bench Press");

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
        await Workouts.AddSetAsync(w.Id, ExerciseId("Barbell Bench Press"), 80, 8, false);

        var cut = Render<WorkoutPage>();

        var logged = Assert.Single(cut.FindAll("[data-testid=logged-set]"));
        Assert.Contains("80", logged.TextContent);
        Assert.Empty(cut.FindAll("[data-testid=start-workout]"));
    }

    [Fact]
    public async Task NewExercise_PrefillsFromLastSession()
    {
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(past.Id, ExerciseId("Barbell Bench Press"), 82.5m, 6, false);

        var cut = StartAndAdd("Barbell Bench Press");

        Assert.Equal("82.5", cut.Find("[data-testid=weight-input]").GetAttribute("value")!.Replace(',', '.'));
        Assert.Equal("6", cut.Find("[data-testid=reps-input]").GetAttribute("value"));
        Assert.Contains("82", cut.Find("[data-testid=recent-set]").TextContent);
    }

    [Fact]
    public void FinishWorkout_ShowsSummaryWithBodyPartSets()
    {
        var cut = StartAndAdd("Barbell Bench Press");
        LogSet(cut, "80", "8");
        LogSet(cut, "80", "8");
        LogSet(cut, "80", "7");

        cut.Find("[data-testid=finish-workout]").Click();

        var summary = cut.Find("[data-testid=summary]").TextContent;
        Assert.Contains("Chest", summary);
        Assert.Contains("3", summary);
    }

    [Fact]
    public async Task DoubleTapStart_StartsOneWorkout_WithoutError()
    {
        var cut = Render<WorkoutPage>();
        Store.Hold();

        cut.Find("[data-testid=start-workout]").Click();
        cut.Find("[data-testid=start-workout]").Click();
        Store.Release();

        cut.WaitForElement("[data-testid=add-exercise]");
        Assert.Single(await Workouts.GetAllAsync());
    }

    [Fact]
    public async Task DoubleTapLogSet_SavesOneSet()
    {
        var cut = StartAndAdd("Barbell Bench Press");
        cut.Find("[data-testid=weight-input]").Input("80");
        cut.Find("[data-testid=reps-input]").Input("8");
        Store.Hold();

        cut.Find("[data-testid=log-set]").Click();
        cut.Find("[data-testid=log-set]").Click();
        Store.Release();

        cut.WaitForState(() => cut.FindAll("[data-testid=logged-set]").Count > 0);
        var active = await Workouts.GetActiveAsync();
        Assert.Single(await Workouts.GetSetsAsync(active!.Id));
    }

    [Fact]
    public void FirstSessionOfExercise_BadgesOnlyASetThatBeatsTheFirst()
    {
        var cut = StartAndAdd("Barbell Bench Press");
        LogSet(cut, "60", "8");
        Assert.Empty(cut.FindAll("[data-testid=pr-badge]"));
        LogSet(cut, "65", "8");

        Assert.Equal(["65 kg × 8"], PrSets(cut));
    }

    [Fact]
    public async Task BeatingAnEarlierWorkout_ShowsPrBadge_AndSummaryAgrees()
    {
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(past.Id, ExerciseId("Barbell Bench Press"), 80, 8, false);
        var cut = StartAndAdd("Barbell Bench Press");

        LogSet(cut, "85", "8");

        Assert.Single(cut.FindAll("[data-testid=pr-badge]"));
        cut.Find("[data-testid=finish-workout]").Click();
        Assert.Contains("Barbell Bench Press", cut.Find("[data-testid=summary]").TextContent);
    }

    /// <summary>The weight and reps text of each set that has a PR label.</summary>
    private static List<string> PrSets<T>(IRenderedComponent<T> cut) where T : Microsoft.AspNetCore.Components.IComponent =>
        cut.FindAll("[data-testid=logged-set]")
            .Where(e => e.QuerySelector("[data-testid=pr-badge]") is not null)
            .Select(e => e.QuerySelector("span.tabular-nums")!.TextContent.Trim())
            .ToList();

    private async Task<Guid> LogPast(int daysAgo, decimal kg, int reps)
    {
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-daysAgo));
        await Workouts.AddSetAsync(past.Id, ExerciseId("Barbell Bench Press"), kg, reps, false);
        return past.Id;
    }

    [Fact]
    public async Task PrBadge_MovesToTheNewestRecord_AndReturnsWhenItIsRemoved()
    {
        await LogPast(3, 23, 6);
        var cut = StartAndAdd("Barbell Bench Press");

        LogSet(cut, "26", "6");
        Assert.Equal(["26 kg × 6"], PrSets(cut));
        LogSet(cut, "26", "8");
        Assert.Equal(["26 kg × 8"], PrSets(cut));

        cut.FindAll("[data-testid=set-menu]")[^1].Click();
        cut.Find("[data-testid=set-remove]").Click();

        Assert.Equal(["26 kg × 6"], PrSets(cut));
    }

    [Fact]
    public async Task HeavierSetWithLowerScore_HasNoPrBadge()
    {
        await LogPast(3, 28, 8);
        var cut = StartAndAdd("Barbell Bench Press");

        LogSet(cut, "29", "6");

        Assert.Empty(cut.FindAll("[data-testid=pr-badge]"));
    }

    [Fact]
    public async Task IssueExample_EachWorkoutShowsTheBadgeItEarned()
    {
        // Oldest first; the dates only need to keep the issue's order.
        var history = new (decimal Kg, int Reps, bool Pr)[]
        {
            (23, 6, false), (26, 6, true), (11, 8, false), (26, 8, true),
            (26, 6, false), (26, 8, false), (28, 8, true), (32, 8, true),
        };
        var ids = new List<Guid>();
        for (var i = 0; i < history.Length; i++)
            ids.Add(await LogPast(history.Length - i, history[i].Kg, history[i].Reps));

        var badges = ids.Select(id => Render<WorkoutEditor>(p => p.Add(x => x.WorkoutId, id))
            .FindAll("[data-testid=pr-badge]").Count);

        Assert.Equal(history.Select(h => h.Pr ? 1 : 0), badges);
    }

    [Fact]
    public void LoggingASet_ReadsAllSetsAtMostTwice()
    {
        // One read to assign the set's Order, one to refresh the cards. Every extra full read
        // makes "Log set" slower as history grows.
        var cut = StartAndAdd("Barbell Bench Press");
        cut.Find("[data-testid=weight-input]").Input("80");
        cut.Find("[data-testid=reps-input]").Input("8");
        Store.Reads.Clear();

        cut.Find("[data-testid=log-set]").Click();

        Assert.True(Store.Reads.GetValueOrDefault(StoreNames.Sets) <= 2, $"sets read {Store.Reads.GetValueOrDefault(StoreNames.Sets)} times");
    }

    [Fact]
    public async Task WarmupToggle_LogsWarmupSet()
    {
        var cut = StartAndAdd("Barbell Bench Press");
        cut.Find("[data-testid=warmup-toggle]").Click();
        LogSet(cut, "40", "10");

        var active = await Workouts.GetActiveAsync();
        Assert.True(Assert.Single(await Workouts.GetSetsAsync(active!.Id)).IsWarmup);
    }

    [Fact]
    public async Task InvalidWeight_DoesNotLogAndShowsError()
    {
        var cut = StartAndAdd("Barbell Bench Press");
        LogSet(cut, "abc", "8");

        var active = await Workouts.GetActiveAsync();
        Assert.Empty(await Workouts.GetSetsAsync(active!.Id));
        Assert.NotEmpty(cut.FindAll("[data-testid=input-error]"));
    }
}
