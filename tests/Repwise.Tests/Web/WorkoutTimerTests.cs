using Bunit;
using Repwise.Web.Components;

namespace Repwise.Tests.Web;

public class WorkoutTimerTests : AppTestContext
{
    [Fact]
    public void ShowsElapsedSinceStart()
    {
        var cut = Render<WorkoutTimer>(p => p.Add(x => x.StartedAt, Time.GetUtcNow().AddMinutes(-42).AddSeconds(-17)));

        Assert.Equal("42:17", cut.Find("[data-testid=workout-timer]").TextContent.Trim());
    }

    [Fact]
    public void Ticks()
    {
        var cut = Render<WorkoutTimer>(p => p.Add(x => x.StartedAt, Time.GetUtcNow()));

        Time.Advance(TimeSpan.FromSeconds(65));

        cut.WaitForAssertion(() => Assert.Equal("1:05", cut.Find("[data-testid=workout-timer]").TextContent.Trim()));
    }

    [Fact]
    public async Task AfterDispose_DoesNotTick()
    {
        Render<WorkoutTimer>(p => p.Add(x => x.StartedAt, Time.GetUtcNow()));
        await DisposeComponentsAsync();

        Time.Advance(TimeSpan.FromSeconds(5));
    }
}
