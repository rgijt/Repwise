using Microsoft.AspNetCore.Components.Web;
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

    /// <summary>Drags a row by its handle, the way the workout's exercise panel is reordered.</summary>
    private static void DragRow(IRenderedComponent<PlanEdit> cut, int row, double dy, bool release = true)
    {
        cut.FindAll("[data-testid=plan-exercise]")[row].QuerySelector("[data-testid=drag-handle]")!.PointerDown(new PointerEventArgs { ClientY = 100, PointerId = 1 });
        cut.Find("[data-testid=plan-exercises]").PointerMove(new PointerEventArgs { ClientY = 100 + dy, PointerId = 1 });
        if (release) cut.Find("[data-testid=plan-exercises]").PointerUp(new PointerEventArgs { ClientY = 100 + dy, PointerId = 1 });
    }

    private static List<string> Rows(IRenderedComponent<PlanEdit> cut) =>
        cut.FindAll("[data-testid=plan-exercise] [data-testid=plan-exercise-name]").Select(e => e.TextContent.Trim()).ToList();

    [Fact]
    public async Task NewPlan_SaveCreatesPlanInOrder()
    {
        var cut = Render<PlanEdit>();

        cut.Find("[data-testid=plan-name]").Change("Chest day");
        Add(cut, "Machine Incline Chest Press");
        Add(cut, "Dumbbell Fly");
        Add(cut, "Dumbbell Fly");
        cut.Find("[data-testid=save-plan]").Click();

        var plan = Assert.Single(await Plans.GetAllAsync());
        Assert.Equal("Chest day", plan.Name);
        Assert.Equal([ExerciseId("Machine Incline Chest Press"), ExerciseId("Dumbbell Fly")], plan.ExerciseIds);
        Assert.EndsWith("/library", Uri);
    }

    private static string[] SetValues(IRenderedComponent<PlanEdit> cut) =>
        cut.FindAll("[data-testid=plan-exercise-sets]").Select(e => e.GetAttribute("value") ?? "").ToArray();

    [Fact]
    public async Task Sets_DefaultThree_SelectedNumberSavedAndShownAgain()
    {
        var plan = await Saved("Back", "Barbell Row", "Cable Lat Pulldown");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));
        Assert.Equal(["3", "3"], SetValues(cut));
        Assert.Equal(10, cut.FindAll("[data-testid=plan-exercise-sets]")[0].QuerySelectorAll("option").Length);

        cut.FindAll("[data-testid=plan-exercise-sets]")[1].Change("4");
        cut.Find("[data-testid=save-plan]").Click();

        Assert.Equal(4, (await Plans.GetAsync(plan.Id))!.SetsFor(ExerciseId("Cable Lat Pulldown")));
        Assert.Equal(["3", "4"], SetValues(Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id))));
    }

    [Fact]
    public async Task Sets_FollowTheirExercise_WhenReorderedOrRemoved()
    {
        var plan = await Saved("Back", "Barbell Row", "Cable Lat Pulldown");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));
        cut.FindAll("[data-testid=plan-exercise-sets]")[0].Change("5");

        DragRow(cut, 0, 60);
        Assert.Equal(["3", "5"], SetValues(cut));
        cut.FindAll("[data-testid=remove-plan-exercise]")[0].Click();
        Assert.Equal(["5"], SetValues(cut));
    }

    [Fact]
    public async Task DragHandles_Reorder()
    {
        var plan = await Saved("Back", "Barbell Row", "Cable Lat Pulldown", "Rope Cable Face Pull");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));

        Assert.Equal(3, cut.FindAll("[data-testid=drag-handle]").Count);
        Assert.Empty(cut.FindAll("[data-testid=move-up]"));
        Assert.Empty(cut.FindAll("[data-testid=move-down]"));

        DragRow(cut, 2, -60);
        Assert.Equal(["Barbell Row", "Rope Cable Face Pull", "Cable Lat Pulldown"], Rows(cut));
        DragRow(cut, 0, 60);
        Assert.Equal(["Rope Cable Face Pull", "Barbell Row", "Cable Lat Pulldown"], Rows(cut));
        cut.FindAll("[data-testid=plan-exercise]")[1].QuerySelector("[data-testid=remove-plan-exercise]")!.Click();
        Assert.Equal(["Rope Cable Face Pull", "Cable Lat Pulldown"], Rows(cut));

        cut.Find("[data-testid=save-plan]").Click();
        Assert.Equal([ExerciseId("Rope Cable Face Pull"), ExerciseId("Cable Lat Pulldown")], (await Plans.GetAsync(plan.Id))!.ExerciseIds);
    }

    [Fact]
    public async Task EmptyName_ShowsError_SavesNothing()
    {
        var cut = Render<PlanEdit>();
        Add(cut, "Barbell Squat");

        cut.Find("[data-testid=save-plan]").Click();

        Assert.Equal("Give the plan a name.", cut.Find("[data-testid=plan-error]").TextContent.Trim());
        Assert.Empty(await Plans.GetAllAsync(includeArchived: true));
    }

    [Fact]
    public async Task Archive_ThenRestore()
    {
        var plan = await Saved("Old split", "Barbell Squat");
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
        var plan = await Saved("Legs", "Barbell Squat");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));

        cut.Find("[data-testid=delete-plan]").Click();
        Assert.NotNull(await Plans.GetAsync(plan.Id));
        Assert.Contains("Tap again to delete this plan", cut.Find("[data-testid=delete-plan]").TextContent);

        cut.Find("[data-testid=delete-plan]").Click();
        Assert.Null(await Plans.GetAsync(plan.Id));
        Assert.EndsWith("/library", Uri);
    }

    [Fact]
    public async Task Drag_ShowsNewOrderWhileDragging_AndCancelKeepsOrder()
    {
        var plan = await Saved("Back", "Barbell Row", "Cable Lat Pulldown", "Rope Cable Face Pull");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));

        DragRow(cut, 0, 120, release: false);
        Assert.Equal(["Cable Lat Pulldown", "Rope Cable Face Pull", "Barbell Row"], Rows(cut));
        Assert.Contains("translateY", cut.FindAll("[data-testid=plan-exercise]")[2].GetAttribute("style"));

        cut.Find("[data-testid=plan-exercises]").PointerCancel(new PointerEventArgs { PointerId = 1 });
        Assert.Equal(["Barbell Row", "Cable Lat Pulldown", "Rope Cable Face Pull"], Rows(cut));
    }

    [Fact]
    public async Task UnsavedEdits_DoNotChangePlan()
    {
        var plan = await Saved("Back", "Barbell Row", "Cable Lat Pulldown");
        var cut = Render<PlanEdit>(p => p.Add(x => x.Id, plan.Id));

        DragRow(cut, 1, -60);
        cut.Find("[data-testid=plan-name]").Change("Changed");

        var stored = (await Plans.GetAsync(plan.Id))!;
        Assert.Equal("Back", stored.Name);
        Assert.Equal(plan.ExerciseIds, stored.ExerciseIds);
    }

    [Fact]
    public async Task Library_ListsPlansAndArchivedGroup()
    {
        var active = await Saved("Chest day", "Dumbbell Fly", "Cable Chest Press");
        var old = await Plans.SaveAsync((await Saved("Old split", "Barbell Squat")) with { IsArchived = true });

        Services.GetRequiredService<NavigationManager>().NavigateTo("library?tab=plans");
        var cut = Render<Library>();

        var rows = cut.FindAll("[data-testid=plan-row]");
        Assert.Equal(2, rows.Count);
        Assert.Equal($"library/plans/{active.Id}", rows[0].GetAttribute("href"));
        Assert.Contains("2 exercises", rows[0].TextContent);
        var archived = cut.Find("[data-testid=archived-plans]");
        Assert.Contains("Old split", archived.TextContent);
        Assert.DoesNotContain("Chest day", archived.TextContent);
        Assert.Equal("library/plans/new", cut.Find("[data-testid=new-plan]").GetAttribute("href"));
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

        cut.WaitForState(() => Uri.EndsWith("/library"));
        Assert.Single(await Plans.GetAllAsync());
    }

    [Fact]
    public void Picker_SearchHammerCurl_ShowsFamilyHeaderAndSixItems()
    {
        var cut = Render<PlanEdit>();
        cut.Find("[data-testid=add-plan-exercise]").Click();
        cut.Find("[data-testid=picker-search]").Input("Hammer Curl");

        Assert.Equal("Hammer Curl", Assert.Single(cut.FindAll("[data-testid=picker-family-header]")).TextContent.Trim());
        Assert.Equal(6, cut.FindAll("[data-testid=picker-item]").Count);
    }

    [Fact]
    public void Picker_Browse_TapFamily_ExpandsVariations_ThenPicks()
    {
        var cut = Render<PlanEdit>();
        cut.Find("[data-testid=add-plan-exercise]").Click();

        var family = cut.FindAll("[data-testid=picker-family]").First(e => e.TextContent.Contains("Hammer Curl"));
        Assert.DoesNotContain(cut.FindAll("[data-testid=picker-item]"), e => e.TextContent.Trim() == "Rope Cable Hammer Curl");
        family.Click();
        cut.FindAll("[data-testid=picker-item]").First(e => e.TextContent.Trim() == "Rope Cable Hammer Curl").Click();
        cut.Find("[data-testid=save-plan]");

        Assert.Equal(["Rope Cable Hammer Curl"], Rows(cut));
    }

    [Fact]
    public void Picker_SingleVariationFamily_PicksDirectly()
    {
        var cut = Render<PlanEdit>();
        cut.Find("[data-testid=add-plan-exercise]").Click();

        cut.FindAll("[data-testid=picker-item]").First(e => e.TextContent.Trim() == "Push-Up").Click();

        Assert.Equal(["Push-Up"], Rows(cut));
    }
}
