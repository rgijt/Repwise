using Bunit;
using Repwise.Tests.Support;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>A typed weight is saved and shown as typed, up to two decimals.</summary>
public class DecimalWeightTests : AppTestContext
{
    private const string Bench = "Barbell Bench Press";

    private static IRenderedComponent<WorkoutPage> StartAndAdd(IRenderedComponent<WorkoutPage> cut)
    {
        cut.Find("[data-testid=start-workout]").Click();
        if (cut.FindAll("[data-testid=add-exercise]").Count == 0) cut.Find("[data-testid=exercise-list-button]").Click();
        cut.Find("[data-testid=add-exercise]").Click();
        cut.Find("[data-testid=picker-search]").Input(Bench);
        cut.FindAll("[data-testid=picker-item]").First(e => e.TextContent.Trim() == Bench).Click();
        return cut;
    }

    private static void LogSet(IRenderedComponent<WorkoutPage> cut, string weight)
    {
        cut.Find("[data-testid=weight-input]").Input(weight);
        cut.Find("[data-testid=log-set]").Click();
    }

    private async Task<List<decimal>> SavedWeights()
    {
        var active = await Workouts.GetActiveAsync();
        return (await Workouts.GetSetsAsync(active!.Id)).OrderBy(s => s.Order).Select(s => s.WeightKg).ToList();
    }

    [Theory]
    [InlineData("91,2", 91.2, "91,2")]
    [InlineData("91.2", 91.2, "91,2")]
    [InlineData("34,25", 34.25, "34,25")]
    [InlineData("50,0", 50, "50")]
    [InlineData("91,234", 91.23, "91,23")]
    [InlineData("91,235", 91.24, "91,24")]
    [InlineData("1000,001", 1000, "1000")]
    public async Task LoggedWeight_IsSaved_Shown_AndPrefilled(string typed, double saved, string shown)
    {
        using var _ = new CultureScope("nl-NL");
        var cut = StartAndAdd(Render<WorkoutPage>());

        LogSet(cut, typed);

        Assert.Equal((decimal)saved, Assert.Single(await SavedWeights()));
        Assert.Contains($"{shown} kg × 8", cut.Find("[data-testid=logged-set]").TextContent);
        Assert.Equal(shown, cut.Find("[data-testid=weight-input]").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-testid=input-error]"));

        // Opening the page again reads the set back from the store.
        var reopened = Render<WorkoutPage>();
        Assert.Contains($"{shown} kg × 8", reopened.Find("[data-testid=logged-set]").TextContent);
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("1000,1")]
    public async Task InvalidWeight_ShowsError_AndSavesNothing(string typed)
    {
        var cut = StartAndAdd(Render<WorkoutPage>());

        LogSet(cut, typed);

        Assert.StartsWith("Enter a weight in kg", cut.Find("[data-testid=input-error]").TextContent.Trim());
        Assert.Empty(await SavedWeights());
    }

    [Fact]
    public async Task EditingPastWorkout_SavesTypedWeight_AndRepsOnlyEditKeepsIt()
    {
        using var _ = new CultureScope("nl-NL");
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-2));
        await Workouts.AddSetAsync(past.Id, ExerciseId(Bench), 80, 8, false);
        var cut = Render<WorkoutDetail>(p => p.Add(x => x.Id, past.Id));

        cut.Find("[data-testid=set-menu]").Click();
        cut.Find("[data-testid=set-update]").Click();
        cut.Find("[data-testid=weight-input]").Input("23,7");
        cut.Find("[data-testid=log-set]").Click();

        Assert.Equal(23.7m, Assert.Single(await Workouts.GetSetsAsync(past.Id)).WeightKg);
        Assert.Contains("23,7 kg × 8", cut.Find("[data-testid=logged-set]").TextContent);

        cut.Find("[data-testid=set-menu]").Click();
        cut.Find("[data-testid=set-update]").Click();
        Assert.Equal("23,7", cut.Find("[data-testid=weight-input]").GetAttribute("value"));
        cut.Find("[data-testid=reps-plus]").Click();
        cut.Find("[data-testid=log-set]").Click();

        var set = Assert.Single(await Workouts.GetSetsAsync(past.Id));
        Assert.Equal((23.7m, 9), (set.WeightKg, set.Reps));
    }

    [Fact]
    public async Task EveryPlaceShowingTheWeight_ShowsItAsTyped()
    {
        using var _ = new CultureScope("nl-NL");
        var bench = ExerciseId(Bench);
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-2));
        await Workouts.AddSetAsync(past.Id, bench, 91.2m, 8, false);

        var card = StartAndAdd(Render<WorkoutPage>());
        Assert.Contains("91,2 kg × 8", card.Find("[data-testid=recent-set]").TextContent);
        Assert.Equal("91,2", card.Find("[data-testid=weight-input]").GetAttribute("value"));

        var log = Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, bench));
        Assert.Contains("91,2 kg × 8", log.Find("[data-testid=log-set]").TextContent);

        var detail = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, bench));
        Assert.Contains("91,2 kg × 8", detail.Find("[data-testid=session-row]").TextContent);
        Assert.Contains("91,2×8", detail.Find("[data-testid=session-row]").TextContent);
        Assert.Contains("91,2 kg × 8", detail.Find("[data-testid=stat-last-set]").TextContent);
        Assert.Contains("91,2 kg × 8", detail.Find("[data-testid=stat-pr]").TextContent);
    }
}
