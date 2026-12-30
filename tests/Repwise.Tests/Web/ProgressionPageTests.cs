using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Web.Components;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class ProgressionPageTests : AppTestContext
{
    private const string Key = "repwise.progressionSection";

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private void Stored(string value) =>
        JSInterop.Setup<string?>("localStorage.getItem", Key).SetResult(value);

    private static string Selected(IRenderedComponent<Progression> cut) =>
        cut.Find("[aria-pressed=true]").TextContent;

    [Theory]
    [InlineData(null)]
    [InlineData("nonsense")]
    public void NoRememberedSection_SelectsWorkouts(string? stored)
    {
        if (stored is not null) Stored(stored);
        Nav.NavigateTo("progression");

        var cut = Render<Progression>();

        Assert.Equal("Workouts", Selected(cut));
        cut.FindComponent<HistoryList>();
        cut.Find("[data-testid=add-past]");
    }

    [Fact]
    public void RememberedHistory_SelectsWorkouts()
    {
        Stored("history");
        Nav.NavigateTo("progression");

        var cut = Render<Progression>();

        Assert.Equal("Workouts", Selected(cut));
        Assert.Equal(["Workouts", "Exercises", "Muscles"],
            cut.FindAll("[data-testid=section-tabs] button").Select(b => b.TextContent));
    }

    [Fact]
    public void WorkoutsSection_HasOnlyTheFloatingAddButton()
    {
        Nav.NavigateTo("progression?tab=history");

        var cut = Render<Progression>();

        Assert.Equal("Add past workout", Assert.Single(cut.FindAll("[data-testid=add-past]")).GetAttribute("aria-label"));
        Assert.DoesNotContain("+ Past workout", cut.Markup);
    }

    [Theory]
    [InlineData("exercises")]
    [InlineData("muscles")]
    public void OtherSections_HaveNoAddButton(string tab)
    {
        Nav.NavigateTo($"progression?tab={tab}");

        Assert.Empty(Render<Progression>().FindAll("[data-testid=add-past]"));
    }

    [Fact]
    public async Task AddButton_OpensTheFocusedForm_ForYesterdayEvening_AndAddsTheWorkout()
    {
        Nav.NavigateTo("progression");
        var cut = Render<Progression>();

        cut.Find("[data-testid=add-past]").Click();

        var yesterday = Time.GetUtcNow().ToLocalTime().Date.AddDays(-1);
        Assert.StartsWith($"{yesterday:yyyy-MM-dd}T18:00", cut.Find("[data-testid=past-date]").GetAttribute("value"));
        JSInterop.VerifyFocusAsyncInvoke();

        cut.Find("[data-testid=create-past]").Click();

        var created = Assert.Single(await Workouts.GetAllAsync());
        Assert.Equal(yesterday.AddHours(18), created.StartedAt.ToLocalTime().DateTime);
        Assert.EndsWith($"history/{created.Id}", Nav.Uri);
    }

    [Fact]
    public void HistoryPage_KeepsItsHeadingAndTextButton()
    {
        var cut = Render<History>();

        Assert.Equal("History", cut.Find("h1").TextContent);
        Assert.Equal("+ Past workout", cut.Find("[data-testid=add-past]").TextContent);
    }

    [Fact]
    public void RememberedSection_IsSelected()
    {
        Stored("muscles");
        Nav.NavigateTo("progression");

        var cut = Render<Progression>();

        Assert.Equal("Muscles", Selected(cut));
        cut.FindComponent<MuscleProgress>();
    }

    [Fact]
    public void ChoosingSection_ShowsAndRemembersIt()
    {
        Nav.NavigateTo("progression");
        var cut = Render<Progression>();

        cut.Find("[data-testid=section-exercises]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Exercises", Selected(cut)));
        cut.FindComponent<ExerciseList>();
        Assert.EndsWith("progression?tab=exercises", Nav.Uri);
        Assert.Equal([Key, "exercises"], JSInterop.Invocations["localStorage.setItem"].Last().Arguments);
    }

    [Fact]
    public async Task WorkoutsSection_ShowsTheSameRowsAsHistoryPage()
    {
        await Workouts.CreatePastAsync(Time.GetUtcNow().AddDays(-1));
        Nav.NavigateTo("progression");

        var section = Render<Progression>().Find("[data-testid=history-row]");
        var page = Render<History>().Find("[data-testid=history-row]");

        Assert.Equal(page.OuterHtml, section.OuterHtml);
    }

    [Fact]
    public void OldExercisesAddress_GoesToTheExercisesSection()
    {
        Render<Exercises>();

        Assert.EndsWith("progression?tab=exercises", Nav.Uri);
    }
}
