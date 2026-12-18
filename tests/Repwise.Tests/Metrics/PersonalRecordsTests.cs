using Repwise.Core.Domain;
using Repwise.Core.Metrics;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Metrics;

public class PersonalRecordsTests
{
    private static PrKind Detect(ProgressionType t, WorkoutSet candidate, params WorkoutSet[] earlier) =>
        PersonalRecords.Detect(t, earlier, candidate);

    [Fact]
    public void Weighted_HigherScore_IsScorePr() =>
        Assert.True(Detect(ProgressionType.Weighted, S(85, 6), S(80, 8)).HasFlag(PrKind.Score));

    [Fact]
    public void Weighted_MoreWeightAtSameReps()
    {
        var pr = Detect(ProgressionType.Weighted, S(82.5m, 5), S(80, 5), S(100, 1));
        Assert.True(pr.HasFlag(PrKind.WeightAtReps));
        Assert.False(pr.HasFlag(PrKind.Score));
    }

    [Fact]
    public void Weighted_MoreRepsAtSameWeight() =>
        Assert.True(Detect(ProgressionType.Weighted, S(100, 6), S(100, 5), S(80, 10)).HasFlag(PrKind.RepsAtWeight));

    [Fact]
    public void Weighted_Worse_IsNone() =>
        Assert.Equal(PrKind.None, Detect(ProgressionType.Weighted, S(80, 7), S(80, 8)));

    [Fact]
    public void Bodyweight_MoreReps_IsMaxReps() =>
        Assert.Equal(PrKind.MaxReps, Detect(ProgressionType.Bodyweight, S(0, 4), S(0, 2)));

    [Fact]
    public void Bodyweight_WeightedSet_ComparesOnlyWeightedSets()
    {
        var pr = Detect(ProgressionType.Bodyweight, S(10, 6), S(0, 15), S(10, 5));
        Assert.True(pr.HasFlag(PrKind.RepsAtWeight));
        Assert.False(pr.HasFlag(PrKind.MaxReps));
    }

    [Fact]
    public void Assisted_LessAssistanceSameReps() =>
        Assert.Equal(PrKind.LessAssistanceAtReps, Detect(ProgressionType.Assisted, S(25, 8), S(30, 8)));

    [Fact]
    public void Assisted_MoreRepsSameAssistance() =>
        Assert.Equal(PrKind.RepsAtAssistance, Detect(ProgressionType.Assisted, S(30, 10), S(30, 8)));

    [Fact]
    public void Assisted_MoreAssistance_IsNone() =>
        Assert.Equal(PrKind.None, Detect(ProgressionType.Assisted, S(35, 8), S(30, 8)));

    [Fact]
    public void NoEarlierSets_IsNone() =>
        Assert.Equal(PrKind.None, Detect(ProgressionType.Weighted, S(100, 5)));

    [Fact]
    public void WarmupCandidate_IsNone() =>
        Assert.Equal(PrKind.None, Detect(ProgressionType.Weighted, S(200, 5, warmup: true), S(80, 5)));
}
