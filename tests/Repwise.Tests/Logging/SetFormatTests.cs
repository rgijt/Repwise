using Repwise.Core.Domain;
using Repwise.Core.Logging;
using Repwise.Tests.Support;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Logging;

public class SetFormatTests
{
    [Fact]
    public void SameWeight_Compact()
    {
        using var _ = new CultureScope("en-US");
        Assert.Equal("80 kg × 8, 8, 7", SetFormat.Compact([S(80, 8), S(80, 8), S(80, 7)]));
    }

    [Fact]
    public void MixedWeight_Pairs()
    {
        using var _ = new CultureScope("en-US");
        Assert.Equal("80×8, 80×8, 82.5×6", SetFormat.Compact([S(80, 8), S(80, 8), S(82.5m, 6)]));
    }

    [Fact]
    public void DutchCulture_UsesComma()
    {
        using var _ = new CultureScope("nl-NL");
        Assert.Equal("80×8, 82,5×6", SetFormat.Compact([S(80, 8), S(82.5m, 6)]));
    }

    [Fact]
    public void Empty_IsEmptyString() => Assert.Equal("", SetFormat.Compact([]));
}

public class SetFormatLoggedAtTests
{
    private static readonly TimeZoneInfo PlusOne = TimeZoneInfo.CreateCustomTimeZone("+1", TimeSpan.FromHours(1), "+1", "+1");

    private static DateTimeOffset Local(int day, int hour, int minute) =>
        new(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(1));

    [Theory]
    [InlineData(18, 42, false, "18:42")]
    [InlineData(18, 42, true, "6:42 PM")]
    [InlineData(8, 5, false, "08:05")]
    [InlineData(8, 5, true, "8:05 AM")]
    [InlineData(0, 0, false, "00:00")]
    [InlineData(0, 0, true, "12:00 AM")]
    [InlineData(12, 0, true, "12:00 PM")]
    public void SameDay_TimeOnly(int hour, int minute, bool twelveHour, string expected) =>
        Assert.Equal(expected, SetFormat.LoggedAt(Local(28, hour, minute).ToUniversalTime(), Local(28, 7, 0), twelveHour, PlusOne));

    [Theory]
    [InlineData(false, "29 Dec, 20:15")]
    [InlineData(true, "29 Dec, 8:15 PM")]
    public void OtherDay_PrefixesDate(bool twelveHour, string expected)
    {
        using var _ = new CultureScope("en-US");
        Assert.Equal(expected, SetFormat.LoggedAt(Local(29, 20, 15), Local(28, 20, 0), twelveHour, PlusOne));
    }

    [Fact]
    public void Day_IsTheLocalDay_NotTheUtcDay()
    {
        using var _ = new CultureScope("en-US");
        // 00:30 local is still the previous day in UTC.
        Assert.Equal("29 Dec, 00:30", SetFormat.LoggedAt(Local(29, 0, 30).ToUniversalTime(), Local(28, 23, 0), false, PlusOne));
        Assert.Equal("00:30", SetFormat.LoggedAt(Local(29, 0, 30).ToUniversalTime(), Local(29, 0, 10), false, PlusOne));
    }

    [Fact]
    public void TwelveHour_KeepsAmPm_InACultureWithoutIt()
    {
        using var _ = new CultureScope("nl-NL");
        Assert.Equal("6:42 PM", SetFormat.LoggedAt(Local(28, 18, 42), Local(28, 18, 0), true, PlusOne));
    }

    [Fact]
    public void NoStoredTime_IsNull() => Assert.Null(SetFormat.LoggedAt(default, Local(28, 18, 0), false, PlusOne));
}

public class SetFormatElapsedTests
{
    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(65, "1:05")]
    [InlineData(3599, "59:59")]
    [InlineData(3600, "1:00:00")]
    [InlineData(3723, "1:02:03")]
    [InlineData(-5, "0:00")]
    [InlineData(90000, "25:00:00")]
    public void Elapsed(int seconds, string expected) =>
        Assert.Equal(expected, SetFormat.Elapsed(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Recent_FormatsDateAndSet()
    {
        using var _ = new CultureScope("en-US");
        var date = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal("12 Dec · 80 kg × 8", SetFormat.Recent(new RecentSet(date, S(80, 8))));
    }

    [Fact]
    public void Recent_Bodyweight_ShowsBw()
    {
        using var _ = new CultureScope("en-US");
        var date = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal("12 Dec · BW + 10 kg × 8", SetFormat.Recent(new RecentSet(date, S(10, 8)), ProgressionType.Bodyweight));
    }

    [Theory]
    [InlineData(ProgressionType.Weighted, 80, 8, "80 kg × 8")]
    [InlineData(ProgressionType.Weighted, 0, 8, "0 kg × 8")]
    [InlineData(ProgressionType.Bodyweight, 0, 12, "BW × 12")]
    [InlineData(ProgressionType.Bodyweight, 12.5, 6, "BW + 12.5 kg × 6")]
    [InlineData(ProgressionType.Assisted, 20, 8, "20 kg assist × 8")]
    public void Entry_ByProgressionType(ProgressionType type, double kg, int reps, string expected)
    {
        using var _ = new CultureScope("en-US");
        Assert.Equal(expected, SetFormat.Entry(S((decimal)kg, reps), type));
    }
}
