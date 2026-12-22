using System.Globalization;
using Repwise.Core.Logging;
using Repwise.Tests.Support;

namespace Repwise.Tests.Logging;

public class WeightInputTests
{
    [Theory]
    [InlineData("82,5", "nl-NL")]
    [InlineData("82.5", "nl-NL")]
    [InlineData("82,5", "en-US")]
    [InlineData("82.5", "en-US")]
    [InlineData(" 82.5 ", "en-US")]
    public void TryParse_AcceptsCommaAndDot(string text, string culture)
    {
        using var _ = new CultureScope(culture);
        Assert.True(WeightInput.TryParse(text, out var kg));
        Assert.Equal(82.5m, kg);
    }

    [Theory]
    [InlineData("90", "90")]
    [InlineData("24,3", "24.3")]
    [InlineData("33", "33")]
    [InlineData("84,1", "84.1")]
    [InlineData("34,25", "34.25")]
    [InlineData("90,5", "90.5")]
    [InlineData("91,1", "91.1")]
    [InlineData("91,2", "91.2")]
    [InlineData("91.2", "91.2")]
    [InlineData("61,2", "61.2")]
    [InlineData("50,1", "50.1")]
    [InlineData("23,7", "23.7")]
    [InlineData("50,0", "50")]
    [InlineData("999,99", "999.99")]
    public void TryParse_KeepsUpToTwoDecimals(string text, string expected) => AssertParses(text, expected);

    [Theory]
    [InlineData("91,234", "91.23")]
    [InlineData("91,235", "91.24")]
    [InlineData("91,245", "91.25")] // a half rounds up, not to the even neighbour
    [InlineData("1000,001", "1000")]
    public void TryParse_RoundsMoreDecimalsToTwo(string text, string expected) => AssertParses(text, expected);

    private static void AssertParses(string text, string expected)
    {
        Assert.True(WeightInput.TryParse(text, out var kg));
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), kg);
    }

    [Fact]
    public void TryParse_AcceptsZeroAndWholeNumbers()
    {
        Assert.True(WeightInput.TryParse("0", out var kg));
        Assert.Equal(0m, kg);
        Assert.True(WeightInput.TryParse("100", out kg));
        Assert.Equal(100m, kg);
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("1000.5")]
    [InlineData("1000,1")]
    [InlineData("1000,005")]
    [InlineData("1,000.5")]
    public void TryParse_RejectsNegativeAndGarbage(string? text) =>
        Assert.False(WeightInput.TryParse(text, out _));
}
