using Bunit;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class StartScreenTests : AppTestContext
{
    private Task<WorkoutPlan> Plan(string name, bool archived = false, params string[] exercises) => Plans.SaveAsync(new WorkoutPlan
    {
        Id = Guid.NewGuid(),
        Name = name,
        IsArchived = archived,
        ExerciseIds = exercises.Select(ExerciseId).ToList(),
    });

    [Fact]
    public async Task StartScreen_ListsActivePlansWithExercises()
    {
        await Plan("Chest day", false, "Machine Incline Chest Press", "Dumbbell Fly");
        await Plan("Old plan", true, "Barbell Squat");
        await Plan("Empty plan", false);

        var cut = Render<WorkoutPage>();

        var plans = cut.FindAll("[data-testid=start-plan]");
        var plan = Assert.Single(plans);
        Assert.Contains("Chest day", plan.TextContent);
        Assert.Contains("2 exercises", plan.TextContent);
        Assert.Equal("Empty workout", cut.Find("[data-testid=start-workout]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=plans-hint]"));
    }

    [Fact]
    public async Task StartPlan_ListsPlanInOrder_WithNothingFromBefore()
    {
        await Plan("Back", false, "Barbell Upright Row", "Barbell Row", "Cable Lat Pulldown");

        var cut = Render<WorkoutPage>();
        cut.Find("[data-testid=start-plan]").Click();

        Assert.Empty(cut.Find("[data-testid=exercise-card] header p").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=recent-set]"));
        cut.Find("[data-testid=exercise-list-button]").Click();
        Assert.Equal(["Barbell Upright Row", "Barbell Row", "Cable Lat Pulldown"], cut.FindAll("[data-testid=list-item]").Select(e => e.Children[1].TextContent.Trim()));
        Assert.Equal("Back", (await Workouts.GetActiveAsync())!.PlanName);
    }

    [Fact]
    public async Task StartPlan_DoubleTap_StartsOnce()
    {
        await Plan("Chest day", false, "Dumbbell Fly");
        var cut = Render<WorkoutPage>();
        Store.Hold();

        cut.Find("[data-testid=start-plan]").Click();
        cut.Find("[data-testid=start-plan]").Click();
        Store.Release();

        cut.WaitForElement("[data-testid=exercise-card]");
        Assert.Single(await Workouts.GetAllAsync());
    }

    [Fact]
    public void NoPlans_ShowsHintAndStartWorkout()
    {
        var cut = Render<WorkoutPage>();

        Assert.Empty(cut.FindAll("[data-testid=start-plan]"));
        Assert.Equal("Start workout", cut.Find("[data-testid=start-workout]").TextContent.Trim());
        Assert.Equal("library?tab=plans", cut.Find("[data-testid=plans-hint] a").GetAttribute("href"));
    }
}
