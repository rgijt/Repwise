using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>Every logged set of one exercise, per workout.</summary>
public class ExerciseLogPageTests : AppTestContext
{
    [Fact]
    public async Task ShowsEverySet_PerWorkout_NewestFirst()
    {
        var dip = ExerciseId("Dip");
        var older = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-7));
        await Workouts.AddSetAsync(older.Id, dip, 5, 8, false);
        var newer = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(newer.Id, dip, 0, 10, true);
        await Workouts.AddSetAsync(newer.Id, dip, 10, 8, false);
        await Workouts.AddSetAsync(newer.Id, dip, 10, 6, false);

        var cut = Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, dip));

        var sessions = cut.FindAll("[data-testid=log-session]");
        Assert.Equal(2, sessions.Count);
        Assert.Equal(["BW × 10 W", "BW + 10 kg × 8 PR", "BW + 10 kg × 6"],
            sessions[0].QuerySelectorAll("[data-testid=log-set]").Select(e => Normalize(WithoutTime(e))));
        Assert.Equal(["BW + 5 kg × 8"],
            sessions[1].QuerySelectorAll("[data-testid=log-set]").Select(e => Normalize(WithoutTime(e))));
    }

    [Fact]
    public async Task Pr_IsTheBestSet_NotTheNewestRecord_AndMatchesCurrentPrCard()
    {
        var bench = await LogPast(-7, "Barbell Bench Press", (82.5m, 8, false));
        await LogPast(-3, "Barbell Bench Press", (85, 6, false));

        Assert.Equal(["82.5 kg × 8"], Labelled(bench));
        var detail = Render<ExerciseDetail>(p => p.Add(x => x.ExerciseId, bench));
        Assert.Contains("82.5 kg × 8", detail.Find("[data-testid=stat-pr]").TextContent);
    }

    [Fact]
    public async Task Pr_Tie_OnlyTheSetLoggedFirst()
    {
        var bench = await LogPast(-3, "Barbell Bench Press", (80, 8, false), (80, 8, false));

        var cut = Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, bench));

        var rows = cut.FindAll("[data-testid=log-set]");
        Assert.NotNull(rows[0].QuerySelector("[data-testid=pr-badge]"));
        Assert.Null(rows[1].QuerySelector("[data-testid=pr-badge]"));
    }

    [Theory]
    [InlineData("Barbell Bench Press")]
    [InlineData("Dip")]
    public async Task Pr_SingleWorkingSet_HasIt(string name)
    {
        var id = await LogPast(-3, name, (20, 8, false));

        Assert.Single(Labelled(id));
    }

    [Fact]
    public async Task Pr_IgnoresWarmups()
    {
        var bench = await LogPast(-3, "Barbell Bench Press", (100, 8, true), (80, 8, false));

        Assert.Equal(["80 kg × 8"], Labelled(bench));
    }

    [Fact]
    public async Task Pr_OnlyWarmups_NoLabel()
    {
        var bench = await LogPast(-3, "Barbell Bench Press", (100, 8, true));

        Assert.Empty(Labelled(bench));
    }

    [Fact]
    public async Task Pr_Assisted_LeastAssistanceThenMostReps()
    {
        var id = await LogPast(-3, "Assisted Pull-Up", (20, 8, false), (15, 5, false), (15, 7, false));

        var label = Assert.Single(Labelled(id));
        Assert.Contains("15 kg", label);
        Assert.EndsWith("× 7", label);
    }

    [Fact]
    public async Task Pr_Bodyweight_UnweightedRepsWinOverAddedWeight()
    {
        var dip = await LogPast(-3, "Dip", (0, 8, false), (10, 8, false));

        Assert.Equal(["BW × 8"], Labelled(dip));
    }

    [Fact]
    public async Task Pr_Bodyweight_OnlyAddedWeight_HighestScore()
    {
        var dip = await LogPast(-3, "Dip", (5, 8, false), (10, 8, false));

        Assert.Equal(["BW + 10 kg × 8"], Labelled(dip));
    }

    [Fact]
    public async Task Pr_NewBestInActiveWorkout_MovesTheLabel()
    {
        var bench = await LogPast(-3, "Barbell Bench Press", (80, 8, false));
        var active = await Workouts.StartAsync();
        await Workouts.AddSetAsync(active.Id, bench, 90, 8, false);
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/exercises/{bench}/log?from=workout");

        Assert.Equal(["90 kg × 8"], Labelled(bench));
    }

    [Fact]
    public async Task Pr_LabelledSetRemoved_NextBestGetsIt()
    {
        var bench = await LogPast(-7, "Barbell Bench Press", (80, 8, false));
        var newer = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        var best = await Workouts.AddSetAsync(newer.Id, bench, 90, 8, false);
        Assert.Equal(["90 kg × 8"], Labelled(bench));

        await Workouts.DeleteSetAsync(best.Id);

        Assert.Equal(["80 kg × 8"], Labelled(bench));
    }

    private async Task<Guid> LogPast(int daysAgo, string name, params (decimal Kg, int Reps, bool Warmup)[] sets)
    {
        var id = ExerciseId(name);
        var workout = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(daysAgo));
        foreach (var (kg, reps, warmup) in sets)
            await Workouts.AddSetAsync(workout.Id, id, kg, reps, warmup);
        return id;
    }

    /// <summary>The rows carrying the PR label, without set number and label.</summary>
    private List<string> Labelled(Guid exerciseId) =>
        Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, exerciseId))
            .FindAll("[data-testid=log-set]")
            .Where(e => e.QuerySelector("[data-testid=pr-badge]") is not null)
            .Select(e => Normalize(WithoutTime(e))[..^" PR".Length])
            .ToList();

    [Fact]
    public void FromWorkout_BackLinkReturnsToThisExercise()
    {
        var dip = ExerciseId("Dip");

        Services.GetRequiredService<NavigationManager>().NavigateTo($"/exercises/{dip}/log?from=workout");

        var cut = Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, dip));

        var back = cut.Find("[data-testid=log-back]");
        Assert.Equal($"./?exercise={dip}", back.GetAttribute("href"));
        Assert.Contains("Back to workout", back.TextContent);
    }

    [Fact]
    public void Otherwise_BackLinkGoesToExerciseDetail()
    {
        var dip = ExerciseId("Dip");

        var cut = Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, dip));

        Assert.Equal($"exercises/{dip}", cut.Find("[data-testid=log-back]").GetAttribute("href"));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("&from=library", "&from=library")]
    public void FromMuscles_BackLinkKeepsTheRoutine(string query, string kept)
    {
        var dip = ExerciseId("Dip");
        var routine = Guid.NewGuid();
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/exercises/{dip}/log?routine={routine}{query}");

        var cut = Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, dip));

        Assert.Equal($"exercises/{dip}?routine={routine}{kept}", cut.Find("[data-testid=log-back]").GetAttribute("href"));
    }

    [Fact]
    public void NeverDone_SaysSo()
    {
        var cut = Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, ExerciseId("Dip")));

        Assert.Contains("No sets logged yet", cut.Markup);
    }

    /// <summary>The row's text without the logged time, which SetTimeTests covers.</summary>
    private static string WithoutTime(AngleSharp.Dom.IElement row) =>
        row.TextContent.Replace(row.QuerySelector("[data-testid=set-time]")!.TextContent, "").TrimEnd();

    /// <summary>Drops the set number and collapses whitespace: "1 BW × 10 W" → "BW × 10 W".</summary>
    private static string Normalize(string text)
    {
        var words = text.Split((char[])[' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Skip(1));
    }
}
