using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class FamilyEditTests : AppTestContext
{
    private string Uri => Services.GetRequiredService<NavigationManager>().Uri;

    private static void AddMuscle(IRenderedComponent<FamilyEdit> cut, Muscle muscle, string kind)
    {
        cut.Find("[data-testid=add-target]").Click();
        var i = cut.FindAll("[data-testid=target-muscle]").Count - 1;
        cut.FindAll("[data-testid=target-muscle]")[i].Change(muscle.ToString());
        cut.FindAll("[data-testid=target-kind]")[i].Change(kind);
    }

    private static void AddVariation(IRenderedComponent<FamilyEdit> cut, Equipment eq, Attachment? att = null, bool single = false)
    {
        cut.Find("[data-testid=var-equipment]").Change(eq.ToString());
        if (eq == Equipment.Cable) cut.Find("[data-testid=var-attachment]").Change(att?.ToString() ?? "");
        if (EquipmentInfo.AllowsSingleArm(eq)) cut.Find("[data-testid=var-single]").Change(single);
        cut.Find("[data-testid=add-variation]").Click();
    }

    private static string[] RowTexts(IRenderedComponent<FamilyEdit> cut) =>
        cut.FindAll("[data-testid=variation-row]").Select(r => r.QuerySelector("[data-testid=variation-name]")!.TextContent.Trim()).ToArray();

    [Fact]
    public async Task New_HammerCurlWithSixVariations_SavesAllInOneGo()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Hammer Curl 2");
        AddMuscle(cut, Muscle.Biceps, "1.0");
        AddMuscle(cut, Muscle.Forearms, "0.5");
        AddVariation(cut, Equipment.Dumbbell);
        AddVariation(cut, Equipment.Dumbbell, single: true);
        AddVariation(cut, Equipment.Cable, Attachment.Rope);
        AddVariation(cut, Equipment.Cable, null, single: true);
        AddVariation(cut, Equipment.Cable, Attachment.Rope, single: true);
        AddVariation(cut, Equipment.MultiGripBar);

        cut.Find("[data-testid=save-family]").Click();

        var family = (await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl 2");
        Assert.True(family.IsCustom);
        var vars = await Families.GetVariationsAsync(family.Id);
        Assert.Equal(
            ["Dumbbell Hammer Curl 2", "Multi-Grip Bar Hammer Curl 2", "Rope Cable Hammer Curl 2", "Single Arm Cable Hammer Curl 2",
             "Single Arm Dumbbell Hammer Curl 2", "Single Arm Rope Cable Hammer Curl 2"],
            vars.Select(v => v.Name).Order().ToArray());
        Assert.All(vars, v => { Assert.True(v.IsCustom); Assert.Equal(family.Id, v.FamilyId); });
        MuscleTarget[] expected = [new(Muscle.Biceps, 1.0m), new(Muscle.Forearms, 0.5m)];
        Assert.Equal(expected, family.Targets);
        Assert.All(vars, v => Assert.Equal(expected, v.Targets));
        Assert.EndsWith("library", Uri);
    }

    [Fact]
    public void New_NoNameNoVariations_HintHasNoEmptyQuotes()
    {
        var cut = Render<FamilyEdit>();

        Assert.Equal("No variations: saves as a single bodyweight exercise.", cut.Find("[data-testid=no-variations-hint]").TextContent.Trim());
    }

    [Fact]
    public async Task New_WithoutVariations_SavesAsBodyweightExercise()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Hanging Knee Raise");
        AddMuscle(cut, Muscle.Abs, "1.0");

        Assert.Equal("No variations: saves as just “Hanging Knee Raise” (bodyweight).", cut.Find("[data-testid=no-variations-hint]").TextContent.Trim());
        cut.Find("[data-testid=save-family]").Click();

        Assert.Empty(cut.FindAll("[data-testid=fam-error]"));
        var family = (await Families.GetAllAsync()).Single(f => f.Name == "Hanging Knee Raise");
        var only = Assert.Single(await Families.GetVariationsAsync(family.Id));
        Assert.Equal("Hanging Knee Raise", only.Name);
        Assert.Equal(Equipment.Bodyweight, only.Equipment);
        Assert.Equal(ProgressionType.Bodyweight, only.ProgressionType);
        Assert.EndsWith("library", Uri);
    }

    [Fact]
    public void New_WithoutVariations_FailedSave_LeavesListEmpty()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Lonely");

        cut.Find("[data-testid=save-family]").Click();

        Assert.Equal("Pick at least one primary muscle.", cut.Find("[data-testid=fam-error]").TextContent.Trim());
        Assert.Empty(RowTexts(cut));
        Assert.Single(cut.FindAll("[data-testid=no-variations-hint]"));
    }

    [Fact]
    public void New_HintGoesAway_OnceAVariationIsAdded()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        AddVariation(cut, Equipment.Dumbbell);

        Assert.Empty(cut.FindAll("[data-testid=no-variations-hint]"));
    }

    [Fact]
    public async Task FamilyEdit_VariationRows_HaveRemoveButNoHandle()
    {
        var fam = await Hammer();
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        var rows = cut.FindAll("[data-testid=variation-row]");
        Assert.NotEmpty(rows);
        Assert.All(rows, r =>
        {
            Assert.NotNull(r.QuerySelector("[data-testid=remove-variation]"));
            Assert.Null(r.QuerySelector("[data-testid=drag-handle]"));
            Assert.Contains("h-14", r.ClassName);
        });
        Assert.Contains("rounded-2xl bg-stone-900", cut.Find("[data-testid=variation-row]").ParentElement!.ClassName);
    }

    [Fact]
    public async Task Edit_RemovingEveryVariation_StillRefuses()
    {
        var fam = await Hammer();
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));
        foreach (var b in cut.FindAll("[data-testid=remove-variation]").ToList()) cut.Find("[data-testid=remove-variation]").Click();

        Assert.Empty(cut.FindAll("[data-testid=no-variations-hint]"));
        cut.Find("[data-testid=save-family]").Click();

        Assert.Equal("Add at least one variation.", cut.Find("[data-testid=fam-error]").TextContent.Trim());
    }

    [Fact]
    public void Adder_ControlsAlwaysShown_InNameOrder()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=var-equipment]").Change(nameof(Equipment.Barbell));

        var order = cut.FindAll("[data-testid=var-single], [data-testid=var-seated], [data-testid=var-direction], [data-testid=var-attachment], [data-testid=var-equipment], [data-testid=add-variation]")
            .Select(e => e.GetAttribute("data-testid")).ToArray();
        Assert.Equal(new string?[] { "var-direction", "var-attachment", "var-equipment", "var-single", "var-seated", "add-variation" }, order);
        Assert.Equal("Handle / none", cut.Find("[data-testid=var-attachment] option").TextContent);
    }

    [Fact]
    public void Adder_DirectionDefaultsToNone_SeatedUnticked()
    {
        var cut = Render<FamilyEdit>();

        Assert.Equal(["None", "Incline", "Decline"], cut.FindAll("[data-testid=var-direction] option").Select(o => o.TextContent));
        Assert.Equal("", cut.Find("[data-testid=var-direction]").GetAttribute("value"));
        Assert.False(cut.Find("[data-testid=var-seated]").HasAttribute("checked"));
    }

    [Fact]
    public void Adder_SingleArmAndSeated_ShareOneRow()
    {
        var cut = Render<FamilyEdit>();

        var single = cut.Find("[data-testid=var-single]").ParentElement!;
        var seated = cut.Find("[data-testid=var-seated]").ParentElement!;

        Assert.Equal(single.ParentElement, seated.ParentElement);
        Assert.Equal("flex gap-3", single.ParentElement!.ClassName);
        Assert.Contains("min-h-12", seated.ClassName);
    }

    [Fact]
    public void SeatedAndIncline_KeepBarbell_AndNameTheVariation()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        cut.Find("[data-testid=var-equipment]").Change(nameof(Equipment.Barbell));

        cut.Find("[data-testid=var-seated]").Change(true);
        cut.Find("[data-testid=var-direction]").Change(nameof(Direction.Incline));

        Assert.Equal(nameof(Equipment.Barbell), cut.Find("[data-testid=var-equipment]").GetAttribute("value"));
        cut.Find("[data-testid=add-variation]").Click();
        Assert.Equal(["Seated Incline Barbell Curl"], RowTexts(cut));
    }

    [Fact]
    public void SeatedAndIncline_ListedSeparately_DuplicateRefused()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        AddVariation(cut, Equipment.Dumbbell);
        cut.Find("[data-testid=var-seated]").Change(true);
        AddVariation(cut, Equipment.Dumbbell);
        cut.Find("[data-testid=var-seated]").Change(false);
        cut.Find("[data-testid=var-direction]").Change(nameof(Direction.Incline));
        AddVariation(cut, Equipment.Dumbbell);
        Assert.Equal(["Dumbbell Curl", "Seated Dumbbell Curl", "Incline Dumbbell Curl"], RowTexts(cut));

        cut.Find("[data-testid=var-seated]").Change(true);
        AddVariation(cut, Equipment.Dumbbell);
        AddVariation(cut, Equipment.Dumbbell);

        Assert.Equal(4, RowTexts(cut).Length);
        Assert.Equal("“Seated Incline Dumbbell Curl” is listed twice.", cut.Find("[data-testid=fam-error]").TextContent);
    }

    [Fact]
    public void EveryOption_NamesInOrder()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        cut.Find("[data-testid=var-single]").Change(true);
        cut.Find("[data-testid=var-seated]").Change(true);
        cut.Find("[data-testid=var-direction]").Change(nameof(Direction.Incline));
        cut.Find("[data-testid=var-attachment]").Change(nameof(Attachment.Rope));

        cut.Find("[data-testid=add-variation]").Click();

        Assert.Equal(["Single Arm Seated Incline Rope Cable Curl"], RowTexts(cut));
    }

    [Fact]
    public async Task SeatedIncline_SavedAndReopened_KeepsNameAndId()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        AddMuscle(cut, Muscle.Biceps, "1.0");
        cut.Find("[data-testid=var-seated]").Change(true);
        cut.Find("[data-testid=var-direction]").Change(nameof(Direction.Incline));
        AddVariation(cut, Equipment.Dumbbell);
        cut.Find("[data-testid=save-family]").Click();
        var family = (await Families.GetAllAsync()).Single(f => f.Name == "Curl");
        var saved = Assert.Single(await Families.GetVariationsAsync(family.Id));

        var reopened = Render<FamilyEdit>(p => p.Add(x => x.Id, family.Id));
        Assert.Equal(["Seated Incline Dumbbell Curl"], RowTexts(reopened));
        reopened.Find("[data-testid=save-family]").Click();

        var again = Assert.Single(await Families.GetVariationsAsync(family.Id));
        Assert.Equal(saved.Id, again.Id);
        Assert.Equal("Seated Incline Dumbbell Curl", again.Name);
        Assert.True(again.Seated);
        Assert.Equal(Direction.Incline, again.Direction);
    }

    [Fact]
    public async Task Edit_AddingRemovedSeatedVariation_RestoresOnlyTheExactMatch()
    {
        var fam = await Hammer();
        var id = ExerciseId("Dumbbell Hammer Curl");
        await Exercises.SaveAsync((await Exercises.GetAsync(id))! with { IsArchived = true });
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        cut.Find("[data-testid=var-seated]").Change(true);
        AddVariation(cut, Equipment.Dumbbell);
        cut.Find("[data-testid=save-family]").Click();

        Assert.True((await Exercises.GetAsync(id))!.IsArchived);
        Assert.NotEqual(id, ExerciseId("Seated Dumbbell Hammer Curl"));
    }

    [Fact]
    public void PickingAttachment_SwitchesEquipmentToCable()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=var-equipment]").Change(nameof(Equipment.Dumbbell));

        cut.Find("[data-testid=var-attachment]").Change(nameof(Attachment.Rope));

        Assert.Equal(nameof(Equipment.Cable), cut.Find("[data-testid=var-equipment]").GetAttribute("value"));
    }

    [Fact]
    public void PickingNonCableEquipment_ResetsAttachment()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=var-attachment]").Change(nameof(Attachment.Rope));

        cut.Find("[data-testid=var-equipment]").Change(nameof(Equipment.Dumbbell));

        Assert.Equal("", cut.Find("[data-testid=var-attachment]").GetAttribute("value"));
    }

    [Fact]
    public void AddButton_NamesTheVariation()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Hammer Curl");
        cut.Find("[data-testid=var-single]").Change(true);
        cut.Find("[data-testid=var-attachment]").Change(nameof(Attachment.Rope));

        Assert.Equal("+ Add Single Arm Rope Cable Hammer Curl", cut.Find("[data-testid=add-variation]").TextContent.Trim());
    }

    [Fact]
    public void Equipment_OptionsFollowUiOrder()
    {
        var cut = Render<FamilyEdit>();
        Assert.Equal(EquipmentInfo.UiOrder.Select(EquipmentInfo.Label),
            cut.FindAll("[data-testid=var-equipment] option").Select(o => o.TextContent));
    }

    [Fact]
    public void PickingBarbell_UnticksSingleArm()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        cut.Find("[data-testid=var-equipment]").Change(nameof(Equipment.Dumbbell));
        cut.Find("[data-testid=var-single]").Change(true);

        cut.Find("[data-testid=var-equipment]").Change(nameof(Equipment.Barbell));

        Assert.False(cut.Find("[data-testid=var-single]").HasAttribute("checked"));
        Assert.Equal("+ Add Barbell Curl", cut.Find("[data-testid=add-variation]").TextContent.Trim());
    }

    [Fact]
    public void TickingSingleArm_OnBarbell_SwitchesToDumbbell()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        cut.Find("[data-testid=var-equipment]").Change(nameof(Equipment.Barbell));

        cut.Find("[data-testid=var-single]").Change(true);

        Assert.Equal(nameof(Equipment.Dumbbell), cut.Find("[data-testid=var-equipment]").GetAttribute("value"));
        Assert.Equal("+ Add Single Arm Dumbbell Curl", cut.Find("[data-testid=add-variation]").TextContent.Trim());
    }

    [Fact]
    public void SingleArmBox_SaysSingleLeg_ForQuads()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=var-equipment]").Change(nameof(Equipment.Dumbbell));
        Assert.Contains("Single Arm", cut.Markup);
        AddMuscle(cut, Muscle.Quads, "1.0");
        Assert.Contains("Single Leg", cut.Find("[data-testid=var-single]").ParentElement!.TextContent);
    }

    [Fact]
    public void Rows_RenameLive_WhenNameChanges()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        AddMuscle(cut, Muscle.Biceps, "1.0");
        AddVariation(cut, Equipment.Dumbbell);
        Assert.Equal(["Dumbbell Curl"], RowTexts(cut));

        cut.Find("[data-testid=fam-name]").Input("Zottman Curl");

        Assert.Equal(["Dumbbell Zottman Curl"], RowTexts(cut));
    }

    [Fact]
    public void DuplicateGeneratedName_ShowsError_NotAdded()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Plank");
        AddMuscle(cut, Muscle.Abs, "1.0");
        AddVariation(cut, Equipment.Bodyweight);
        AddVariation(cut, Equipment.Other);

        Assert.Single(cut.FindAll("[data-testid=variation-row]"));
        Assert.Equal("“Plank” is listed twice.", cut.Find("[data-testid=fam-error]").TextContent);
    }

    [Fact]
    public void DuplicateVariation_ShowsError_NotAdded()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Curl");
        AddMuscle(cut, Muscle.Biceps, "1.0");
        AddVariation(cut, Equipment.Dumbbell);
        AddVariation(cut, Equipment.Dumbbell);

        Assert.Single(cut.FindAll("[data-testid=variation-row]"));
        Assert.Equal("“Dumbbell Curl” is listed twice.", cut.Find("[data-testid=fam-error]").TextContent);
    }

    [Fact]
    public async Task Save_WithoutPrimary_ShowsError_SavesNothing()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Half Thing");
        AddMuscle(cut, Muscle.Biceps, "0.5");
        AddVariation(cut, Equipment.Dumbbell);

        cut.Find("[data-testid=save-family]").Click();

        Assert.Equal("Pick at least one primary muscle.", cut.Find("[data-testid=fam-error]").TextContent);
        Assert.DoesNotContain(await Families.GetAllAsync(), f => f.Name == "Half Thing");
        Assert.DoesNotContain("library", Uri.Replace("http://localhost/", ""));
    }

    [Fact]
    public async Task Save_NameOfExistingFamily_ShowsError()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("hammer curl");
        AddMuscle(cut, Muscle.Biceps, "1.0");
        AddVariation(cut, Equipment.Dumbbell);

        cut.Find("[data-testid=save-family]").Click();

        Assert.Contains("There is already an exercise called", cut.Find("[data-testid=fam-error]").TextContent);
        Assert.Single(await Families.GetAllAsync(), f => f.Name.Equals("Hammer Curl", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<ExerciseFamily> Hammer() => (await Families.GetAllAsync()).Single(f => f.Name == "Hammer Curl");

    [Fact]
    public async Task Edit_SeedFamily_AddVariation_KeepsExistingIds()
    {
        var fam = await Hammer();
        var before = (await Families.GetVariationsAsync(fam.Id)).Select(v => v.Id).Order().ToArray();
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));
        Assert.Equal(before.Length, cut.FindAll("[data-testid=variation-row]").Count);

        AddVariation(cut, Equipment.Kettlebell);
        cut.Find("[data-testid=save-family]").Click();

        var after = await Families.GetVariationsAsync(fam.Id);
        Assert.Equal(before.Length + 1, after.Count);
        Assert.All(before, id => Assert.Contains(after, v => v.Id == id));
        Assert.Contains(after, v => v.Name == "Kettlebell Hammer Curl" && v.Equipment == Equipment.Kettlebell);
        Assert.False((await Families.GetAsync(fam.Id))!.IsCustom);
        Assert.EndsWith("library", Uri);
    }

    [Fact]
    public async Task Edit_Family_ChangesNameAndMuscles_RegeneratesVariationNames()
    {
        var fam = await Hammer();
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));
        Assert.Equal(2, cut.FindAll("[data-testid=target-muscle]").Count);

        cut.FindAll("[data-testid=remove-target]")[1].Click();
        cut.Find("[data-testid=fam-name]").Input("Neutral Curl");
        cut.Find("[data-testid=save-family]").Click();

        var saved = (await Families.GetAsync(fam.Id))!;
        Assert.Equal("Neutral Curl", saved.Name);
        Assert.Equal([new MuscleTarget(Muscle.Biceps, 1.0m)], saved.Targets);
        var vars = await Families.GetVariationsAsync(fam.Id);
        Assert.Equal(6, vars.Count);
        Assert.All(vars, v => { Assert.Equal(saved.Targets, v.Targets); Assert.EndsWith("Neutral Curl", v.Name); });
        Assert.Contains(vars, v => v.Name == "Single Arm Rope Cable Neutral Curl");
        Assert.Equal(ExerciseId("Dumbbell Neutral Curl"), (await Exercises.GetAllAsync()).Single(e => e.Name == "Dumbbell Neutral Curl").Id);
    }

    private static AngleSharp.Dom.IElement Row(IRenderedComponent<FamilyEdit> cut, string name) =>
        cut.FindAll("[data-testid=variation-row]").Single(r => r.QuerySelector("[data-testid=variation-name]")!.TextContent.Trim() == name);

    [Fact]
    public async Task Edit_NoArchiveButton_EveryRowHasRemove()
    {
        var fam = await Hammer();

        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        Assert.Empty(cut.FindAll("[data-testid=archive-variation]"));
        Assert.All(cut.FindAll("[data-testid=variation-row]"), r => Assert.NotNull(r.QuerySelector("[data-testid=remove-variation]")));
    }

    [Fact]
    public async Task RemoveFamily_NeedsTwoTaps_ThenReturnsToLibrary()
    {
        var fam = await Hammer();
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        Assert.Equal("Remove exercise", cut.Find("[data-testid=remove-family]").TextContent.Trim());
        cut.Find("[data-testid=remove-family]").Click();

        Assert.Equal("Tap again to remove this exercise", cut.Find("[data-testid=remove-family]").TextContent.Trim());
        Assert.NotNull(await Families.GetAsync(fam.Id));
        cut.Find("[data-testid=remove-family]").Click();

        Assert.Null(await Families.GetAsync(fam.Id));
        Assert.EndsWith("library", Uri);
    }

    [Fact]
    public void RemoveFamily_HiddenForNewExercise()
    {
        var cut = Render<FamilyEdit>();

        Assert.Empty(cut.FindAll("[data-testid=remove-family]"));
    }

    [Fact]
    public async Task Edit_RemoveUsedVariation_ArchivesIt_KeepsHistory()
    {
        var fam = await Hammer();
        var used = ExerciseId("Dumbbell Hammer Curl");
        var w = await Workouts.StartAsync();
        await Workouts.AddExerciseAsync(w.Id, used);
        await Workouts.AddSetAsync(w.Id, used, 10, 8, false);
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        Row(cut, "Dumbbell Hammer Curl").QuerySelector("[data-testid=remove-variation]")!.Click();
        Assert.DoesNotContain("Dumbbell Hammer Curl", RowTexts(cut));
        cut.Find("[data-testid=save-family]").Click();

        var saved = await Exercises.GetAsync(used);
        Assert.NotNull(saved);
        Assert.True(saved!.IsArchived);
    }

    [Fact]
    public async Task Edit_RemoveVariationInArchivedPlan_ArchivesIt()
    {
        var fam = await Hammer();
        var id = ExerciseId("Dumbbell Hammer Curl");
        await Plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Old", ExerciseIds = [id], IsArchived = true });
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        Row(cut, "Dumbbell Hammer Curl").QuerySelector("[data-testid=remove-variation]")!.Click();
        cut.Find("[data-testid=save-family]").Click();

        Assert.True((await Exercises.GetAsync(id))!.IsArchived);
    }

    [Fact]
    public async Task Edit_ArchivedVariation_IsNotListed()
    {
        var fam = await Hammer();
        var id = ExerciseId("Dumbbell Hammer Curl");
        await Exercises.SaveAsync((await Exercises.GetAsync(id))! with { IsArchived = true });

        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        Assert.DoesNotContain("Dumbbell Hammer Curl", RowTexts(cut));
    }

    [Fact]
    public async Task Edit_AddingRemovedVariationAgain_RestoresIt()
    {
        var fam = await Hammer();
        var id = ExerciseId("Dumbbell Hammer Curl");
        await Exercises.SaveAsync((await Exercises.GetAsync(id))! with { IsArchived = true });
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        AddVariation(cut, Equipment.Dumbbell);
        Assert.Contains("Dumbbell Hammer Curl", RowTexts(cut));
        Assert.Empty(cut.FindAll("[data-testid=fam-error]"));
        cut.Find("[data-testid=save-family]").Click();

        Assert.False((await Exercises.GetAsync(id))!.IsArchived);
        Assert.Single(await Exercises.GetAllAsync(), e => e.Name == "Dumbbell Hammer Curl");
    }

    [Fact]
    public async Task Edit_RemoveThenAddAgain_BeforeSaving_KeepsTheVariation()
    {
        var fam = await Hammer();
        var id = ExerciseId("Multi-Grip Bar Hammer Curl");
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        Row(cut, "Multi-Grip Bar Hammer Curl").QuerySelector("[data-testid=remove-variation]")!.Click();
        AddVariation(cut, Equipment.MultiGripBar);
        cut.Find("[data-testid=save-family]").Click();

        var saved = await Exercises.GetAsync(id);
        Assert.NotNull(saved);
        Assert.False(saved!.IsArchived);
    }

    [Fact]
    public async Task Edit_UnusedVariation_CanBeRemoved()
    {
        var fam = await Hammer();
        var id = ExerciseId("Multi-Grip Bar Hammer Curl");
        var cut = Render<FamilyEdit>(p => p.Add(x => x.Id, fam.Id));

        Row(cut, "Multi-Grip Bar Hammer Curl").QuerySelector("[data-testid=remove-variation]")!.Click();
        Assert.DoesNotContain("Multi-Grip Bar Hammer Curl", RowTexts(cut));
        cut.Find("[data-testid=save-family]").Click();

        Assert.Null(await Exercises.GetAsync(id));
        Assert.DoesNotContain(await Families.GetVariationsAsync(fam.Id), v => v.Id == id);
    }

    [Fact]
    public async Task OldRoute_RedirectsToFamily()
    {
        var fam = await Hammer();
        var id = ExerciseId("Dumbbell Hammer Curl");

        Render<ExerciseEdit>(p => p.Add(x => x.Id, id));

        Assert.EndsWith($"library/families/{fam.Id}", Uri);
    }

    [Fact]
    public void OldRoute_New_RedirectsToNewFamily()
    {
        Render<ExerciseEdit>();
        Assert.EndsWith("library/families/new", Uri);
    }

    [Fact]
    public void OldRoute_Missing_ShowsNotFound()
    {
        var cut = Render<ExerciseEdit>(p => p.Add(x => x.Id, Guid.NewGuid()));
        Assert.Contains("Exercise not found.", cut.Markup);
    }

    [Fact]
    public void RestTime_NewAndExistingExercise_ShowTwoMinutes()
    {
        var existing = SeedCatalog.Families[0].Id;

        Assert.Equal("120", Render<FamilyEdit>().Find("[data-testid=fam-rest]").GetAttribute("value"));
        Assert.Equal("120", Render<FamilyEdit>(p => p.Add(x => x.Id, existing)).Find("[data-testid=fam-rest]").GetAttribute("value"));
    }

    [Fact]
    public async Task RestTime_IsSaved_AndShownAgain()
    {
        var cut = Render<FamilyEdit>();
        cut.Find("[data-testid=fam-name]").Input("Nordic Curl 2");
        AddMuscle(cut, Muscle.Hamstrings, "1.0");
        cut.Find("[data-testid=fam-rest]").Change("90");
        cut.Find("[data-testid=save-family]").Click();
        var id = (await Families.GetAllAsync()).Single(f => f.Name == "Nordic Curl 2").Id;

        var again = Render<FamilyEdit>(p => p.Add(x => x.Id, id));

        Assert.Equal("90", again.Find("[data-testid=fam-rest]").GetAttribute("value"));
        Assert.Equal("1:30", again.Find("[data-testid=fam-rest] option[value='90']").TextContent);
    }
}
