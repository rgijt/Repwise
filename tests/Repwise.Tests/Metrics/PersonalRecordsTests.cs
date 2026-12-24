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

    private static (decimal, int)? Newest(ProgressionType t, WorkoutSet[] earlier, params WorkoutSet[] ordered) =>
        PersonalRecords.NewestRecord(t, earlier, ordered) is { } s ? (s.WeightKg, s.Reps) : null;

    [Fact]
    public void Newest_LaterRecordReplacesEarlierOne() =>
        Assert.Equal((26m, 8), Newest(ProgressionType.Weighted, [S(23, 6)], S(26, 6), S(26, 8), S(26, 6)));

    [Fact]
    public void Newest_EqualScore_KeepsTheFirst()
    {
        var first = S(26, 8);
        Assert.Same(first, PersonalRecords.NewestRecord(ProgressionType.Weighted, [S(23, 6)], [first, S(26, 8)]));
    }

    [Fact]
    public void Newest_FirstSetEverIsNotARecord_LaterBetterOneIs()
    {
        Assert.Null(Newest(ProgressionType.Weighted, [], S(26, 6)));
        Assert.Equal((26m, 8), Newest(ProgressionType.Weighted, [], S(26, 6), S(26, 8)));
    }

    [Fact]
    public void Newest_MoreWeightButLowerScore_IsNotARecord() =>
        Assert.Null(Newest(ProgressionType.Weighted, [S(28, 8)], S(29, 6)));

    [Fact]
    public void Newest_IgnoresWarmupsAndDeletedSets()
    {
        var deleted = S(100, 8) with { DeletedAt = DateTimeOffset.UnixEpoch };

        Assert.Equal((50m, 8), Newest(ProgressionType.Weighted, [S(40, 8), S(90, 8, warmup: true), deleted],
            S(50, 8), S(120, 8, warmup: true), deleted));
        Assert.Null(Newest(ProgressionType.Weighted, [S(40, 8, warmup: true)], S(50, 8)));
    }

    [Fact]
    public void Newest_Assisted_LessAssistanceWinsThenMoreReps()
    {
        Assert.Equal((20m, 5), Newest(ProgressionType.Assisted, [S(30, 8)], S(20, 5), S(25, 12)));
        Assert.Equal((30m, 9), Newest(ProgressionType.Assisted, [S(30, 8)], S(30, 9)));
        Assert.Null(Newest(ProgressionType.Assisted, [S(30, 8)], S(30, 8), S(35, 20)));
    }

    [Fact]
    public void Newest_Bodyweight_ComparesOnlyWithItsOwnKind()
    {
        Assert.Null(Newest(ProgressionType.Bodyweight, [S(0, 15)], S(10, 5)));
        Assert.Null(Newest(ProgressionType.Bodyweight, [S(20, 8)], S(0, 12)));
        Assert.Equal((0m, 16), Newest(ProgressionType.Bodyweight, [S(0, 15), S(20, 8)], S(0, 16)));
        Assert.Equal((25m, 8), Newest(ProgressionType.Bodyweight, [S(0, 15), S(20, 8)], S(25, 8), S(0, 15)));
    }
}
