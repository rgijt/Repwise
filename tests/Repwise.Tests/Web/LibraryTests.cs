using Bunit;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class LibraryTests : AppTestContext
{
    [Fact]
    public async Task Library_ListsFamilies_WithVariationCount()
    {
        var bench = (await Exercises.GetAsync(ExerciseId("Barbell Bench Press")))!;
        await Exercises.SaveAsync(bench with { IsArchived = true });

        var hammerId = ExerciseId("Dumbbell Hammer Curl");
        await Exercises.SaveAsync((await Exercises.GetAsync(hammerId))! with { IsArchived = true });

        var cut = Render<Library>();

        var rows = cut.FindAll("[data-testid=family-row]");
        Assert.Equal((await Families.GetAllAsync()).Count, rows.Count);
        var hammer = rows.Single(r => r.QuerySelector("span")!.TextContent == "Hammer Curl");
        Assert.Contains("5 variations", hammer.TextContent);
        Assert.EndsWith($"library/families/{(await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl").Id}", hammer.GetAttribute("href"));
        Assert.Equal("library/families/new", cut.Find("a[href='library/families/new']").GetAttribute("href"));
    }

    [Fact]
    public async Task RemovedFamilies_ShownInRemovedSection_NotInMainList()
    {
        var hammer = (await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl");
        var used = ExerciseId("Dumbbell Hammer Curl");
        var w = await Workouts.StartAsync();
        await Workouts.AddSetAsync(w.Id, used, 10, 8, false);
        await Families.RemoveAsync(hammer.Id);
        var twist = (await Families.GetAllAsync()).Single(f => f.Name == "Russian Twist");
        await Families.RemoveAsync(twist.Id);

        var cut = Render<Library>();

        var removed = cut.Find("[data-testid=removed-families]");
        Assert.Equal("Removed exercises (1)", removed.QuerySelector("summary")!.TextContent.Trim());
        Assert.Equal("Hammer Curl", removed.QuerySelector("[data-testid=family-row] span")!.TextContent);
        var main = cut.FindAll("[data-testid=family-row]").Where(r => !removed.Contains(r)).ToList();
        Assert.DoesNotContain(main, r => r.TextContent.Contains("Hammer Curl"));
        Assert.DoesNotContain(cut.FindAll("[data-testid=family-row]"), r => r.TextContent.Contains("Russian Twist"));
        Assert.NotNull(await Exercises.GetAsync(used));
        Assert.Contains(await Workouts.GetAllSetsAsync(), s => s.ExerciseId == used);
    }

    [Fact]
    public async Task RemovedFamily_ShowsArchivedCount_NotZeroVariations()
    {
        var hammer = (await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl");
        var w = await Workouts.StartAsync();
        await Workouts.AddSetAsync(w.Id, ExerciseId("Dumbbell Hammer Curl"), 10, 8, false);
        await Families.RemoveAsync(hammer.Id);
        var archivedCount = (await Exercises.GetAllAsync(includeArchived: true)).Count(e => e.FamilyId == hammer.Id && e.IsArchived);
        Assert.Equal(1, archivedCount);

        var cut = Render<Library>();

        var row = cut.Find("[data-testid=removed-families] [data-testid=family-row]");
        Assert.Contains($"{archivedCount} archived", row.TextContent);
        Assert.DoesNotContain("0 variations", row.TextContent);
    }

    [Fact]
    public async Task RemovedFamily_AddMatchingVariation_ComesBack()
    {
        var hammer = (await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl");
        var used = ExerciseId("Dumbbell Hammer Curl");
        var w = await Workouts.StartAsync();
        await Workouts.AddSetAsync(w.Id, used, 10, 8, false);
        await Families.RemoveAsync(hammer.Id);
        var cut = Render<Library>();
        Assert.Single(cut.FindAll("[data-testid=removed-families] [data-testid=family-row]"));
        var href = cut.Find("[data-testid=removed-families] [data-testid=family-row]").GetAttribute("href")!;
        Assert.EndsWith($"library/families/{hammer.Id}", href);
        var edit = Render<FamilyEdit>(p => p.Add(x => x.Id, hammer.Id));
        edit.Find("[data-testid=var-equipment]").Change(Equipment.Dumbbell.ToString());
        edit.Find("[data-testid=var-single]").Change(false);
        edit.Find("[data-testid=add-variation]").Click();
        edit.Find("[data-testid=save-family]").Click();

        var restored = await Exercises.GetAsync(used);
        Assert.False(restored!.IsArchived);
        var again = Render<Library>();
        Assert.Empty(again.FindAll("[data-testid=removed-families]"));
        Assert.Contains(again.FindAll("[data-testid=family-row]"), r => r.TextContent.Contains("Hammer Curl"));
    }

    private async Task<IRenderedComponent<Library>> RenderWithEverything()
    {
        await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "PPL", Days = [null] });
        var exId = ExerciseId("Barbell Bench Press");
        await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Live", ExerciseIds = [exId] });
        await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Old", ExerciseIds = [exId], IsArchived = true });
        return Render<Library>();
    }

    [Fact]
    public async Task Library_Lists_HaveNoHandleNoRemove()
    {
        var cut = await RenderWithEverything();

        foreach (var id in new[] { "plan-row", "routine-row", "family-row" })
            Assert.NotEmpty(cut.FindAll($"[data-testid={id}]"));
        Assert.Single(cut.FindAll("[data-testid=archived-plans] [data-testid=plan-row]"));
        Assert.Empty(cut.FindAll("[data-testid=drag-handle]"));
        Assert.Empty(cut.FindAll("[data-testid=remove-item]"));
        Assert.Empty(cut.FindAll("button[aria-label=Remove]"));
    }

    [Fact]
    public async Task Library_Lists_UseSharedLook()
    {
        var cut = await RenderWithEverything();

        foreach (var id in new[] { "plan-row", "routine-row", "family-row" })
            foreach (var link in cut.FindAll($"[data-testid={id}]"))
            {
                Assert.Contains("h-14", link.ParentElement!.ClassName);
                Assert.Contains("rounded-2xl bg-stone-900", link.ParentElement.ParentElement!.ClassName);
            }
        Assert.Contains(cut.FindAll("[data-testid=archived-plans] ol"), o => o.ClassName!.Contains("rounded-2xl bg-stone-900"));
    }

    [Fact]
    public async Task Library_Lists_HaveDividerLines()
    {
        var cut = await RenderWithEverything();

        foreach (var id in new[] { "plan-row", "routine-row", "family-row" })
        {
            var rows = cut.FindAll($"[data-testid={id}]");
            Assert.NotEmpty(rows);
            foreach (var link in rows)
            {
                Assert.Contains("divide-y divide-stone-800", link.ParentElement!.ParentElement!.ClassName);
                Assert.DoesNotContain("rounded", link.ParentElement.ClassName);
                Assert.Contains("px-4", link.ParentElement.ParentElement.ClassName);
            }
        }
        Assert.All(cut.FindAll("[data-testid=archived-plans] ol"), o => Assert.Contains("divide-y divide-stone-800", o.ClassName));
    }

    [Fact]
    public async Task Library_ListsRoutinesWithStatus()
    {
        using var _ = new Repwise.Tests.Support.CultureScope("en-GB");
        Task Save(string name, DateOnly? start, DateOnly? end) =>
            Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = name, StartDate = start, EndDate = end, Days = [null] });
        await Save("Draft", null, null);
        await Save("Next", new DateOnly(2027, 1, 1), null);
        await Save("Now", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        await Save("Past", new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        var cut = Render<Library>();

        var rows = cut.FindAll("[data-testid=routine-row]").Select(r => r.TextContent.Trim()).ToList();
        Assert.Equal(4, rows.Count);
        Assert.Contains(rows, r => r.Contains("Draft") && r.Contains("Not scheduled"));
        Assert.Contains(rows, r => r.Contains("Next") && r.Contains("Starts 1 Jan 2027"));
        Assert.Contains(rows, r => r.Contains("Now") && r.Contains("Active"));
        Assert.Contains(rows, r => r.Contains("Past") && r.Contains("Ended 30 Nov 2026"));
        Assert.Equal("library/routines/new", cut.Find("[data-testid=new-routine]").GetAttribute("href"));
    }

    [Fact]
    public async Task RoutineRow_LinksToOverview()
    {
        var routine = await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "PPL", Days = [null] });

        var cut = Render<Library>();

        Assert.Equal($"routine/{routine.Id}?from=library", cut.Find("[data-testid=routine-row]").GetAttribute("href"));
    }
}
