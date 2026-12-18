namespace Repwise.Core.Metrics;

/// <summary>Change of the latest session's primary value versus earlier points in time.</summary>
public sealed record TrendSummary(decimal? VsPrevious, decimal? VsFourWeeksAgo, decimal? VsTwelveWeeksAgo);

public static class ProgressTrend
{
    /// <param name="sessions">Oldest first, as returned by ExerciseProgress.Build.</param>
    public static TrendSummary Compute(IReadOnlyList<SessionProgress> sessions, DateTimeOffset now)
    {
        if (sessions.Count == 0) return new(null, null, null);
        var latest = sessions[^1];
        var sameMetric = sessions.Take(sessions.Count - 1).Where(s => s.Metric == latest.Metric).ToList();

        decimal? Diff(SessionProgress? other) => other is null ? null : latest.PrimaryValue - other.PrimaryValue;
        SessionProgress? AtOrBefore(DateTimeOffset t) => sameMetric.LastOrDefault(s => s.Date <= t);

        return new(
            Diff(sameMetric.LastOrDefault()),
            Diff(AtOrBefore(now.AddDays(-28))),
            Diff(AtOrBefore(now.AddDays(-84))));
    }
}
