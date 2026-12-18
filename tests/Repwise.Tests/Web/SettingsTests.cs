using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Backup;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class SettingsTests : AppTestContext
{
    private static void Upload(IRenderedComponent<Settings> cut, string text) =>
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(text, "backup.json"));

    [Fact]
    public async Task Settings_ListsExercises_ArchivedOnesMarked()
    {
        var bench = (await Exercises.GetAsync(ExerciseId("Bench Press")))!;
        await Exercises.SaveAsync(bench with { IsArchived = true });

        var cut = Render<Settings>();

        var rows = cut.FindAll("[data-testid=exercise-row]");
        Assert.Equal(SeedExercises.All.Count, rows.Count);
        Assert.Contains("archived", rows.Single(r => r.QuerySelector("span")!.TextContent == "Bench Press").TextContent);
    }

    [Fact]
    public async Task ImportInvalidFile_ShowsError_AndKeepsData()
    {
        var w = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-1));
        var cut = Render<Settings>();

        Upload(cut, "this is not a backup");
        cut.WaitForElement("[data-testid=import-error]");

        Assert.Empty(cut.FindAll("[data-testid=import-confirm]"));
        Assert.Equal(w.Id, Assert.Single(await Workouts.GetAllAsync()).Id);
    }

    [Fact]
    public async Task ImportValidFile_AfterConfirm_ReplacesData()
    {
        var kept = await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-2));
        var json = await Services.GetRequiredService<BackupService>().ExportAsync();
        await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-1));
        var cut = Render<Settings>();

        Upload(cut, json);
        cut.WaitForElement("[data-testid=import-confirm]").Click();

        cut.WaitForElement("[data-testid=import-done]");
        Assert.Equal(kept.Id, Assert.Single(await Workouts.GetAllAsync()).Id);
    }

    [Fact]
    public async Task ImportValidFile_RefreshesPlansList()
    {
        var json = await Services.GetRequiredService<BackupService>().ExportAsync();
        await Plans.SaveAsync(new Repwise.Core.Domain.WorkoutPlan { Id = Guid.NewGuid(), Name = "Made after export" });
        var cut = Render<Settings>();
        Assert.Single(cut.FindAll("[data-testid=plan-row]"));

        Upload(cut, json);
        cut.WaitForElement("[data-testid=import-confirm]").Click();

        cut.WaitForElement("[data-testid=import-done]");
        Assert.Empty(cut.FindAll("[data-testid=plan-row]"));
    }
}
