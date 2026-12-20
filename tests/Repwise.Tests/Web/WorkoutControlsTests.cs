using Bunit;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>The ⋯ menu on logged sets, and cancel/finish being reachable at any point.</summary>
public class WorkoutControlsTests : AppTestContext
{
    private async Task<IRenderedComponent<WorkoutPage>> WorkoutWithBench(int sets)
    {
        var w = await Workouts.StartAsync();
        await Workouts.AddExerciseAsync(w.Id, ExerciseId("Barbell Bench Press"));
        for (var i = 0; i < sets; i++) await Workouts.AddSetAsync(w.Id, ExerciseId("Barbell Bench Press"), 80, 8, false);
        return Render<WorkoutPage>();
    }

    [Fact]
    public async Task SetMenu_IsClosedUntilTapped()
    {
        var cut = await WorkoutWithBench(1);
        Assert.Empty(cut.FindAll("[data-testid=set-update]"));

        cut.Find("[data-testid=set-menu]").Click();

        Assert.NotNull(cut.Find("[data-testid=set-update]"));
        Assert.NotNull(cut.Find("[data-testid=set-remove]"));
    }

    [Fact]
    public async Task SetMenu_Update_EditsTheSet()
    {
        var cut = await WorkoutWithBench(1);

        cut.Find("[data-testid=set-menu]").Click();
        cut.Find("[data-testid=set-update]").Click();
        cut.Find("[data-testid=reps-input]").Input("10");
        cut.Find("[data-testid=log-set]").Click();

        var active = await Workouts.GetActiveAsync();
        Assert.Equal(10, Assert.Single(await Workouts.GetSetsAsync(active!.Id)).Reps);
    }

    [Fact]
    public async Task SetMenu_Remove_DeletesTheSet()
    {
        var cut = await WorkoutWithBench(2);

        cut.FindAll("[data-testid=set-menu]")[0].Click();
        cut.Find("[data-testid=set-remove]").Click();

        var active = await Workouts.GetActiveAsync();
        Assert.Single(await Workouts.GetSetsAsync(active!.Id));
        Assert.Single(cut.FindAll("[data-testid=logged-set]"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task FinishAndCancel_AreBothShown(int sets)
    {
        var cut = await WorkoutWithBench(sets);

        Assert.Equal("Finish workout", cut.Find("[data-testid=finish-workout]").TextContent.Trim());
        Assert.Equal("Cancel workout", cut.Find("[data-testid=cancel-workout]").TextContent.Trim());
    }

    [Fact]
    public async Task Cancel_WithoutSets_DiscardsAtOnce()
    {
        var cut = await WorkoutWithBench(0);

        cut.Find("[data-testid=cancel-workout]").Click();

        cut.WaitForElement("[data-testid=start-workout]");
        Assert.Empty(await Workouts.GetAllAsync());
    }

    [Fact]
    public async Task Cancel_WithSets_AsksForASecondTap_ThenDiscards()
    {
        var cut = await WorkoutWithBench(2);

        cut.Find("[data-testid=cancel-workout]").Click();

        Assert.Equal("Tap again to discard 2 sets", cut.Find("[data-testid=cancel-workout]").TextContent.Trim());
        Assert.NotNull(await Workouts.GetActiveAsync());

        cut.Find("[data-testid=cancel-workout]").Click();

        cut.WaitForElement("[data-testid=start-workout]");
        Assert.Empty(await Workouts.GetAllAsync());
        Assert.Empty(await Workouts.GetAllSetsAsync());
    }

    [Fact]
    public async Task Cancel_AfterFirstTap_LoggingASet_NeedsFreshConfirm()
    {
        var cut = await WorkoutWithBench(1);
        cut.Find("[data-testid=cancel-workout]").Click();

        cut.Find("[data-testid=weight-input]").Input("80");
        cut.Find("[data-testid=reps-input]").Input("8");
        cut.Find("[data-testid=log-set]").Click();

        Assert.Equal("Cancel workout", cut.Find("[data-testid=cancel-workout]").TextContent.Trim());
    }

    [Fact]
    public async Task Finish_WithSets_ShowsSummary()
    {
        var cut = await WorkoutWithBench(1);

        cut.Find("[data-testid=finish-workout]").Click();

        cut.WaitForElement("[data-testid=summary]");
    }
}
