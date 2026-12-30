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
        cut.FindComponents<InputFile>()
            .Single(f => f.Find("input").GetAttribute("data-testid") == "import-file")
            .UploadFiles(InputFileContent.CreateFromText(text, "backup.json"));

    [Fact]
    public async Task Settings_ShowsProfileBackupAndCredits_NoLists()
    {
        await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "PPL", Days = [null] });
        await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Live" });

        var cut = Render<Settings>();

        Assert.Equal(["Profile", "Clock", "Backup", "Credits"], cut.FindAll("h2").Select(h => h.TextContent.Trim()));
        foreach (var id in new[] { "plan-row", "routine-row", "family-row", "new-plan", "new-routine" })
            Assert.Empty(cut.FindAll($"[data-testid={id}]"));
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
    public async Task ImportValidFile_RestoredPlansShowInLibrary()
    {
        var json = await Services.GetRequiredService<BackupService>().ExportAsync();
        await Plans.SaveAsync(new Repwise.Core.Domain.WorkoutPlan { Id = Guid.NewGuid(), Name = "Made after export" });
        var cut = Render<Settings>();
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("library?tab=plans");
        Assert.Single(Render<Library>().FindAll("[data-testid=plan-row]"));

        Upload(cut, json);
        cut.WaitForElement("[data-testid=import-confirm]").Click();

        cut.WaitForElement("[data-testid=import-done]");
        Assert.Empty(Render<Library>().FindAll("[data-testid=plan-row]"));
    }

    [Fact]
    public void Settings_ShowsBodyFigureCredit()
    {
        var cut = Render<Settings>();

        Assert.Contains("Body figure: react-native-body-highlighter by ELABBASSI Hicham (MIT License)", cut.Find("[data-testid=credits]").TextContent);
    }

    [Fact]
    public void Settings_Credits_IncludeMitNotice()
    {
        var text = Render<Settings>().Find("[data-testid=credits]").TextContent;

        Assert.Contains("Copyright (c) 2022 ELABBASSI Hicham", text);
        Assert.Contains("Permission is hereby granted, free of charge", text);
        Assert.Contains("THE SOFTWARE IS PROVIDED \"AS IS\"", text);
    }
}
