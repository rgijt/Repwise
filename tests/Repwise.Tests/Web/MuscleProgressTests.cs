using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Metrics;
using Repwise.Tests.Support;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class MuscleProgressTests : AppTestContext
{
    // Time is Fri 2026-12-18 17:00 UTC; this week is Mon 14 – Sun 20 Dec.
    private async Task Log(int daysAgo, string exercise, int sets, decimal kg = 80, int reps = 8, bool warmup = false)
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-daysAgo));
        if (warmup) await Workouts.AddSetAsync(w.Id, ExerciseId(exercise), 20, 10, true);
        for (var i = 0; i < sets; i++) await Workouts.AddSetAsync(w.Id, ExerciseId(exercise), kg, reps, false);
    }

    private static AngleSharp.Dom.IElement Card(IRenderedComponent<Progression> cut, string bodyPart) =>
        cut.FindAll("[data-testid=bodypart-card]").Single(c => c.QuerySelector("button")!.TextContent.Contains(bodyPart));

    private static List<string> Strengths(IRenderedComponent<Progression> cut, string bodyPart) =>
        Card(cut, bodyPart).QuerySelectorAll("[data-testid=muscle-strength]").Select(e => e.TextContent.Trim()).ToList();

    private IRenderedComponent<Progression> Open()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("progression?tab=muscles");
        return Render<Progression>();
    }

    private static void Choose(IRenderedComponent<Progression> cut, PeriodChoice choice) =>
        cut.Find("[data-testid=period]").Change(choice.ToString());

    [Fact]
    public void Periods_AreOfferedInOneDropdown_WithAllTimeSelected_AndSixGroups()
    {
        var cut = Open();

        var dropdown = Assert.Single(cut.FindAll("[data-testid=period]"));
        Assert.Equal(["All time", "This week", "Last week", "Past 4 weeks", "Custom"],
            dropdown.QuerySelectorAll("option").Select(o => o.TextContent));
        Assert.Equal("AllTime", dropdown.GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-testid^=period-]"));
        Assert.Equal(6, cut.FindAll("[data-testid=bodypart-card]").Count);
        Assert.Contains("Not trained yet:", cut.Find("[data-testid=untrained]").TextContent);
    }

    [Fact]
    public async Task BenchPress_CountsSets_AndIsListedUnderChestOnly()
    {
        await Log(1, "Barbell Bench Press", 3, warmup: true);

        var cut = Open();

        Assert.Contains("3 sets", Card(cut, "Chest").TextContent);
        Assert.Contains($"{1.5m:0.#} sets", Card(cut, "Arms").TextContent);
        Assert.Contains($"{1.5m:0.#} sets", Card(cut, "Shoulders").TextContent);
        var row = Assert.Single(cut.FindAll("[data-testid=muscle-exercise]"));
        Assert.Contains("Barbell Bench Press", row.TextContent);
        Assert.Contains("Barbell Bench Press", Card(cut, "Chest").TextContent);
        Assert.Equal($"exercises/{ExerciseId("Barbell Bench Press")}", row.GetAttribute("href"));
    }

    [Fact]
    public async Task Row_ShowsFirstAndLatestBestSet()
    {
        await Log(40, "Barbell Bench Press", 1, 60);
        await Log(1, "Barbell Bench Press", 1, 70);

        var cut = Open();

        Assert.Equal(["60×8 → 70×8"], Strengths(cut, "Chest"));
        Choose(cut, PeriodChoice.ThisWeek);
        Assert.Equal(["60×8 → 70×8"], Strengths(cut, "Chest"));
    }

    [Fact]
    public async Task Row_WithOneSession_HasNoArrow()
    {
        await Log(1, "Barbell Bench Press", 2, 60);

        Assert.Equal(["60×8"], Strengths(Open(), "Chest"));
    }

    [Fact]
    public async Task Row_ForBodyweightExercise_SaysBodyweight()
    {
        using var _ = new CultureScope("en-US");
        await Log(1, "Pull-Up", 1, 0, 5);

        Assert.Equal(["BW × 5"], Strengths(Open(), "Back"));
    }

    [Theory]
    [InlineData(PeriodChoice.AllTime, 4)]
    [InlineData(PeriodChoice.ThisWeek, 1)]
    [InlineData(PeriodChoice.LastWeek, 1)]
    [InlineData(PeriodChoice.FourWeeks, 3)]
    public async Task Period_LimitsSetCounts(PeriodChoice choice, int chestSets)
    {
        await Log(4, "Barbell Bench Press", 1);  // Mon 14 Dec: this week
        await Log(5, "Barbell Bench Press", 1);  // Sun 13 Dec: last week
        await Log(27, "Barbell Bench Press", 1); // first day of the past 4 weeks
        await Log(28, "Barbell Bench Press", 1); // just outside

        var cut = Open();
        Choose(cut, choice);

        Assert.Contains($"{chestSets} sets", Card(cut, "Chest").TextContent);
    }

    [Fact]
    public async Task Period_WithoutTheExercise_DoesNotListIt()
    {
        await Log(30, "Barbell Bench Press", 3);

        var cut = Open();
        Choose(cut, PeriodChoice.ThisWeek);

        Assert.Empty(cut.FindAll("[data-testid=muscle-exercise]"));
    }

    [Fact]
    public async Task CustomRange_IncludesBothDates()
    {
        await Log(30, "Barbell Deadlift", 2);
        await Log(20, "Barbell Deadlift", 1);

        var cut = Open();
        Choose(cut, PeriodChoice.Custom);
        string Date(int daysAgo) => Time.GetUtcNow().AddDays(-daysAgo).ToString("yyyy-MM-dd");
        cut.Find("[data-testid=custom-from]").Change(Date(30));
        cut.Find("[data-testid=custom-to]").Change(Date(20));

        Assert.Contains("3 sets", Card(cut, "Back").TextContent);
    }

    [Fact]
    public async Task Group_Tapped_ShowsMuscles_WithAverageOnlyForLongerBoundedPeriods()
    {
        await Log(1, "Barbell Bench Press", 4);
        await Log(15, "Barbell Bench Press", 4);

        var cut = Open();
        Card(cut, "Chest").QuerySelector("button")!.Click();
        string Row() => Assert.Single(cut.FindAll("[data-testid=muscle-row]")).TextContent;

        Assert.Contains("8 sets", Row());
        Assert.DoesNotContain("/wk", Row());
        Choose(cut, PeriodChoice.FourWeeks);
        Assert.Contains("2/wk", Row());
    }
}
