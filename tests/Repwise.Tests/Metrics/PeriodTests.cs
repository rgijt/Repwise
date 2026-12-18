using Repwise.Core.Metrics;

namespace Repwise.Tests.Metrics;

public class PeriodTests
{
    private static readonly TimeZoneInfo Amsterdam = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    [Fact]
    public void ThisWeek_StartsMonday() =>
        Assert.Equal(new Period(new(2026, 12, 14), new(2026, 12, 20)), Periods.ThisWeek(new(2026, 12, 17)));

    [Fact]
    public void ThisWeek_OnSunday() =>
        Assert.Equal(new Period(new(2026, 12, 14), new(2026, 12, 20)), Periods.ThisWeek(new(2026, 12, 20)));

    [Fact]
    public void LastWeek_IsPreviousMondayToSunday() =>
        Assert.Equal(new Period(new(2026, 12, 7), new(2026, 12, 13)), Periods.LastWeek(new(2026, 12, 14)));

    [Fact]
    public void LastFourWeeks_Has4Weeks()
    {
        var p = Periods.LastFourWeeks(new(2026, 12, 18));
        Assert.Equal(4m, p.Weeks);
        Assert.Equal(new DateOnly(2026, 11, 21), p.Start);
        Assert.Equal(new DateOnly(2026, 12, 18), p.End);
    }

    [Fact]
    public void LocalDate_UsesTimeZoneNotUtc()
    {
        // 23:30 Sunday in Amsterdam is still Sunday.
        Assert.Equal(new DateOnly(2026, 12, 20), Periods.LocalDate(new DateTimeOffset(2026, 12, 20, 22, 30, 0, TimeSpan.Zero), Amsterdam));
        // 00:30 Monday in Amsterdam is Monday, although it is still Sunday in UTC.
        Assert.Equal(new DateOnly(2026, 12, 21), Periods.LocalDate(new DateTimeOffset(2026, 12, 20, 23, 30, 0, TimeSpan.Zero), Amsterdam));
    }

    [Fact]
    public void Contains_IsInclusive()
    {
        var p = new Period(new(2026, 12, 14), new(2026, 12, 20));
        Assert.True(p.Contains(new(2026, 12, 14)));
        Assert.True(p.Contains(new(2026, 12, 20)));
        Assert.False(p.Contains(new(2026, 12, 21)));
    }
}
