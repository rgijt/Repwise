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
