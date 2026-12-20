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
        Assert.Equal(["BW × 10 W", "BW + 10 kg × 8", "BW + 10 kg × 6"],
            sessions[0].QuerySelectorAll("[data-testid=log-set]").Select(e => Normalize(e.TextContent)));
        Assert.Equal(["BW + 5 kg × 8"],
            sessions[1].QuerySelectorAll("[data-testid=log-set]").Select(e => Normalize(e.TextContent)));
    }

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

    [Fact]
    public void NeverDone_SaysSo()
    {
        var cut = Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, ExerciseId("Dip")));

        Assert.Contains("No sets logged yet", cut.Markup);
    }

    /// <summary>Drops the set number and collapses whitespace: "1 BW × 10 W" → "BW × 10 W".</summary>
    private static string Normalize(string text)
    {
        var words = text.Split((char[])[' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Skip(1));
    }
}
