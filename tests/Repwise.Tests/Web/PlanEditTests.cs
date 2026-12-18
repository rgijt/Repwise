using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class PlanEditTests : AppTestContext
{
    private string Uri => Services.GetRequiredService<NavigationManager>().Uri;

    private Task<WorkoutPlan> Saved(string name, params string[] exercises) => Plans.SaveAsync(new WorkoutPlan
    {
        Id = Guid.NewGuid(), Name = name, ExerciseIds = exercises.Select(ExerciseId).ToList(),
    });

    private static void Add(IRenderedComponent<PlanEdit> cut, string exercise)
    {
        cut.Find("[data-testid=add-plan-exercise]").Click();
        cut.Find("[data-testid=picker-search]").Input(exercise);
        cut.FindAll("[data-testid=picker-item]").First(e => e.TextContent.Trim() == exercise).Click();
    }

    private static List<string> Rows(IRenderedComponent<PlanEdit> cut) =>
        cut.FindAll("[data-testid=plan-exercise] [data-testid=plan-exercise-name]").Select(e => e.TextContent.Trim()).ToList();

    [Fact]
    public async Task NewPlan_SaveCreatesPlanInOrder()
    {
        var cut = Render<PlanEdit>();

        cut.Find("[data-testid=plan-name]").Change("Chest day");
        Add(cut, "Incline Chest Press");
        Add(cut, "Dumbbell Fly");
        Add(cut, "Dumbbell Fly");
        cut.Find("[data-testid=save-plan]").Click();

        var plan = Assert.Single(await Plans.GetAllAsync());
        Assert.Equal("Chest day", plan.Name);
        Assert.Equal([ExerciseId("Incline Chest Press"), ExerciseId("Dumbbell Fly")], plan.ExerciseIds);
        Assert.EndsWith("/settings", Uri);
    }

    [Fact]
    public async Task MoveUpDown_Reorders()
    {
        var plan = await Saved("Back", "Barbell Row", "Lat Pulldown", "Face Pull");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));

        Assert.Null(cut.FindAll("[data-testid=plan-exercise]")[0].QuerySelector("[data-testid=move-up]"));
        Assert.Null(cut.FindAll("[data-testid=plan-exercise]")[2].QuerySelector("[data-testid=move-down]"));

        cut.FindAll("[data-testid=plan-exercise]")[2].QuerySelector("[data-testid=move-up]")!.Click();
        Assert.Equal(["Barbell Row", "Face Pull", "Lat Pulldown"], Rows(cut));
        cut.FindAll("[data-testid=plan-exercise]")[0].QuerySelector("[data-testid=move-down]")!.Click();
        Assert.Equal(["Face Pull", "Barbell Row", "Lat Pulldown"], Rows(cut));
        cut.FindAll("[data-testid=plan-exercise]")[1].QuerySelector("[data-testid=remove-plan-exercise]")!.Click();
        Assert.Equal(["Face Pull", "Lat Pulldown"], Rows(cut));

        cut.Find("[data-testid=save-plan]").Click();
        Assert.Equal([ExerciseId("Face Pull"), ExerciseId("Lat Pulldown")], (await Plans.GetAsync(plan.Id))!.ExerciseIds);
    }

    [Fact]
    public async Task EmptyName_ShowsError_SavesNothing()
    {
        var cut = Render<PlanEdit>();
        Add(cut, "Squat");

        cut.Find("[data-testid=save-plan]").Click();

        Assert.Equal("Give the plan a name.", cut.Find("[data-testid=plan-error]").TextContent.Trim());
        Assert.Empty(await Plans.GetAllAsync(includeArchived: true));
    }

    [Fact]
    public async Task Archive_ThenRestore()
    {
        var plan = await Saved("Old split", "Squat");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));

        cut.Find("[data-testid=archive-plan]").Click();
        Assert.Empty(await Plans.GetAllAsync());
        Assert.Contains("Restore", cut.Find("[data-testid=archive-plan]").TextContent);

        cut.Find("[data-testid=archive-plan]").Click();
        Assert.Single(await Plans.GetAllAsync());
    }

    [Fact]
    public async Task Delete_NeedsTwoTaps()
    {
        var plan = await Saved("Legs", "Squat");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));

        cut.Find("[data-testid=delete-plan]").Click();
        Assert.NotNull(await Plans.GetAsync(plan.Id));
        Assert.Contains("Tap again to delete this plan", cut.Find("[data-testid=delete-plan]").TextContent);

        cut.Find("[data-testid=delete-plan]").Click();
        Assert.Null(await Plans.GetAsync(plan.Id));
        Assert.EndsWith("/settings", Uri);
    }

    [Fact]
    public async Task UnsavedEdits_DoNotChangePlan()
    {
        var plan = await Saved("Back", "Barbell Row", "Lat Pulldown");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));

        cut.FindAll("[data-testid=plan-exercise]")[1].QuerySelector("[data-testid=move-up]")!.Click();
        cut.Find("[data-testid=plan-name]").Change("Changed");

        var stored = (await Plans.GetAsync(plan.Id))!;
        Assert.Equal("Back", stored.Name);
        Assert.Equal(plan.ExerciseIds, stored.ExerciseIds);
    }

    [Fact]
    public async Task Settings_ListsPlansAndArchivedGroup()
    {
        var active = await Saved("Chest day", "Dumbbell Fly", "Cable Chest Press");
        var old = await Plans.SaveAsync((await Saved("Old split", "Squat")) with { IsArchived = true });

        var cut = Render<Settings>();

        var rows = cut.FindAll("[data-testid=plan-row]");
        Assert.Equal(2, rows.Count);
        Assert.Equal($"settings/plans/{active.Id}", rows[0].GetAttribute("href"));
        Assert.Contains("2 exercises", rows[0].TextContent);
        var archived = cut.Find("[data-testid=archived-plans]");
        Assert.Contains("Old split", archived.TextContent);
        Assert.DoesNotContain("Chest day", archived.TextContent);
        Assert.Equal("settings/plans/new", cut.Find("[data-testid=new-plan]").GetAttribute("href"));
    }

    [Fact]
    public async Task NewPlan_DoubleTapSave_CreatesOnePlan()
    {
        var cut = Render<PlanEdit>();
        cut.Find("[data-testid=plan-name]").Change("Chest day");
        Add(cut, "Dumbbell Fly");
        Store.Hold();

        cut.Find("[data-testid=save-plan]").Click();
        cut.Find("[data-testid=save-plan]").Click();
        Store.Release();

        cut.WaitForState(() => Uri.EndsWith("/settings"));
        Assert.Single(await Plans.GetAllAsync());
    }
}
