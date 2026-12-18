using Repwise.Core.Domain;
using Repwise.Core.Metrics;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Metrics;

public class ProgressTrendTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static SessionProgress P(int daysAgo, decimal value) => new(
        Guid.NewGuid(), Now.AddDays(-daysAgo), [S(value, 1)], S(value, 1),
        value, value, value, null, null, null, PrimaryMetric.Score, value, null, false, false);

    [Fact]
    public void Trend_ComparesAgainst4And12WeeksAgo()
    {
        var trend = ProgressTrend.Compute([P(100, 90), P(30, 95), P(1, 100)], Now);
        Assert.Equal(new TrendSummary(5m, 5m, 10m), trend);
    }

    [Fact]
    public void Trend_NoOldSession_IsNull()
    {
        var trend = ProgressTrend.Compute([P(10, 95), P(1, 100)], Now);
        Assert.Equal(new TrendSummary(5m, null, null), trend);
    }

    [Fact]
    public void Trend_Empty_IsAllNull() =>
        Assert.Equal(new TrendSummary(null, null, null), ProgressTrend.Compute([], Now));
}
