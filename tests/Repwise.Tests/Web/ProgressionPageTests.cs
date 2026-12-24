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
    public void NoRememberedSection_SelectsHistory(string? stored)
    {
        if (stored is not null) Stored(stored);
        Nav.NavigateTo("progression");

        var cut = Render<Progression>();

        Assert.Equal("History", Selected(cut));
        cut.FindComponent<HistoryList>();
        cut.Find("[data-testid=add-past]");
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
    public async Task HistorySection_ShowsTheSameRowsAsHistoryPage()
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
