using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Repwise.Web.Layout;

namespace Repwise.Tests.Web;

public class TabBarTests : AppTestContext
{
    [Fact]
    public void Tabs_AreInOrder()
    {
        var cut = Render<TabBar>();

        Assert.Equal(["Workout", "History", "Progression", "Library", "Settings"],
            cut.FindAll("a span").Select(s => s.TextContent));
    }

    [Theory]
    [InlineData("library")]
    [InlineData("library?tab=plans")]
    [InlineData("library/plans/new")]
    [InlineData("library/routines/new")]
    [InlineData("library/families/new")]
    public void LibraryTab_IsActive_OnLibraryAndEditors(string url)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(url);

        var cut = Render<TabBar>();

        Assert.Equal("Library", cut.Find("a.font-semibold").TextContent.Trim());
    }

    [Theory]
    [InlineData("progression?tab=muscles")]
    [InlineData("exercises")]
    [InlineData("exercises/8f6c0d5e-0000-0000-0000-000000000001")]
    [InlineData("exercises/8f6c0d5e-0000-0000-0000-000000000001/log?from=workout")]
    public void ProgressionTab_IsActive_OnProgressionAndExercisePages(string url)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(url);

        var cut = Render<TabBar>();

        Assert.Equal("Progression", Assert.Single(cut.FindAll("a.font-semibold")).TextContent.Trim());
    }

    [Fact]
    public void ProgressionTab_FollowsLaterNavigation()
    {
        var cut = Render<TabBar>();
        var nav = Services.GetRequiredService<NavigationManager>();

        nav.NavigateTo("exercises/8f6c0d5e-0000-0000-0000-000000000001");
        cut.WaitForAssertion(() => Assert.Equal("Progression", cut.Find("a.font-semibold").TextContent.Trim()));

        nav.NavigateTo("library/exercises/new");
        cut.WaitForAssertion(() => Assert.Equal("Library", Assert.Single(cut.FindAll("a.font-semibold")).TextContent.Trim()));
    }
}
