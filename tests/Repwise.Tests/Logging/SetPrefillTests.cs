using Repwise.Core.Logging;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Logging;

public class SetPrefillTests
{
    private static readonly Guid Bench = Guid.NewGuid();
    private static readonly Guid Squat = Guid.NewGuid();

    [Fact]
    public void UsesLastSetInCurrentWorkout()
    {
        var current = new[] { S(80, 8, exercise: Bench, order: 1), S(100, 5, exercise: Squat, order: 2), S(82.5m, 6, exercise: Bench, order: 3) };
        var previous = new[] { S(70, 10, exercise: Bench) };

        Assert.Equal((82.5m, 6), SetPrefill.For(Bench, current, previous));
    }

    [Fact]
    public void FallsBackToPreviousSessionFirstWorkingSet()
    {
        var previous = new[] { S(40, 10, warmup: true, exercise: Bench, order: 1), S(80, 8, exercise: Bench, order: 2), S(85, 6, exercise: Bench, order: 3) };

        Assert.Equal((80m, 8), SetPrefill.For(Bench, [S(100, 5, exercise: Squat)], previous));
    }

    [Fact]
    public void DefaultsTo0x8() => Assert.Equal((0m, 8), SetPrefill.For(Bench, [], []));
}
