using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>The active workout shows one exercise at a time.</summary>
public class FocusWorkoutTests : AppTestContext
{
    private async Task<Workout> StartChestDay() => await Workouts.StartAsync(await Plans.SaveAsync(new WorkoutPlan
    {
        Id = Guid.NewGuid(),
        Name = "Chest day",
        ExerciseIds = [ExerciseId("Incline Chest Press"), ExerciseId("Dumbbell Fly"), ExerciseId("Cable Chest Press")],
    }));

    private static string Current(IRenderedComponent<WorkoutPage> cut) =>
        cut.Find("[data-testid=exercise-card] a").TextContent.Trim();

    private static void Drag(IRenderedComponent<WorkoutPage> cut, double dx, double dy = 0)
    {
        cut.Find("[data-testid=focus-stage]").TouchStart(new TouchEventArgs { Touches = [new TouchPoint { ClientX = 300, ClientY = 300 }] });
        cut.Find("[data-testid=focus-stage]").TouchEnd(new TouchEventArgs { ChangedTouches = [new TouchPoint { ClientX = 300 + dx, ClientY = 300 + dy }] });
    }

    private static void OpenList(IRenderedComponent<WorkoutPage> cut) => cut.Find("[data-testid=exercise-list-button]").Click();

    private static void Pick(IRenderedComponent<WorkoutPage> cut, string exercise)
    {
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
    public async Task PlanWorkout_ShowsOnlyFirstExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        Assert.Single(cut.FindAll("[data-testid=exercise-card]"));
        Assert.Equal("Incline Chest Press", Current(cut));
        Assert.Equal("1 of 3", cut.Find("[data-testid=focus-position]").TextContent.Trim());
    }

    [Fact]
    public async Task SwipeLeft_ShowsNext_SwipeRight_GoesBack()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        Drag(cut, -100, 10);
        Assert.Equal("Dumbbell Fly", Current(cut));
        Assert.Equal("2 of 3", cut.Find("[data-testid=focus-position]").TextContent.Trim());

        Drag(cut, 100, 10);
        Assert.Equal("Incline Chest Press", Current(cut));
    }

    [Fact]
    public async Task SwipeAtEnds_DoesNothing()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        Drag(cut, 100);
        Assert.Equal("Incline Chest Press", Current(cut));

        Drag(cut, -100);
        Drag(cut, -100);
        Drag(cut, -100);
        Assert.Equal("Cable Chest Press", Current(cut));
    }

    [Fact]
    public async Task VerticalDrag_DoesNotChangeExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        Drag(cut, -80, 200);

        Assert.Equal("Incline Chest Press", Current(cut));
    }

    [Theory]
    [InlineData("weight-input")]
    [InlineData("reps-input")]
    public async Task DragStartingInInput_DoesNotChangeExercise(string input)
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        // bUnit throws when a stopped touch reaches no handler; the browser just drops it.
        try { cut.Find($"[data-testid={input}]").TouchStart(new TouchEventArgs { Touches = [new TouchPoint { ClientX = 300, ClientY = 300 }] }); }
        catch (MissingEventHandlerException) { }
        cut.Find("[data-testid=focus-stage]").TouchEnd(new TouchEventArgs { ChangedTouches = [new TouchPoint { ClientX = 150, ClientY = 300 }] });

        Assert.Equal("Incline Chest Press", Current(cut));
    }

    [Fact]
    public async Task ShowsThreeRecentSets_NewestFirst()
    {
        var press = ExerciseId("Incline Chest Press");
        var older = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-6));
        await Workouts.AddSetAsync(older.Id, press, 70, 10, false);
        await Workouts.AddSetAsync(older.Id, press, 72.5m, 9, false);
        var newer = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(newer.Id, press, 60, 12, true);
        await Workouts.AddSetAsync(newer.Id, press, 80, 8, false);
        await Workouts.AddSetAsync(newer.Id, press, 80, 7, false);
        await StartChestDay();

        var cut = Render<WorkoutPage>();

        var lines = cut.FindAll("[data-testid=recent-set]").Select(e => e.TextContent.Trim().Split(" · ")[1]).ToList();
        Assert.Equal(["80 kg × 7", "80 kg × 8", "72.5 kg × 9"], lines.Select(l => l.Replace(',', '.')));
    }

    [Fact]
    public async Task TodaysSets_ThenInput_ThenRecentSets()
    {
        var press = ExerciseId("Incline Chest Press");
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(past.Id, press, 80, 8, false);
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        LogSet(cut, "82.5", "6");

        var markup = cut.Find("[data-testid=exercise-card]").OuterHtml;
        var logged = markup.IndexOf("data-testid=\"logged-set\"");
        var input = markup.IndexOf("data-testid=\"log-set\"");
        var recent = markup.IndexOf("data-testid=\"recent-set\"");
        Assert.True(logged >= 0 && logged < input && input < recent, $"logged {logged}, input {input}, recent {recent}");
    }

    [Fact]
    public async Task NeverDone_ShowsNoRecentSets()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        Assert.Empty(cut.FindAll("[data-testid=recent-set]"));
    }

    [Fact]
    public async Task PlanWorkout_ShowsProgress_AndPlanButton()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        Assert.Equal("0 / 3", cut.Find("[data-testid=plan-progress-text]").TextContent.Trim());
        Assert.Equal("Plan", cut.Find("[data-testid=exercise-list-button]").TextContent.Trim());

        LogSet(cut, "50", "10");

        Assert.Equal("1 / 3", cut.Find("[data-testid=plan-progress-text]").TextContent.Trim());
    }

    [Fact]
    public async Task EmptyWorkout_HasNoProgressBar_AndListSaysExercises()
    {
        await Workouts.StartAsync();
        var cut = Render<WorkoutPage>();

        Assert.Empty(cut.FindAll("[data-testid=plan-progress]"));
        Assert.NotNull(cut.Find("[data-testid=focus-empty] [data-testid=add-exercise]"));
        Assert.Equal("Exercises", cut.Find("[data-testid=exercise-list-button]").TextContent.Trim());
    }

    [Fact]
    public async Task ListTap_JumpsToExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        cut.FindAll("[data-testid=list-item]").Single(e => e.TextContent.Contains("Cable Chest Press")).Click();

        Assert.Equal("Cable Chest Press", Current(cut));
        Assert.Empty(cut.FindAll("[data-testid=exercise-list]"));
    }

    [Fact]
    public async Task List_MarksCurrentAndDone()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        LogSet(cut, "50", "10");
        Drag(cut, -100);
        OpenList(cut);

        var items = cut.FindAll("[data-testid=list-item]");
        Assert.Equal("true", items[0].GetAttribute("data-done"));
        Assert.Equal("true", items[1].GetAttribute("aria-current"));
        Assert.Null(items[2].GetAttribute("data-done"));
    }

    [Fact]
    public async Task AddFromList_JumpsToAddedExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        cut.Find("[data-testid=exercise-list] [data-testid=add-exercise]").Click();
        Pick(cut, "Bench Press");

        Assert.Equal("Bench Press", Current(cut));
        Assert.Equal("4 of 4", cut.Find("[data-testid=focus-position]").TextContent.Trim());
    }

    [Fact]
    public async Task Reload_LandsOnLastLoggedExercise()
    {
        var w = await StartChestDay();
        await Workouts.AddSetAsync(w.Id, ExerciseId("Dumbbell Fly"), 14, 10, false);

        var cut = Render<WorkoutPage>();

        Assert.Equal("Dumbbell Fly", Current(cut));
    }

    [Fact]
    public async Task LogSet_StaysOnExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        Drag(cut, -100);

        LogSet(cut, "14", "10");

        Assert.Equal("Dumbbell Fly", Current(cut));
    }

    [Fact]
    public async Task RemoveLast_ShowsNewLast()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        Drag(cut, -100);
        Drag(cut, -100);

        cut.Find("[data-testid=remove-exercise]").Click();

        Assert.Equal("Dumbbell Fly", Current(cut));
        Assert.Equal("2 of 2", cut.Find("[data-testid=focus-position]").TextContent.Trim());
    }

    [Fact]
    public async Task RemoveOnly_ShowsEmptyState()
    {
        var w = await Workouts.StartAsync();
        await Workouts.AddExerciseAsync(w.Id, ExerciseId("Squat"));
        var cut = Render<WorkoutPage>();

        cut.Find("[data-testid=remove-exercise]").Click();

        Assert.NotNull(cut.Find("[data-testid=focus-empty]"));
        Assert.Empty(cut.FindAll("[data-testid=exercise-card]"));
    }

    [Fact]
    public async Task Swap_KeepsPosition()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        Drag(cut, -100);

        cut.Find("[data-testid=swap-exercise]").Click();
        Pick(cut, "Incline Dumbbell Press");

        Assert.Equal("Incline Dumbbell Press", Current(cut));
        Assert.Equal("2 of 3", cut.Find("[data-testid=focus-position]").TextContent.Trim());
    }

    [Fact]
    public async Task ShowsWorkoutTimer()
    {
        await StartChestDay();
        Time.Advance(TimeSpan.FromMinutes(3));

        var cut = Render<WorkoutPage>();

        Assert.Equal("3:00", cut.Find("[data-testid=workout-timer]").TextContent.Trim());
    }
}
