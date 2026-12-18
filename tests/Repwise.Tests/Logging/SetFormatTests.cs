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
