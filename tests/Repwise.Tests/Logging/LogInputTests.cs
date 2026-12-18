using Repwise.Core.Logging;
using Repwise.Tests.Support;

namespace Repwise.Tests.Logging;

public class LogInputTests
{
    [Theory]
    [InlineData("82,5", "nl-NL")]
    [InlineData("82.5", "nl-NL")]
    [InlineData("82,5", "en-US")]
    [InlineData("82.5", "en-US")]
    [InlineData(" 82.5 ", "en-US")]
    public void TryParseWeight_AcceptsCommaAndDot(string text, string culture)
    {
        using var _ = new CultureScope(culture);
        Assert.True(LogInput.TryParseWeight(text, out var kg));
        Assert.Equal(82.5m, kg);
    }

    [Fact]
    public void TryParseWeight_RoundsToQuarter()
    {
        Assert.True(LogInput.TryParseWeight("82.6", out var kg));
        Assert.Equal(82.5m, kg);
        Assert.True(LogInput.TryParseWeight("82.2", out kg));
        Assert.Equal(82.25m, kg);
    }

    [Fact]
    public void TryParseWeight_AcceptsZeroAndWholeNumbers()
    {
        Assert.True(LogInput.TryParseWeight("0", out var kg));
        Assert.Equal(0m, kg);
        Assert.True(LogInput.TryParseWeight("100", out kg));
        Assert.Equal(100m, kg);
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("1000.5")]
    [InlineData("1,000.5")]
    public void TryParseWeight_RejectsNegativeAndGarbage(string? text) =>
        Assert.False(LogInput.TryParseWeight(text, out _));

    [Theory]
    [InlineData("0")]
    [InlineData("201")]
    [InlineData("8.5")]
    [InlineData("x")]
    public void TryParseReps_Rejects0And201AndNonIntegers(string text) =>
        Assert.False(LogInput.TryParseReps(text, out _));

    [Fact]
    public void TryParseReps_AcceptsRange()
    {
        Assert.True(LogInput.TryParseReps("1", out var r));
        Assert.Equal(1, r);
        Assert.True(LogInput.TryParseReps("200", out r));
        Assert.Equal(200, r);
    }
}
