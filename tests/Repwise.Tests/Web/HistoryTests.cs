using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class HistoryTests : AppTestContext
{
    [Fact]
    public async Task History_ListsWorkoutsNewestFirst_WithSetCounts()
    {
        var older = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-7));
        var newer = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-1));
        await Workouts.AddSetAsync(newer.Id, ExerciseId("Barbell Squat"), 100, 5, false);
        await Workouts.AddSetAsync(newer.Id, ExerciseId("Barbell Squat"), 100, 5, false);

        var cut = Render<History>();

        var rows = cut.FindAll("[data-testid=history-row]");
        Assert.Equal(2, rows.Count);
        Assert.Equal($"history/{newer.Id}", rows[0].GetAttribute("href"));
        Assert.Contains("Barbell Squat", rows[0].TextContent);
        Assert.Contains("2 sets", rows[0].TextContent);
        Assert.Equal($"history/{older.Id}", rows[1].GetAttribute("href"));
    }

    [Fact]
    public async Task AddPastWorkout_CreatesFinishedWorkout_AndNavigates()
    {
        var cut = Render<History>();

        cut.Find("[data-testid=add-past]").Click();
        // Blazor's JS sends datetime-local values with seconds appended.
        cut.Find("[data-testid=past-date]").Change("2026-12-14T18:30:00");
        cut.Find("[data-testid=create-past]").Click();

        var created = Assert.Single(await Workouts.GetAllAsync());
        Assert.False(created.IsActive);
        Assert.Equal(new DateTime(2026, 12, 14, 18, 30, 0), created.StartedAt.ToLocalTime().DateTime);
        Assert.EndsWith($"history/{created.Id}", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task WorkoutDetail_Delete_NeedsConfirmation_ThenRemoves()
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-2));
        var cut = Render<WorkoutDetail>(p => p.Add(x => x.Id, w.Id));

        cut.Find("[data-testid=delete-workout]").Click();
        Assert.Single(await Workouts.GetAllAsync());
        cut.Find("[data-testid=delete-workout]").Click();

        Assert.Empty(await Workouts.GetAllAsync());
        Assert.EndsWith("history", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task WorkoutDetail_EditDateAndNotes_Saves()
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-2));
        var cut = Render<WorkoutDetail>(p => p.Add(x => x.Id, w.Id));

        cut.Find("[data-testid=workout-date]").Change("2026-12-10T07:15:00");
        cut.Find("[data-testid=workout-notes]").Change("Felt strong");
        cut.Find("[data-testid=save-workout]").Click();

        var saved = Assert.Single(await Workouts.GetAllAsync());
        Assert.Equal(new DateTime(2026, 12, 10, 7, 15, 0), saved.StartedAt.ToLocalTime().DateTime);
        Assert.Equal("Felt strong", saved.Notes);
        Assert.False(saved.IsActive);
    }

    [Fact]
    public async Task WorkoutDetail_ShowsEditorForPastWorkoutSets()
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-2));
        await Workouts.AddSetAsync(w.Id, ExerciseId("Barbell Bench Press"), 80, 8, false);

        var cut = Render<WorkoutDetail>(p => p.Add(x => x.Id, w.Id));

        Assert.Single(cut.FindAll("[data-testid=logged-set]"));
    }
}
