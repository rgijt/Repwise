using Repwise.Core.Domain;
using Repwise.Core.Logging;

namespace Repwise.Tests.Logging;

public class RestTimerTests
{
    private static readonly DateTimeOffset Logged = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 0.0, "2:00 left")]
    [InlineData(45, 0.375, "1:15 left")]
    [InlineData(60, 0.5, "1:00 left")]
    [InlineData(119.5, 0.99583, "0:01 left")]
    [InlineData(120, 1.0, "Rest done")]
    [InlineData(5000, 1.0, "Rest done")]
    [InlineData(-30, 0.0, "2:00 left")]
    public void At_GivesProgressAndTimeLeft(double seconds, double progress, string label)
    {
        var state = RestTimer.At(Logged, 120, Logged.AddSeconds(seconds));

        Assert.Equal(progress, state.Progress, 4);
        Assert.Equal(label, state.Label);
    }

    [Fact]
    public void LastLogged_IsTheNewestSet_WarmUpOrNot()
    {
        var older = new WorkoutSet { Id = Guid.NewGuid(), Order = 1, CompletedAt = Logged };
        var warmUp = new WorkoutSet { Id = Guid.NewGuid(), Order = 2, IsWarmup = true, CompletedAt = Logged.AddSeconds(30) };

        Assert.Equal(warmUp, RestTimer.LastLogged([warmUp, older]));
        Assert.Null(RestTimer.LastLogged([]));
    }

    [Fact]
    public void SecondsFor_IsTheFamilysRest_OrTwoMinutesWhenMissing()
    {
        var family = new ExerciseFamily { Id = Guid.NewGuid(), Name = "Curl", RestSeconds = 90 };
        var exercise = new Exercise { Id = Guid.NewGuid(), Name = "Dumbbell Curl", FamilyId = family.Id };

        Assert.Equal(90, RestTimer.SecondsFor(exercise, [family]));
        Assert.Equal(120, RestTimer.SecondsFor(exercise, []));
        Assert.Equal(120, RestTimer.SecondsFor(exercise with { FamilyId = null }, [family]));
        Assert.Equal(120, RestTimer.SecondsFor(null, [family]));
    }
}
