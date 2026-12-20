using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class ExerciseEditTests : AppTestContext
{
    [Fact]
    public async Task New_SavesCustomExerciseWithTargets_AndReturnsToSettings()
    {
        var cut = Render<ExerciseEdit>();

        cut.Find("[data-testid=ex-name]").Change("Assisted Chin Machine");
        cut.Find("[data-testid=ex-equipment]").Change(nameof(Equipment.Machine));
        cut.Find("[data-testid=ex-lower]").Change(true);
        cut.Find("[data-testid=add-target]").Click();
        cut.FindAll("[data-testid=target-muscle]")[0].Change(nameof(Muscle.Lats));
        cut.FindAll("[data-testid=target-kind]")[0].Change("1.0");
        cut.Find("[data-testid=add-target]").Click();
        cut.FindAll("[data-testid=target-muscle]")[1].Change(nameof(Muscle.Biceps));
        cut.FindAll("[data-testid=target-kind]")[1].Change("0.5");
        cut.Find("[data-testid=save-exercise]").Click();

        var saved = (await Exercises.GetAllAsync()).Single(e => e.Name == "Assisted Chin Machine");
        Assert.True(saved.IsCustom);
        Assert.True(saved.LowerIsBetter);
        Assert.Equal(Equipment.Machine, saved.Equipment);
        Assert.Equal([new MuscleTarget(Muscle.Lats, 1.0m), new MuscleTarget(Muscle.Biceps, 0.5m)], saved.Targets);
        Assert.EndsWith("settings", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Save_WithoutPrimaryTarget_ShowsError_AndSavesNothing()
    {
        var cut = Render<ExerciseEdit>();
        cut.Find("[data-testid=ex-name]").Change("Half Thing");
        cut.Find("[data-testid=add-target]").Click();
        cut.FindAll("[data-testid=target-kind]")[0].Change("0.5");

        cut.Find("[data-testid=save-exercise]").Click();

        Assert.NotEmpty(cut.FindAll("[data-testid=ex-error]"));
        Assert.DoesNotContain(await Exercises.GetAllAsync(includeArchived: true), e => e.Name == "Half Thing");
    }

    [Fact]
    public async Task Save_DuplicateName_ShowsError()
    {
        var cut = Render<ExerciseEdit>();
        cut.Find("[data-testid=ex-name]").Change("barbell bench press");
        cut.Find("[data-testid=add-target]").Click();

        cut.Find("[data-testid=save-exercise]").Click();

        Assert.NotEmpty(cut.FindAll("[data-testid=ex-error]"));
        Assert.Single(await Exercises.GetAllAsync(), e => e.Name.Equals("Barbell Bench Press", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Edit_ExistingSeed_ChangesMapping()
    {
        var id = ExerciseId("Barbell Bench Press");
        var cut = Render<ExerciseEdit>(p => p.Add(x => x.Id, id));

        Assert.Equal(3, cut.FindAll("[data-testid=target-muscle]").Count);
        cut.FindAll("[data-testid=remove-target]")[2].Click();
        cut.Find("[data-testid=save-exercise]").Click();

        Assert.Equal(2, (await Exercises.GetAsync(id))!.Targets.Count);
        Assert.False((await Exercises.GetAsync(id))!.IsCustom);
    }

    [Fact]
    public async Task Archive_TogglesArchived()
    {
        var id = ExerciseId("Barbell Squat");
        var cut = Render<ExerciseEdit>(p => p.Add(x => x.Id, id));

        cut.Find("[data-testid=archive-exercise]").Click();

        Assert.True((await Exercises.GetAsync(id))!.IsArchived);
        Assert.DoesNotContain(await Exercises.GetAllAsync(), e => e.Id == id);
    }
}
