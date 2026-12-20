using AngleSharp.Dom;
using Bunit;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>Workouts started from a plan: changes stay in the workout and show up afterwards.</summary>
public class PlanWorkoutTests : AppTestContext
{
    private async Task<WorkoutPlan> ChestDay() => await Plans.SaveAsync(new WorkoutPlan
    {
        Id = Guid.NewGuid(),
        Name = "Chest day",
        ExerciseIds = [ExerciseId("Machine Incline Chest Press"), ExerciseId("Dumbbell Fly"), ExerciseId("Cable Chest Press")],
    });

    private static string ListName(IElement item) => item.Children[1].TextContent.Trim();

    /// <summary>The card for <paramref name="name"/>; on the one-at-a-time workout screen, jumps to it through the list first.</summary>
    private static IElement Card<T>(IRenderedComponent<T> cut, string name) where T : Microsoft.AspNetCore.Components.IComponent
    {
        bool Shown() => cut.FindAll("[data-testid=exercise-card]").Any(c => c.QuerySelector("a")!.TextContent.Trim() == name);
        if (!Shown() && cut.FindAll("[data-testid=exercise-list-button]").Count > 0)
        {
            cut.Find("[data-testid=exercise-list-button]").Click();
            cut.FindAll("[data-testid=list-item]").Single(e => ListName(e) == name).Click();
        }
        return cut.FindAll("[data-testid=exercise-card]").Single(c => c.QuerySelector("a")!.TextContent.Trim() == name);
    }

    private static List<string> Names<T>(IRenderedComponent<T> cut) where T : Microsoft.AspNetCore.Components.IComponent
    {
        if (cut.FindAll("[data-testid=exercise-list-button]").Count == 0)
            return cut.FindAll("[data-testid=exercise-card]").Select(c => c.QuerySelector("a")!.TextContent.Trim()).ToList();

        cut.Find("[data-testid=exercise-list-button]").Click();
        var names = cut.FindAll("[data-testid=list-item]").Select(ListName).ToList();
        cut.Find("[data-testid=close-list]").Click();
        return names;
    }

    private static void Pick<T>(IRenderedComponent<T> cut, string exercise) where T : Microsoft.AspNetCore.Components.IComponent
    {
        cut.Find("[data-testid=picker-search]").Input(exercise);
        cut.FindAll("[data-testid=picker-item]").First(e => e.TextContent.Trim() == exercise).Click();
    }

    private static void LogOn<T>(IRenderedComponent<T> cut, string exercise, string weight, string reps) where T : Microsoft.AspNetCore.Components.IComponent
    {
        Card(cut, exercise).QuerySelector("[data-testid=weight-input]")!.Input(weight);
        Card(cut, exercise).QuerySelector("[data-testid=reps-input]")!.Input(reps);
        Card(cut, exercise).QuerySelector("[data-testid=log-set]")!.Click();
    }

    [Fact]
    public async Task AddedExercise_SurvivesReload()
    {
        var cut = Render<WorkoutPage>();
        cut.Find("[data-testid=start-workout]").Click();
        cut.Find("[data-testid=add-exercise]").Click();
        Pick(cut, "Barbell Bench Press");
        await DisposeComponentsAsync();

        var again = Render<WorkoutPage>();

        Assert.Equal(["Barbell Bench Press"], Names(again));
    }

    [Fact]
    public async Task Swap_ReplacesUnloggedCard_AndLeavesPlanAlone()
    {
        var plan = await ChestDay();
        await Workouts.StartAsync(plan);
        var cut = Render<WorkoutPage>();

        Card(cut, "Machine Incline Chest Press").QuerySelector("[data-testid=swap-exercise]")!.Click();
        Pick(cut, "Dumbbell Incline Bench Press");

        Assert.Equal(["Dumbbell Incline Bench Press", "Dumbbell Fly", "Cable Chest Press"], Names(cut));
        Assert.Equal(plan.ExerciseIds, (await Plans.GetAsync(plan.Id))!.ExerciseIds);
    }

    [Fact]
    public async Task LoggedCard_HasNoSwapOrRemove()
    {
        await Workouts.StartAsync(await ChestDay());
        var cut = Render<WorkoutPage>();

        LogOn(cut, "Dumbbell Fly", "14", "10");

        Assert.Null(Card(cut, "Dumbbell Fly").QuerySelector("[data-testid=swap-exercise]"));
        Assert.Null(Card(cut, "Dumbbell Fly").QuerySelector("[data-testid=remove-exercise]"));
        Assert.NotNull(Card(cut, "Cable Chest Press").QuerySelector("[data-testid=remove-exercise]"));
    }

    [Fact]
    public async Task Remove_TakesCardAway()
    {
        await Workouts.StartAsync(await ChestDay());
        var cut = Render<WorkoutPage>();

        Card(cut, "Dumbbell Fly").QuerySelector("[data-testid=remove-exercise]")!.Click();

        Assert.Equal(["Machine Incline Chest Press", "Cable Chest Press"], Names(cut));
    }

    [Fact]
    public async Task FinishedPlanWorkout_ShowsDoneOrder_NotInPlan_AndSkipped()
    {
        var w = await Workouts.StartAsync(await ChestDay());
        var page = Render<WorkoutPage>();
        Card(page, "Machine Incline Chest Press").QuerySelector("[data-testid=swap-exercise]")!.Click();
        Pick(page, "Dumbbell Incline Bench Press");
        LogOn(page, "Dumbbell Fly", "14", "10");
        LogOn(page, "Dumbbell Incline Bench Press", "30", "8");
        await Workouts.FinishAsync(w.Id);

        var cut = Render<WorkoutDetail>(p => p.Add(x => x.Id, w.Id));

        Assert.Equal(["Dumbbell Fly", "Dumbbell Incline Bench Press"], Names(cut));
        Assert.Null(Card(cut, "Dumbbell Fly").QuerySelector("[data-testid=not-in-plan]"));
        Assert.NotNull(Card(cut, "Dumbbell Incline Bench Press").QuerySelector("[data-testid=not-in-plan]"));
        Assert.Equal("Skipped: Machine Incline Chest Press, Cable Chest Press", cut.Find("[data-testid=skipped]").TextContent.Trim());
        Assert.Equal("Chest day", cut.Find("[data-testid=plan-name]").TextContent.Trim());
    }

    [Fact]
    public async Task RenamingPlanLater_KeepsWorkoutPlanName()
    {
        var plan = await ChestDay();
        var w = await Workouts.StartAsync(plan);
        await Workouts.AddSetAsync(w.Id, ExerciseId("Dumbbell Fly"), 14, 10, false);
        await Workouts.FinishAsync(w.Id);
        await Plans.SaveAsync(plan with { Name = "Push day" });

        var cut = Render<History>();

        Assert.Equal("Chest day", cut.Find("[data-testid=history-plan]").TextContent.Trim());
    }

    [Fact]
    public async Task SaveDetails_KeepsExerciseList()
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-1));
        var cut = Render<WorkoutDetail>(p => p.Add(x => x.Id, w.Id));
        cut.Find("[data-testid=add-exercise]").Click();
        Pick(cut, "Barbell Squat");

        cut.Find("[data-testid=workout-notes]").Change("legs");
        cut.Find("[data-testid=save-workout]").Click();

        var saved = (await Workouts.GetAllAsync()).Single();
        Assert.Equal([ExerciseId("Barbell Squat")], saved.ExerciseIds);
        Assert.Equal("legs", saved.Notes);
    }

    private async Task<Workout> FinishedChestDay_WithOnlyDumbbellFly()
    {
        var w = await Workouts.StartAsync(await ChestDay());
        await Workouts.AddSetAsync(w.Id, ExerciseId("Dumbbell Fly"), 14, 10, false);
        return await Workouts.FinishAsync(w.Id);
    }

    [Fact]
    public async Task PastWorkout_AddSkippedPlannedExercise_ShowsCardToLog()
    {
        var w = await FinishedChestDay_WithOnlyDumbbellFly();
        var cut = Render<WorkoutDetail>(p => p.Add(x => x.Id, w.Id));

        cut.Find("[data-testid=add-exercise]").Click();
        Pick(cut, "Cable Chest Press");
        Assert.Equal(["Dumbbell Fly", "Cable Chest Press"], Names(cut));
        Assert.Equal("Skipped: Machine Incline Chest Press", cut.Find("[data-testid=skipped]").TextContent.Trim());

        LogOn(cut, "Cable Chest Press", "40", "10");
        Assert.Single(await Workouts.GetSetsAsync(w.Id), s => s.ExerciseId == ExerciseId("Cable Chest Press"));
    }

    [Fact]
    public async Task PastWorkout_DeleteLastSet_KeepsCard()
    {
        var w = await FinishedChestDay_WithOnlyDumbbellFly();
        var cut = Render<WorkoutDetail>(p => p.Add(x => x.Id, w.Id));

        Card(cut, "Dumbbell Fly").QuerySelector("[data-testid=set-menu]")!.Click();
        cut.Find("[data-testid=set-remove]").Click();

        Assert.Empty(await Workouts.GetSetsAsync(w.Id));
        Assert.Equal(["Dumbbell Fly"], Names(cut));
    }
}
