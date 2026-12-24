using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Bunit;
using Repwise.Core.Domain;
using Repwise.Tests.Support;
using Repwise.Web.Components;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class ExercisesPageTests : AppTestContext
{
    private async Task Session(int daysAgo, string exercise, params (decimal kg, int reps)[] sets)
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-daysAgo));
        foreach (var (kg, reps) in sets) await Workouts.AddSetAsync(w.Id, ExerciseId(exercise), kg, reps, false);
    }

    private static string StatValue(IRenderedComponent<ExerciseDetail> cut, string testId) =>
        cut.Find($"[data-testid={testId}] [data-testid=stat-value]").TextContent.Trim();

    [Fact]
    public async Task ExerciseProgress_ShowsOnePointAndRowPerSession_WithStats()
    {
        await Session(35, "Barbell Bench Press", (80, 8), (80, 8));
        await Session(14, "Barbell Bench Press", (82.5m, 8));
        await Session(2, "Barbell Bench Press", (85, 6), (80, 8));

        var cut = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, ExerciseId("Barbell Bench Press")));

        Assert.Equal(3, cut.FindAll("[data-testid=chart-point]").Count);
        var rows = cut.FindAll("[data-testid=session-row]");
        Assert.Equal(3, rows.Count);
        Assert.Contains("85", rows[0].TextContent);
        Assert.Equal(["Last set", "Current PR", "Total sets"],
            cut.FindAll("[data-testid=stats] > div").Select(c => c.FirstElementChild!.TextContent.Trim()));
        Assert.Equal("80 kg × 8", StatValue(cut, "stat-last-set"));
        // 82.5 × 8 (score 104.5) beats the later 85 × 6 (score 102).
        Assert.Equal("82.5 kg × 8", StatValue(cut, "stat-pr"));
        Assert.Equal("5", StatValue(cut, "stat-total-sets"));
        Assert.Contains("3 sessions", cut.Find("[data-testid=stat-total-sets]").TextContent);
        Assert.Contains("Chest", cut.Find("[data-testid=figure-primary]").TextContent);
    }

    [Fact]
    public async Task Bodyweight_ShowsRepsMetric()
    {
        await Session(7, "Pull-Up", (0, 2));
        await Session(1, "Pull-Up", (0, 4));

        var cut = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, ExerciseId("Pull-Up")));

        Assert.Contains("reps", cut.Find("[data-testid=metric-toggle]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("BW × 4", StatValue(cut, "stat-last-set"));
        Assert.Equal("BW × 4", StatValue(cut, "stat-pr"));
        Assert.Equal("2", StatValue(cut, "stat-total-sets"));
    }

    private static List<string> Names(IRenderedComponent<ExerciseList> cut) =>
        cut.FindAll("[data-testid=exercise-name]").Select(e => e.TextContent.Trim()).ToList();

    [Fact]
    public async Task ExerciseList_ShowsEveryExercise_TrainedFirstThenAToZ()
    {
        await Session(5, "Barbell Squat", (100, 5));
        await Session(1, "Barbell Bench Press", (80, 8));
        var catalog = await Exercises.GetAllAsync();

        var cut = Render<ExerciseList>();

        var names = Names(cut);
        Assert.Equal(catalog.Count, names.Count);
        Assert.Equal(["Barbell Bench Press", "Barbell Squat"], names.Take(2));
        var rest = names.Skip(2).ToList();
        Assert.Equal(rest.Order(StringComparer.CurrentCultureIgnoreCase), rest);
        Assert.Equal(catalog.Count - 2, cut.FindAll("[data-testid=exercise-untrained]").Count);
        Assert.Equal($"exercises/{ExerciseId("Barbell Squat")}", cut.FindAll("[data-testid=exercise-row]")[1].GetAttribute("href"));
    }

    [Fact]
    public async Task ExerciseList_UntrainedRow_SaysNotDoneYet_AndOpensDetail()
    {
        var cut = Render<ExerciseList>();

        var dip = cut.FindAll("[data-testid=exercise-row]").Single(r => r.QuerySelector("[data-testid=exercise-name]")!.TextContent.Trim() == "Dip");
        Assert.Equal("Not done yet", dip.QuerySelector("[data-testid=exercise-untrained]")!.TextContent.Trim());
        Assert.Equal($"exercises/{ExerciseId("Dip")}", dip.GetAttribute("href"));

        var detail = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, ExerciseId("Dip")));
        Assert.Contains("No sessions logged yet.", detail.Markup);
        Assert.NotNull(detail.Find("[data-testid=exercise-figure]"));
        Assert.All(["stat-last-set", "stat-pr", "stat-total-sets"], id => Assert.Equal("—", StatValue(detail, id)));
    }

    [Fact]
    public async Task ExerciseList_HidesArchivedExercises_UnlessTrained()
    {
        await Session(1, "Barbell Squat", (100, 5));
        var all = await Exercises.GetAllAsync();
        await Exercises.SaveAsync(all.Single(e => e.Name == "Barbell Squat") with { IsArchived = true });
        await Exercises.SaveAsync(all.Single(e => e.Name == "Dip") with { IsArchived = true });

        var names = Names(Render<ExerciseList>());

        Assert.Contains("Barbell Squat", names);
        Assert.DoesNotContain("Dip", names);
    }

    [Fact]
    public async Task ExerciseList_FiltersByMuscleGroups_OnPrimaryMuscles()
    {
        await Session(3, "Barbell Squat", (100, 5));
        await Session(2, "Barbell Bench Press", (80, 8));
        await Session(1, "Barbell Skull Crusher", (30, 10));
        var catalog = await Exercises.GetAllAsync();
        var cut = Render<ExerciseList>();

        cut.Find("[data-testid=filter-toggle]").Click();
        cut.Find("[data-testid=filter-arms]").Change(true);
        var arms = Names(cut);
        Assert.Equal("Barbell Skull Crusher", arms[0]);
        // Bench works the triceps too, but only as a secondary muscle.
        Assert.DoesNotContain("Barbell Bench Press", arms);
        Assert.All(arms, n => Assert.Contains(catalog.Single(e => e.Name == n).Targets,
            t => t.Factor >= 1.0m && MuscleGroups.BodyPartOf(t.Muscle) == BodyPart.Arms));

        cut.Find("[data-testid=filter-legs]").Change(true);
        Assert.Equal(["Barbell Skull Crusher", "Barbell Squat"], Names(cut).Take(2));

        cut.Find("[data-testid=filter-clear]").Click();
        Assert.Equal(catalog.Count, Names(cut).Count);
    }

    [Fact]
    public void ExerciseList_NoMatch_SaysSo()
    {
        var cut = Render<ExerciseList>();

        cut.Find("input[type=search]").Input("zzzz");

        Assert.Empty(Names(cut));
        Assert.NotNull(cut.Find("[data-testid=exercises-none]"));
    }

    private static List<string> AxisLabels(IRenderedComponent<ExerciseDetail> cut) =>
        cut.FindAll("svg[aria-label='Progress chart'] text[text-anchor=end]").Take(2).Select(e => e.TextContent.Trim()).ToList();

    private static List<string> Tooltips(IRenderedComponent<ExerciseDetail> cut) =>
        cut.FindAll("[data-testid=chart-point] title").Select(e => e.TextContent.Trim()).ToList();

    private static void ShowMetric(IRenderedComponent<ExerciseDetail> cut, string label) =>
        cut.FindAll("[data-testid=metric-toggle] button").Single(b => b.TextContent.Trim() == label).Click();

    [Theory]
    [InlineData("nl-NL", "11,25")]
    [InlineData("en-US", "11.25")]
    public async Task HeaviestChart_ShowsTwoDecimals(string culture, string shown)
    {
        using var _ = new CultureScope(culture);
        await Session(7, "Barbell Bench Press", (10, 8));
        await Session(1, "Barbell Bench Press", (11.25m, 8));
        var cut = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, ExerciseId("Barbell Bench Press")));

        ShowMetric(cut, "Heaviest");

        Assert.Equal([shown, "10"], AxisLabels(cut));
        Assert.Contains($": {shown} · best ", Tooltips(cut)[1]);
    }

    [Fact]
    public async Task AssistanceChartAndChange_ShowTwoDecimals()
    {
        using var _ = new CultureScope("nl-NL");
        await Session(7, "Assisted Pull-Up", (20, 8));
        await Session(1, "Assisted Pull-Up", (18.75m, 8));

        var cut = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, ExerciseId("Assisted Pull-Up")));

        Assert.Contains("-1,25 kg assist", cut.FindAll("[data-testid=session-row]")[0].TextContent);
        // Less assistance is better, so the lowest value is the top label.
        Assert.Equal(["18,75", "20"], AxisLabels(cut));
        Assert.Contains(": 18,75 · best ", Tooltips(cut)[1]);
    }

    [Fact]
    public async Task CalculatedFigures_KeepOneDecimal()
    {
        using var _ = new CultureScope("en-US");
        await Session(7, "Barbell Bench Press", (10.01m, 1));
        await Session(1, "Barbell Bench Press", (11.11m, 1));
        var cut = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, ExerciseId("Barbell Bench Press")));

        // At one rep the score equals the weight: 10.01 and 11.11.
        Assert.Equal(["11.1", "10"], AxisLabels(cut));
        Assert.Contains("+1.1 kg score", cut.FindAll("[data-testid=session-row]")[0].TextContent);

        ShowMetric(cut, "Volume");

        Assert.Equal(["11.1", "10"], AxisLabels(cut));
        Assert.Contains(": 11.1 · best ", Tooltips(cut)[1]);
    }

    [Fact]
    public void ExerciseDetail_BackLinkGoesToProgression()
    {
        var cut = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, ExerciseId("Barbell Squat")));

        var back = cut.Find("[data-testid=exercise-back]");
        Assert.Equal("progression", back.GetAttribute("href"));
        Assert.Equal("‹ Progression", back.TextContent);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("&from=library", "&from=library")]
    public async Task ExerciseDetail_FromMuscles_BackAndAllLogsKeepTheRoutine(string query, string kept)
    {
        var bench = ExerciseId("Barbell Bench Press");
        var workout = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(workout.Id, bench, 80, 8, false);
        var routine = Guid.NewGuid();
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/exercises/{bench}?routine={routine}{query}");

        var cut = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, bench));

        var back = cut.Find("[data-testid=exercise-back]");
        Assert.Equal("‹ Muscles", back.TextContent.Trim());
        Assert.Equal($"routine/{routine}?tab=muscles{kept}", back.GetAttribute("href"));
        Assert.Equal($"exercises/{bench}/log?routine={routine}{kept}", cut.Find("[data-testid=all-logs]").GetAttribute("href"));
    }
}
