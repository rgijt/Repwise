using Microsoft.AspNetCore.Components.Web;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class RoutineEditTests : AppTestContext
{
    private string Uri => Services.GetRequiredService<NavigationManager>().Uri;
    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    private Task<WorkoutPlan> Plan(string name, bool archived = false) => Plans.SaveAsync(new WorkoutPlan
    {
        Id = Guid.NewGuid(), Name = name, IsArchived = archived, ExerciseIds = [ExerciseId("Barbell Squat")],
    });

    private Task<Routine> Saved(string name, DateOnly? start, params Guid?[] days) =>
        Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = name, StartDate = start, Days = days });

    private static void AddDay(IRenderedComponent<RoutineEdit> cut, string option)
    {
        cut.Find("[data-testid=add-day]").Click();
        cut.FindAll("[data-testid=add-day-option]").First(e => e.TextContent.Trim() == option).Click();
    }

    /// <summary>Drags a row by its handle, the way the workout's exercise panel is reordered.</summary>
    private static void DragRow(IRenderedComponent<RoutineEdit> cut, int row, double dy)
    {
        cut.FindAll("[data-testid=routine-day]")[row].QuerySelector("[data-testid=drag-handle]")!.PointerDown(new PointerEventArgs { ClientY = 100, PointerId = 1 });
        cut.Find("[data-testid=routine-days]").PointerMove(new PointerEventArgs { ClientY = 100 + dy, PointerId = 1 });
        cut.Find("[data-testid=routine-days]").PointerUp(new PointerEventArgs { ClientY = 100 + dy, PointerId = 1 });
    }

    private static List<string> Rows(IRenderedComponent<RoutineEdit> cut) =>
        cut.FindAll("[data-testid=routine-day] [data-testid=routine-day-name]").Select(e => e.TextContent.Trim()).ToList();

    [Fact]
    public async Task NewRoutine_SaveCreatesDaysInOrder()
    {
        var chest = await Plan("Chest A");
        var back = await Plan("Back A");
        var cut = Render<RoutineEdit>();

        cut.Find("[data-testid=routine-name]").Change("PPL");
        AddDay(cut, "Chest A");
        AddDay(cut, "Rest");
        AddDay(cut, "Back A");
        cut.Find("[data-testid=routine-start]").Change("2026-12-18");
        cut.Find("[data-testid=save-routine]").Click();

        var routine = Assert.Single(await Routines.GetAllAsync());
        Assert.Equal("PPL", routine.Name);
        Assert.Equal([chest.Id, null, back.Id], routine.Days);
        Assert.Equal(D(12, 18), routine.StartDate);
        Assert.Null(routine.EndDate);
        Assert.EndsWith("/settings", Uri);
    }

    [Fact]
    public async Task AddDay_OffersRestThenActivePlans()
    {
        await Plan("Chest A");
        await Plan("Old", archived: true);
        var cut = Render<RoutineEdit>();

        cut.Find("[data-testid=add-day]").Click();

        Assert.Equal(["Rest", "Chest A"], cut.FindAll("[data-testid=add-day-option]").Select(e => e.TextContent.Trim()));
    }

    [Fact]
    public async Task MoveAndRemoveDays()
    {
        var a = await Plan("A");
        var b = await Plan("B");
        var routine = await Saved("R", null, a.Id, null, b.Id);
        var cut = Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));

        Assert.Equal(["A", "Rest", "B"], Rows(cut));
        Assert.Equal(3, cut.FindAll("[data-testid=drag-handle]").Count);
        Assert.Empty(cut.FindAll("[data-testid=day-up]"));
        Assert.Empty(cut.FindAll("[data-testid=day-down]"));
        DragRow(cut, 2, -60);
        Assert.Equal(["A", "B", "Rest"], Rows(cut));
        DragRow(cut, 0, 60);
        Assert.Equal(["B", "A", "Rest"], Rows(cut));
        cut.FindAll("[data-testid=routine-day]")[2].QuerySelector("[data-testid=day-remove]")!.Click();
        Assert.Equal(["B", "A"], Rows(cut));
        cut.Find("[data-testid=save-routine]").Click();

        Assert.Equal([b.Id, a.Id], (await Routines.GetAsync(routine.Id))!.Days);
    }

    [Fact]
    public async Task Drag_RepeatedDays_MovesTheDraggedOne()
    {
        var a = await Plan("A");
        var routine = await Saved("R", null, a.Id, null, a.Id, null);
        var cut = Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));

        DragRow(cut, 3, -170);
        cut.Find("[data-testid=save-routine]").Click();

        Assert.Equal([null, a.Id, null, a.Id], (await Routines.GetAsync(routine.Id))!.Days);
    }

    [Fact]
    public async Task Save_ShowsOverlapError_AndStays()
    {
        await Saved("Strength", D(12, 1), [null]);
        var cut = Render<RoutineEdit>();
        var before = Uri;

        cut.Find("[data-testid=routine-name]").Change("Cardio");
        AddDay(cut, "Rest");
        cut.Find("[data-testid=routine-start]").Change("2027-01-01");
        cut.Find("[data-testid=save-routine]").Click();

        Assert.Equal("These dates overlap with “Strength”. Only one routine can run at a time.",
            cut.Find("[data-testid=routine-error]").TextContent.Trim());
        Assert.Equal(before, Uri);
        Assert.Single(await Routines.GetAllAsync());
    }

    [Fact]
    public async Task ClearingStartDate_MakesDraft()
    {
        var routine = await Saved("R", D(12, 1), [null]);
        var cut = Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));

        Assert.Equal("2026-12-01", cut.Find("[data-testid=routine-start]").GetAttribute("value"));
        cut.Find("[data-testid=routine-start]").Change("");
        cut.Find("[data-testid=save-routine]").Click();

        Assert.Null((await Routines.GetAsync(routine.Id))!.StartDate);
    }

    [Fact]
    public async Task EndDate_IsSaved()
    {
        var routine = await Saved("R", D(12, 1), [null]);
        var cut = Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));

        cut.Find("[data-testid=routine-end]").Change("2027-02-28");
        cut.Find("[data-testid=save-routine]").Click();

        Assert.Equal(D(2, 28, 2027), (await Routines.GetAsync(routine.Id))!.EndDate);
    }

    [Fact]
    public async Task DeletedPlanDay_IsMarked()
    {
        var gone = await Plan("Gone");
        var routine = await Saved("R", null, gone.Id, null);
        await Plans.DeleteAsync(gone.Id);

        var cut = Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));

        var row = cut.FindAll("[data-testid=routine-day]")[0];
        Assert.Equal("Plan removed", row.QuerySelector("[data-testid=routine-day-name]")!.TextContent.Trim());
        Assert.NotNull(row.QuerySelector("[data-testid=routine-day-missing]"));
        Assert.Null(cut.FindAll("[data-testid=routine-day]")[1].QuerySelector("[data-testid=routine-day-missing]"));
    }

    [Fact]
    public async Task Delete_NeedsSecondTap()
    {
        var routine = await Saved("R", null, [null]);
        var cut = Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));

        cut.Find("[data-testid=delete-routine]").Click();
        Assert.NotNull(await Routines.GetAsync(routine.Id));
        Assert.Contains("Tap again", cut.Find("[data-testid=delete-routine]").TextContent);

        cut.Find("[data-testid=delete-routine]").Click();
        Assert.Null(await Routines.GetAsync(routine.Id));
        Assert.EndsWith("/settings", Uri);
    }

    [Fact]
    public async Task EditExisting_KeepsDayChanges()
    {
        var routine = await Saved("R", D(12, 1), [null]);
        var cut = Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));
        await Routines.SkipAsync(routine.Id, D(12, 20));

        cut.Find("[data-testid=routine-name]").Change("Renamed");
        cut.Find("[data-testid=save-routine]").Click();

        var loaded = (await Routines.GetAsync(routine.Id))!;
        Assert.Equal("Renamed", loaded.Name);
        Assert.Single(loaded.Changes);
    }

    private IRenderedComponent<RoutineEdit> OpenFromOverview(Routine routine)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/settings/routines/{routine.Id}?from=overview");
        return Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));
    }

    [Fact]
    public async Task FromOverview_BackLinkAndSaveReturnToOverview()
    {
        var routine = await Saved("PPL", D(12, 18), [null]);
        var cut = OpenFromOverview(routine);

        var back = cut.Find("[data-testid=routine-back]");
        Assert.Equal($"routine/{routine.Id}", back.GetAttribute("href"));
        Assert.Equal("‹ PPL", back.TextContent.Trim());

        cut.Find("[data-testid=save-routine]").Click();

        Assert.EndsWith($"/routine/{routine.Id}", Uri);
    }

    [Fact]
    public async Task FromOverview_DeleteGoesToSettings()
    {
        var routine = await Saved("PPL", D(12, 18), [null]);
        var cut = OpenFromOverview(routine);

        cut.Find("[data-testid=delete-routine]").Click();
        cut.Find("[data-testid=delete-routine]").Click();

        Assert.EndsWith("/settings", Uri);
    }

    [Fact]
    public async Task FromSettings_BackLinkGoesToSettings()
    {
        var routine = await Saved("PPL", D(12, 18), [null]);
        var cut = Render<RoutineEdit>(p => p.Add(x => x.Id, routine.Id));

        Assert.Equal("settings", cut.Find("[data-testid=routine-back]").GetAttribute("href"));
        cut.Find("[data-testid=save-routine]").Click();
        Assert.EndsWith("/settings", Uri);
    }
}
