using Bunit;
using Repwise.Tests.Support;
using Repwise.Web.Pages;
using Repwise.Web.Services;

namespace Repwise.Tests.Web;

/// <summary>When each set was logged, on the workout detail and "All logs", and the clock setting.</summary>
public class SetTimeTests : AppTestContext
{
    private readonly CultureScope _culture = new("en-US");

    protected override void Dispose(bool disposing)
    {
        if (disposing) _culture.Dispose();
        base.Dispose(disposing);
    }

    private static DateTimeOffset Local(int day, int hour, int minute) =>
        LocalTime.FromLocal(new DateTime(2026, 12, day, hour, minute, 0));

    private void StoredClock(string value) =>
        JSInterop.Setup<string?>("localStorage.getItem", "repwise.clock").SetResult(value);

    /// <summary>A finished workout on 28 December with one set entered at the given local time.</summary>
    private async Task<(Guid Workout, Guid Exercise)> Log(int day, int hour, int minute, bool warmup = false)
    {
        var bench = ExerciseId("Barbell Bench Press");
        var workout = await Workouts.CreatePastAsync(Local(28, 12, 0));
        Time.SetUtcNow(Local(day, hour, minute));
        await Workouts.AddSetAsync(workout.Id, bench, 80, 8, warmup);
        return (workout.Id, bench);
    }

    private IRenderedComponent<WorkoutDetail> Detail(Guid id) => Render<WorkoutDetail>(p => p.Add(x => x.Id, id));

    private string[] Shown(Guid workout, Guid exercise) =>
    [
        Detail(workout).Find("[data-testid=set-time]").TextContent,
        Render<ExerciseLogPage>(p => p.Add(x => x.ExerciseId, exercise)).Find("[data-testid=set-time]").TextContent,
    ];

    [Theory]
    [InlineData(null, 28, 18, 42, "18:42")]
    [InlineData(null, 29, 20, 15, "29 Dec, 20:15")]
    [InlineData("12", 28, 18, 42, "6:42 PM")]
    [InlineData("12", 29, 20, 15, "29 Dec, 8:15 PM")]
    [InlineData("24", 28, 18, 42, "18:42")]
    public async Task BothScreens_ShowTheTime(string? clock, int day, int hour, int minute, string expected)
    {
        if (clock is not null) StoredClock(clock);
        var (workout, exercise) = await Log(day, hour, minute);

        Assert.Equal([expected, expected], Shown(workout, exercise));
    }

    [Fact]
    public async Task Warmup_ShowsTimeNextToItsMark()
    {
        var (workout, _) = await Log(28, 8, 5, warmup: true);

        var row = Detail(workout).Find("[data-testid=logged-set]");

        Assert.Equal("08:05", row.QuerySelector("[data-testid=set-time]")!.TextContent);
        Assert.Contains("W", row.TextContent);
    }

    [Fact]
    public async Task EditingASetLater_KeepsItsTime()
    {
        var (workout, exercise) = await Log(28, 18, 42);
        Time.SetUtcNow(Local(29, 9, 0));
        var set = Assert.Single(await Workouts.GetSetsAsync(workout));

        await Workouts.UpdateSetAsync(set with { Reps = 10 });

        Assert.Equal(["18:42", "18:42"], Shown(workout, exercise));
    }

    [Fact]
    public async Task ChangingTheWorkoutDate_UpdatesSetTimesAtOnce()
    {
        var (workout, _) = await Log(28, 18, 42);
        var cut = Detail(workout);

        cut.Find("[data-testid=workout-date]").Change("2026-12-27T12:00:00");
        cut.Find("[data-testid=save-workout]").Click();

        Assert.Equal("28 Dec, 18:42", cut.Find("[data-testid=set-time]").TextContent);
    }

    [Fact]
    public async Task ActiveWorkout_CardsShowNoTimes()
    {
        var active = await Workouts.StartAsync();
        await Workouts.AddSetAsync(active.Id, ExerciseId("Barbell Bench Press"), 80, 8, false);

        var cut = Render<WorkoutPage>();

        Assert.Single(cut.FindAll("[data-testid=logged-set]"));
        Assert.Empty(cut.FindAll("[data-testid=set-time]"));
    }

    [Theory]
    [InlineData("24", "18:00")]
    [InlineData("12", "6:00 PM")]
    public async Task ActiveWorkout_StartedLine_UsesTheClock(string clock, string expected)
    {
        StoredClock(clock);
        Time.SetUtcNow(Local(28, 18, 0));
        await Workouts.StartAsync();

        var cut = Render<WorkoutPage>();

        Assert.Equal($"Started Mon 28 Dec, {expected}", cut.Find("[data-testid=started]").TextContent);
    }

    [Theory]
    [InlineData(null, "clock-24")]
    [InlineData("24", "clock-24")]
    [InlineData("12", "clock-12")]
    public void Settings_HighlightsTheStoredClock(string? stored, string selected)
    {
        if (stored is not null) StoredClock(stored);

        var cut = Render<Settings>();

        Assert.Equal(selected, cut.Find("[aria-pressed=true]").GetAttribute("data-testid"));
    }

    [Theory]
    [InlineData("clock-12", "12")]
    [InlineData("clock-24", "24")]
    public void Settings_TapSavesAndHighlights(string button, string saved)
    {
        var cut = Render<Settings>();

        cut.Find($"[data-testid={button}]").Click();

        Assert.Equal(["repwise.clock", saved], JSInterop.VerifyInvoke("localStorage.setItem").Arguments);
        Assert.Equal(button, cut.Find("[aria-pressed=true]").GetAttribute("data-testid"));
    }
}
