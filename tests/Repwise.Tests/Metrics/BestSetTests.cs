using Repwise.Core.Domain;
using Repwise.Core.Metrics;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Metrics;

public class BestSetTests
{
    [Fact]
    public void Weighted_HighestScore()
    {
        WorkoutSet[] sets = [S(80, 8), S(100, 3), S(90, 6)];
        var expected = sets.MaxBy(s => SetScore.Calculate(s.WeightKg, s.Reps));
        Assert.Same(expected, BestSet.Pick(ProgressionType.Weighted, sets));
    }

    [Fact]
    public void Weighted_Tie_FirstWins()
    {
        WorkoutSet[] sets = [S(80, 8), S(80, 8)];
        Assert.Same(sets[0], BestSet.Pick(ProgressionType.Weighted, sets));
    }

    [Fact]
    public void Assisted_LeastAssistanceThenReps()
    {
        WorkoutSet[] sets = [S(30, 10), S(20, 6), S(20, 8)];
        Assert.Same(sets[2], BestSet.Pick(ProgressionType.Assisted, sets));
    }

    [Fact]
    public void Bodyweight_PrefersUnloadedMaxReps()
    {
        WorkoutSet[] sets = [S(0, 12), S(10, 8), S(0, 15)];
        Assert.Same(sets[2], BestSet.Pick(ProgressionType.Bodyweight, sets));
    }

    [Fact]
    public void Bodyweight_AllLoaded_HighestScore()
    {
        WorkoutSet[] sets = [S(10, 8), S(20, 6), S(5, 12)];
        var expected = sets.MaxBy(s => SetScore.Calculate(s.WeightKg, s.Reps));
        Assert.Same(expected, BestSet.Pick(ProgressionType.Bodyweight, sets));
    }
}
