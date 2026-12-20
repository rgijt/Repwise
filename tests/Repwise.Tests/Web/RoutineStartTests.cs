using Bunit;
using Repwise.Core.Domain;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

/// <summary>The Today card on the Start screen. Today is Fri 18 Dec 2026.</summary>
public class RoutineStartTests : AppTestContext
{
    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    private Task<WorkoutPlan> Plan(string name, bool archived = false, int exercises = 2) => Plans.SaveAsync(new WorkoutPlan
    {
        Id = Guid.NewGuid(), Name = name, IsArchived = archived,
        ExerciseIds = new[] { "Barbell Squat", "Barbell Bench Press", "Barbell Deadlift" }.Take(exercises).Select(ExerciseId).ToList(),
    });

    /// <summary>Starts so that 18 Dec is Day <paramref name="todayIs"/>.</summary>
    private Task<Routine> Routine(int todayIs, params Guid?[] days) => Routines.SaveAsync(new Routine
    {
        Id = Guid.NewGuid(), Name = "PPL", StartDate = D(12, 18).AddDays(1 - todayIs), Days = days,
    });

    private string CardText(IRenderedComponent<WorkoutPage> cut) =>
        System.Text.RegularExpressions.Regex.Replace(cut.Find("[data-testid=today-card]").TextContent, @"\s+", " ").Trim();

    [Fact]
    public async Task TrainingDay_ShowsCard_AndStartsPlan()
    {
        var legs = await Plan("Legs A");
        var routine = await Routine(2, null, legs.Id, null);

        var cut = Render<WorkoutPage>();

        Assert.StartsWith("PPL · Day 2", CardText(cut));
        Assert.DoesNotContain("Today", CardText(cut));
        Assert.Contains("Legs A", CardText(cut));
        Assert.Contains("2 exercises", CardText(cut));
        Assert.Equal("routine", cut.Find("[data-testid=today-upcoming]").GetAttribute("href"));
        var menu = cut.Find("[data-testid=today-change]");
        Assert.Equal($"routine/{routine.Id}", menu.GetAttribute("href"));
        Assert.Equal("Routine overview", menu.GetAttribute("aria-label"));

        cut.Find("[data-testid=start-today]").Click();
        cut.WaitForElement("[data-testid=exercise-card]");
        Assert.Equal(legs.Id, Assert.Single(await Workouts.GetAllAsync()).PlanId);
    }

    [Fact]
    public async Task TodaysPlan_NotRepeatedInPlanList()
    {
        var legs = await Plan("Legs A");
        await Plan("Chest A");
        await Routine(1, legs.Id);

        var cut = Render<WorkoutPage>();
        cut.Find("[data-testid=plans-toggle]").Click();

        var listed = cut.FindAll("[data-testid=start-plan]").Select(b => b.TextContent).ToList();
        Assert.Single(listed);
        Assert.Contains("Chest A", listed[0]);
        Assert.NotEmpty(cut.FindAll("[data-testid=start-workout]"));
    }

    [Fact]
    public async Task OnlyPlanIsToday_StillOffersEmptyWorkout_WithoutHint()
    {
        var legs = await Plan("Legs A");
        await Routine(1, legs.Id);

        var cut = Render<WorkoutPage>();

        Assert.Contains("Empty workout", cut.Find("[data-testid=plans-toggle]").TextContent);
        cut.Find("[data-testid=plans-toggle]").Click();

        Assert.Empty(cut.FindAll("[data-testid=start-plan]"));
        Assert.Equal("Empty workout", cut.Find("[data-testid=start-workout]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=plans-hint]"));
    }

    [Fact]
    public async Task RestDay_ShowsRest_AndFoldedPlans()
    {
        var legs = await Plan("Legs A");
        await Plan("Chest A");
        await Routine(2, legs.Id, null);

        var cut = Render<WorkoutPage>();

        Assert.Equal("Rest day", cut.Find("[data-testid=today-rest]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=start-today]"));
        Assert.Empty(cut.FindAll("[data-testid=start-plan]"));
        cut.Find("[data-testid=plans-toggle]").Click();
        Assert.Equal(2, cut.FindAll("[data-testid=start-plan]").Count);
    }

    [Fact]
    public async Task SkippedDay_ShowsSkipped()
    {
        var legs = await Plan("Legs A");
        var routine = await Routine(1, legs.Id, null);
        await Routines.SkipAsync(routine.Id, D(12, 18));

        var cut = Render<WorkoutPage>();

        Assert.Contains("Skipped · Legs A", cut.Find("[data-testid=today-rest]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=start-today]"));
        Assert.NotNull(cut.Find("[data-testid=today-changed]"));
    }

    [Fact]
    public async Task SkippedRestDay_ShowsSkippedRest()
    {
        var routine = await Routine(1, null, null);
        await Routines.SkipAsync(routine.Id, D(12, 18));

        var cut = Render<WorkoutPage>();

        Assert.Contains("Skipped · Rest", cut.Find("[data-testid=today-rest]").TextContent);
    }

    [Fact]
    public async Task ChangedDay_ShowsMarker()
    {
        var legs = await Plan("Legs A");
        var chest = await Plan("Chest A");
        var routine = await Routine(1, legs.Id, null);
        await Routines.ReplaceAsync(routine.Id, D(12, 18), chest.Id);

        var cut = Render<WorkoutPage>();

        Assert.Contains("Chest A", CardText(cut));
        Assert.NotNull(cut.Find("[data-testid=today-changed]"));
    }

    [Fact]
    public async Task UnchangedDay_HasNoMarker()
    {
        var legs = await Plan("Legs A");
        await Routine(1, legs.Id);

        var cut = Render<WorkoutPage>();

        Assert.Empty(cut.FindAll("[data-testid=today-changed]"));
    }

    [Fact]
    public async Task ArchivedPlan_StillStartable()
    {
        var legs = await Plan("Legs A", archived: true);
        await Routine(1, legs.Id);

        var cut = Render<WorkoutPage>();
        cut.Find("[data-testid=start-today]").Click();

        cut.WaitForElement("[data-testid=exercise-card]");
        Assert.Equal(legs.Id, Assert.Single(await Workouts.GetAllAsync()).PlanId);
    }

    [Fact]
    public async Task EmptyPlan_ButtonDisabled()
    {
        var empty = await Plan("Empty", exercises: 0);
        await Routine(1, empty.Id);

        var cut = Render<WorkoutPage>();

        Assert.True(cut.Find("[data-testid=start-today]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task DeletedPlan_ShowsPlanRemoved()
    {
        var legs = await Plan("Legs A");
        await Routine(3, null, null, legs.Id);
        await Plans.DeleteAsync(legs.Id);

        var cut = Render<WorkoutPage>();

        Assert.Equal("Plan removed", cut.Find("[data-testid=today-rest]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=start-today]"));
    }

    [Fact]
    public async Task TrainingDay_FoldsOtherPlans_UntilAsked()
    {
        var legs = await Plan("Legs A");
        await Plan("Chest A");
        await Plan("Back A");
        await Routine(1, legs.Id);

        var cut = Render<WorkoutPage>();

        Assert.Empty(cut.FindAll("[data-testid=start-plan]"));
        Assert.Empty(cut.FindAll("[data-testid=start-workout]"));
        Assert.Contains("2 plans or empty workout", cut.Find("[data-testid=plans-toggle]").TextContent);

        cut.Find("[data-testid=plans-toggle]").Click();

        Assert.Equal(2, cut.FindAll("[data-testid=start-plan]").Count);
        Assert.Equal("true", cut.Find("[data-testid=plans-toggle]").GetAttribute("aria-expanded"));

        cut.Find("[data-testid=plans-toggle]").Click();

        Assert.Empty(cut.FindAll("[data-testid=start-plan]"));
    }

    [Fact]
    public async Task ComingUp_ShowsTheNextFourDays()
    {
        using var _ = new Repwise.Tests.Support.CultureScope("en-GB");
        var legs = await Plan("Legs A");
        var push = await Plan("Push A");
        await Routine(1, legs.Id, null, push.Id);

        var cut = Render<WorkoutPage>();

        var days = cut.FindAll("[data-testid=next-day]")
            .Select(d => System.Text.RegularExpressions.Regex.Replace(d.TextContent, @"\s+", " ").Trim()).ToList();
        Assert.Equal(["Sat Rest", "Sun Push A", "Mon Legs A", "Tue Rest"], days);
    }

    [Fact]
    public async Task WorkoutDoneToday_HidesStart_ButKeepsOtherWorkouts()
    {
        var legs = await Plan("Legs A");
        await Plan("Chest A");
        await Routine(1, legs.Id);
        await Workouts.CreatePastAsync(Time.GetUtcNow().AddHours(-2));

        var cut = Render<WorkoutPage>();

        Assert.Empty(cut.FindAll("[data-testid=start-today]"));
        Assert.Contains("Done for today", cut.Find("[data-testid=today-done]").TextContent);
        Assert.Contains("Legs A", CardText(cut));
        Assert.DoesNotContain("Last workout", cut.Markup);
        cut.Find("[data-testid=plans-toggle]").Click();
        Assert.Single(cut.FindAll("[data-testid=start-plan]"));
    }

    [Fact]
    public async Task WorkoutDoneYesterday_StillOffersStart()
    {
        var legs = await Plan("Legs A");
        await Routine(1, legs.Id);
        await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-1));

        var cut = Render<WorkoutPage>();

        Assert.NotNull(cut.Find("[data-testid=start-today]"));
        Assert.Empty(cut.FindAll("[data-testid=today-done]"));
    }

    [Fact]
    public async Task NoActiveRoutine_NoCard()
    {
        var legs = await Plan("Legs A");
        await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "Draft", Days = [legs.Id] });
        await Routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "Later", StartDate = D(1, 1, 2027), Days = [legs.Id] });

        var cut = Render<WorkoutPage>();

        Assert.Empty(cut.FindAll("[data-testid=today-card]"));
        Assert.Single(cut.FindAll("[data-testid=start-plan]"));
        Assert.Equal("true", cut.Find("[data-testid=plans-toggle]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task DoubleTap_StartsOneWorkout()
    {
        var legs = await Plan("Legs A");
        await Routine(1, legs.Id);
        var cut = Render<WorkoutPage>();
        Store.Hold();

        cut.Find("[data-testid=start-today]").Click();
        cut.Find("[data-testid=start-today]").Click();
        Store.Release();

        cut.WaitForElement("[data-testid=exercise-card]");
        Assert.Single(await Workouts.GetAllAsync());
    }

    [Fact]
    public async Task LateEvening_UsesLocalDate()
    {
        var legs = await Plan("Legs A");
        await Routine(1, null, legs.Id);
        Time.SetUtcNow(new DateTimeOffset(2026, 12, 18, 23, 30, 0, TimeSpan.Zero));
        Time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("UTC+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1"));

        var cut = Render<WorkoutPage>();

        Assert.Contains("Day 2", CardText(cut));
        Assert.Contains("Legs A", CardText(cut));
    }
}
