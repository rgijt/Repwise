using Bunit;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class MusclesPageTests : AppTestContext
{
    // Time is Fri 2026-12-18 17:00 UTC; this week is Mon 14 – Sun 20 Dec.
    private async Task Log(int daysAgo, string exercise, int sets)
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-daysAgo));
        for (var i = 0; i < sets; i++) await Workouts.AddSetAsync(w.Id, ExerciseId(exercise), 80, 8, false);
    }

    private static AngleSharp.Dom.IElement Card(IRenderedComponent<Muscles> cut, string bodyPart) =>
        cut.FindAll("[data-testid=bodypart-card]").Single(c => c.TextContent.Contains(bodyPart));

    [Fact]
    public async Task ThisWeek_ShowsBodyPartSetsExercisesAndUntrainedBanner()
    {
        await Log(1, "Barbell Bench Press", 3);
        await Log(1, "Barbell Incline Bench Press", 3);
        await Log(0, "Dumbbell Fly", 3);

        var cut = Render<Muscles>();

        var chest = Card(cut, "Chest").TextContent;
        Assert.Contains("9 sets", chest);
        Assert.Contains("Barbell Bench Press, Barbell Incline Bench Press, Dumbbell Fly", chest);
        var banner = cut.Find("[data-testid=untrained]").TextContent;
        Assert.Contains("Back", banner);
        Assert.Contains("Legs", banner);
        Assert.Contains("Core", banner);
        Assert.Contains("Rear delts", banner);
        Assert.DoesNotContain("Chest", banner);
    }

    [Fact]
    public async Task LastWeek_ExcludesThisWeek()
    {
        await Log(1, "Barbell Bench Press", 3);
        await Log(8, "Barbell Squat", 4);

        var cut = Render<Muscles>();
        cut.Find("[data-testid=period-last]").Click();

        Assert.Contains("4 sets", Card(cut, "Legs").TextContent);
        Assert.Contains("0 sets", Card(cut, "Chest").TextContent);
    }

    [Fact]
    public async Task ExpandedCard_ShowsPerMuscleSets_WithWeeklyAverageOver4Weeks()
    {
        await Log(1, "Barbell Bench Press", 4);
        await Log(15, "Barbell Bench Press", 4);

        var cut = Render<Muscles>();
        cut.Find("[data-testid=period-4w]").Click();
        Card(cut, "Chest").QuerySelector("button")!.Click();

        var row = cut.FindAll("[data-testid=muscle-row]").Single(r => r.TextContent.Contains("Chest"));
        Assert.Contains("8", row.TextContent);
        Assert.Contains("2/wk", row.TextContent);
    }

    [Fact]
    public async Task CustomRange_UsesPickedDates()
    {
        await Log(30, "Barbell Deadlift", 2);

        var cut = Render<Muscles>();
        cut.Find("[data-testid=period-custom]").Click();
        var from = DateOnly.FromDateTime(Time.GetUtcNow().AddDays(-35).Date).ToString("yyyy-MM-dd");
        var to = DateOnly.FromDateTime(Time.GetUtcNow().AddDays(-25).Date).ToString("yyyy-MM-dd");
        cut.Find("[data-testid=custom-from]").Change(from);
        cut.Find("[data-testid=custom-to]").Change(to);

        Assert.Contains("2 sets", Card(cut, "Back").TextContent);
    }
}
