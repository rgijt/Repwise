using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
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
        ExerciseIds = [ExerciseId("Machine Incline Chest Press"), ExerciseId("Dumbbell Fly"), ExerciseId("Cable Chest Press")],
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

    private static string Expected(IRenderedComponent<WorkoutPage> cut) =>
        cut.Find("[data-testid=expected-sets]").TextContent.Trim();

    [Fact]
    public async Task ExpectedSets_CountWorkingSets_AndMayBeExceeded()
    {
        var press = ExerciseId("Machine Incline Chest Press");
        await Workouts.StartAsync(await Plans.SaveAsync(new WorkoutPlan
        {
            Id = Guid.NewGuid(), Name = "P", ExerciseIds = [press],
            SetsPerExercise = new Dictionary<Guid, int> { [press] = 4 },
        }));
        var cut = Render<WorkoutPage>();
        Assert.Equal("0 / 4 sets", Expected(cut));

        var workout = (await Workouts.GetActiveAsync())!;
        await Workouts.AddSetAsync(workout.Id, press, 20, 10, true);
        LogSet(cut, "40", "8");
        LogSet(cut, "40", "8");
        Assert.Equal("2 / 4 sets", Expected(cut));

        for (var i = 0; i < 3; i++) LogSet(cut, "40", "8");
        Assert.Equal("5 / 4 sets", Expected(cut));
        Assert.Equal(6, (await Workouts.GetSetsAsync(workout.Id)).Count);
    }

    [Fact]
    public async Task ExpectedSets_FinishingWithFewerSets_IsNotBlocked()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        LogSet(cut, "40", "8");

        cut.Find("[data-testid=finish-workout]").Click();

        Assert.Null(await Workouts.GetActiveAsync());
    }

    [Fact]
    public async Task ExpectedSets_NotShownForAddedOrSwappedInExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        Assert.Equal("0 / 3 sets", Expected(cut));

        cut.Find("[data-testid=swap-exercise]").Click();
        Pick(cut, "Push-Up");
        Assert.Empty(cut.FindAll("[data-testid=expected-sets]"));

        OpenList(cut);
        cut.Find("[data-testid=add-exercise]").Click();
        Pick(cut, "Barbell Squat");
        Assert.Equal("Barbell Squat", Current(cut));
        Assert.Empty(cut.FindAll("[data-testid=expected-sets]"));
    }

    [Fact]
    public async Task PlanWorkout_ShowsOnlyFirstExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        Assert.Single(cut.FindAll("[data-testid=exercise-card]"));
        Assert.Equal("Machine Incline Chest Press", Current(cut));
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
        Assert.Equal("Machine Incline Chest Press", Current(cut));
    }

    [Fact]
    public async Task SwipeAtEnds_DoesNothing()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        Drag(cut, 100);
        Assert.Equal("Machine Incline Chest Press", Current(cut));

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

        Assert.Equal("Machine Incline Chest Press", Current(cut));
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

        Assert.Equal("Machine Incline Chest Press", Current(cut));
    }

    [Fact]
    public async Task ShowsThreeRecentSets_NewestFirst()
    {
        var press = ExerciseId("Machine Incline Chest Press");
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
        Assert.Equal(["80 kg × 7", "80 kg × 8", "60 kg × 12 W"], lines.Select(l => l.Replace(',', '.')));
    }

    [Fact]
    public async Task RecentSets_Bodyweight_ShowsEverySetOfLastWorkout()
    {
        var dip = ExerciseId("Dip");
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(past.Id, dip, 0, 10, true);
        await Workouts.AddSetAsync(past.Id, dip, 10, 8, false);
        await Workouts.AddSetAsync(past.Id, dip, 10, 6, false);
        await Workouts.StartAsync(await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Dips", ExerciseIds = [dip] }));

        var cut = Render<WorkoutPage>();

        var lines = cut.FindAll("[data-testid=recent-set]").Select(e => e.TextContent.Trim().Split(" · ")[1]).ToList();
        Assert.Equal(["BW + 10 kg × 6", "BW + 10 kg × 8", "BW × 10 W"], lines);
    }

    [Fact]
    public async Task RecentSets_LinkToAllLogs_FromWorkout()
    {
        var press = ExerciseId("Machine Incline Chest Press");
        var past = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-3));
        await Workouts.AddSetAsync(past.Id, press, 80, 8, false);
        await StartChestDay();

        var cut = Render<WorkoutPage>();

        Assert.Equal($"exercises/{press}/log?from=workout", cut.Find("[data-testid=all-logs]").GetAttribute("href"));
    }

    [Fact]
    public async Task ExerciseQuery_OpensThatExercise()
    {
        await StartChestDay();
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/?exercise={ExerciseId("Cable Chest Press")}");

        var cut = Render<WorkoutPage>();

        Assert.Equal("Cable Chest Press", Current(cut));
    }

    [Fact]
    public async Task TodaysSets_ThenInput_ThenRecentSets()
    {
        var press = ExerciseId("Machine Incline Chest Press");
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

    private static List<string> ListNames(IRenderedComponent<WorkoutPage> cut) =>
        cut.FindAll("[data-testid=list-item]").Select(e => e.Children[1].TextContent.Trim()).ToList();

    private static AngleSharp.Dom.IElement Row(IRenderedComponent<WorkoutPage> cut, int index) =>
        cut.FindAll("[data-testid=list-row]")[index];

    [Fact]
    public async Task ExercisePanel_UsesSharedList()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        LogSet(cut, "50", "10");
        OpenList(cut);

        var rows = cut.FindAll("[data-testid=list-rows] [data-testid=list-row]");
        Assert.All(rows, r => Assert.Contains("h-14", r.ClassList));
        Assert.Null(rows[0].QuerySelector("[data-testid=remove-from-list]"));
        var remove = rows[1].QuerySelector("[data-testid=remove-from-list]")!;
        Assert.Contains("size-11", remove.ClassList);
        Assert.Contains("text-stone-500", remove.ClassList);
        Assert.Contains("active:bg-stone-800", remove.ClassList);
    }

    [Fact]
    public async Task List_SlidesUpFromTheBottom()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        Assert.Contains("animate-slide-up", cut.Find("[data-testid=exercise-list]").ClassList);
    }

    private static void DragRow(IRenderedComponent<WorkoutPage> cut, int row, double dy, bool release = true)
    {
        Row(cut, row).QuerySelector("[data-testid=drag-handle]")!.PointerDown(new PointerEventArgs { ClientY = 100, PointerId = 1 });
        cut.Find("[data-testid=list-rows]").PointerMove(new PointerEventArgs { ClientY = 100 + dy, PointerId = 1 });
        if (release) cut.Find("[data-testid=list-rows]").PointerUp(new PointerEventArgs { ClientY = 100 + dy, PointerId = 1 });
    }

    [Fact]
    public async Task List_DragDown_Reorders_AndKeepsCurrentExercise()
    {
        var w = await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        DragRow(cut, 0, 120);

        Assert.Equal(["Dumbbell Fly", "Cable Chest Press", "Machine Incline Chest Press"], ListNames(cut));
        Assert.Equal(ExerciseId("Machine Incline Chest Press"), (await Workouts.GetActiveAsync())!.ExerciseIds[2]);
        cut.Find("[data-testid=close-list]").Click();
        Assert.Equal("Machine Incline Chest Press", Current(cut));
        Assert.Equal("3 of 3", cut.Find("[data-testid=focus-position]").TextContent.Trim());
    }

    [Fact]
    public async Task List_DragUp_Reorders()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        DragRow(cut, 2, -60);

        Assert.Equal(["Machine Incline Chest Press", "Cable Chest Press", "Dumbbell Fly"], ListNames(cut));
    }

    [Fact]
    public async Task List_WhileDragging_ShowsNewOrder_ButSavesOnlyOnRelease()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        DragRow(cut, 0, 60, release: false);

        Assert.Equal(["Dumbbell Fly", "Machine Incline Chest Press", "Cable Chest Press"], ListNames(cut));
        Assert.Equal(ExerciseId("Machine Incline Chest Press"), (await Workouts.GetActiveAsync())!.ExerciseIds[0]);
    }

    [Fact]
    public async Task List_HasDragHandles_NoArrows()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        Assert.Equal(3, cut.FindAll("[data-testid=drag-handle]").Count);
        Assert.Empty(cut.FindAll("[data-testid=move-up]"));
        Assert.Empty(cut.FindAll("[data-testid=move-down]"));
    }

    [Fact]
    public async Task List_AddButton_IsOutsideTheScrollingRows()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        Assert.Empty(cut.FindAll("[data-testid=list-rows] [data-testid=add-exercise]"));
        Assert.NotNull(cut.Find("[data-testid=exercise-list] [data-testid=add-exercise]"));
    }

    [Fact]
    public async Task SwipeUpOnHandle_OpensList()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        cut.Find("[data-testid=panel-handle]").PointerDown(new PointerEventArgs { ClientX = 200, ClientY = 700 });
        cut.Find("[data-testid=panel-handle]").PointerUp(new PointerEventArgs { ClientX = 205, ClientY = 640 });

        Assert.NotNull(cut.Find("[data-testid=exercise-list]"));
    }

    [Fact]
    public async Task SwipeDownOnHandle_DoesNotOpenList()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        cut.Find("[data-testid=panel-handle]").PointerDown(new PointerEventArgs { ClientX = 200, ClientY = 640 });
        cut.Find("[data-testid=panel-handle]").PointerUp(new PointerEventArgs { ClientX = 200, ClientY = 700 });

        Assert.Empty(cut.FindAll("[data-testid=exercise-list]"));
    }

    [Fact]
    public async Task Handle_ShowsOnlyOnTouchScreens()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        var classes = cut.Find("[data-testid=panel-handle]").ClassList;
        Assert.Contains("hidden", classes);
        Assert.Contains("pointer-coarse:flex", classes);
    }

    [Fact]
    public async Task TapOnHandle_OpensList()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();

        cut.Find("[data-testid=panel-handle]").Click();

        Assert.NotNull(cut.Find("[data-testid=exercise-list]"));
    }

    [Fact]
    public async Task List_Remove_OnlyForExercisesWithoutSets()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        LogSet(cut, "50", "10");
        OpenList(cut);

        Assert.Null(Row(cut, 0).QuerySelector("[data-testid=remove-from-list]"));
        Assert.NotNull(Row(cut, 1).QuerySelector("[data-testid=remove-from-list]"));
    }

    [Fact]
    public async Task List_RemoveOther_KeepsCurrentExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        Drag(cut, -100);
        OpenList(cut);

        Row(cut, 0).QuerySelector("[data-testid=remove-from-list]")!.Click();

        Assert.Equal(["Dumbbell Fly", "Cable Chest Press"], ListNames(cut));
        Assert.Equal("Dumbbell Fly", Current(cut));
    }

    [Fact]
    public async Task List_RemoveCurrent_ShowsTheOneTakingItsPlace()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        Row(cut, 0).QuerySelector("[data-testid=remove-from-list]")!.Click();

        Assert.Equal("Dumbbell Fly", Current(cut));
    }

    [Fact]
    public async Task AddFromList_JumpsToAddedExercise()
    {
        await StartChestDay();
        var cut = Render<WorkoutPage>();
        OpenList(cut);

        cut.Find("[data-testid=exercise-list] [data-testid=add-exercise]").Click();
        Pick(cut, "Barbell Bench Press");

        Assert.Equal("Barbell Bench Press", Current(cut));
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
        await Workouts.AddExerciseAsync(w.Id, ExerciseId("Barbell Squat"));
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
        Pick(cut, "Dumbbell Incline Bench Press");

        Assert.Equal("Dumbbell Incline Bench Press", Current(cut));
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
