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

        Assert.Equal(["Workout", "History", "Exercises", "Library", "Settings"],
            cut.FindAll("a span").Select(s => s.TextContent));
    }

    [Theory]
    [InlineData("library")]
    [InlineData("library/plans/new")]
    [InlineData("library/routines/new")]
    [InlineData("library/families/new")]
    public void LibraryTab_IsActive_OnLibraryAndEditors(string url)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(url);

        var cut = Render<TabBar>();

        Assert.Equal("Library", cut.Find("a.font-semibold").TextContent.Trim());
    }
}
