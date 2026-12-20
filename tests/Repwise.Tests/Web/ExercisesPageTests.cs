using Bunit;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class ProgressPageTests : AppTestContext
{
    private async Task Session(int daysAgo, string exercise, params (decimal kg, int reps)[] sets)
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-daysAgo));
        foreach (var (kg, reps) in sets) await Workouts.AddSetAsync(w.Id, ExerciseId(exercise), kg, reps, false);
    }

    [Fact]
    public async Task ExerciseProgress_ShowsOnePointAndRowPerSession_WithTrend()
    {
        await Session(35, "Barbell Bench Press", (80, 8), (80, 8));
        await Session(14, "Barbell Bench Press", (82.5m, 8));
        await Session(2, "Barbell Bench Press", (85, 6), (80, 8));

        var cut = Render<Progress>(p => p.Add(x => x.ExerciseId, ExerciseId("Barbell Bench Press")));

        Assert.Equal(3, cut.FindAll("[data-testid=chart-point]").Count);
        var rows = cut.FindAll("[data-testid=session-row]");
        Assert.Equal(3, rows.Count);
        Assert.Contains("85", rows[0].TextContent);
        Assert.NotEmpty(cut.FindAll("[data-testid=trend]"));
    }

    [Fact]
    public async Task Bodyweight_ShowsRepsMetric()
    {
        await Session(7, "Pull-Up", (0, 2));
        await Session(1, "Pull-Up", (0, 4));

        var cut = Render<Progress>(p => p.Add(x => x.ExerciseId, ExerciseId("Pull-Up")));

        Assert.Contains("reps", cut.Find("[data-testid=metric-toggle]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("+2", cut.Find("[data-testid=trend]").TextContent);
    }

    [Fact]
    public async Task ExerciseList_ShowsOnlyTrainedExercises()
    {
        await Session(1, "Barbell Squat", (100, 5));

        var cut = Render<Progress>();

        var names = cut.FindAll("[data-testid=progress-exercise-name]");
        Assert.Equal("Barbell Squat", Assert.Single(names).TextContent.Trim());
    }
}
