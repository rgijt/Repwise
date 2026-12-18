using Repwise.Core.Metrics;

namespace Repwise.Tests.Metrics;

public class SetScoreTests
{
    [Theory]
    [InlineData(80, 12, 112)]
    [InlineData(90, 1, 90)]
    [InlineData(85, 6, 102)]
    [InlineData(0, 10, 0)]
    public void Calculate_Epley(decimal kg, int reps, decimal expected) =>
        Assert.Equal(expected, SetScore.Calculate(kg, reps));

    [Fact]
    public void Calculate_80x8_Is101Point3() => Assert.Equal(101.3m, Math.Round(SetScore.Calculate(80, 8), 1));

    [Fact]
    public void OwnerExamples_OrderCorrectly()
    {
        Assert.True(SetScore.Calculate(80, 12) > SetScore.Calculate(90, 1));
        Assert.True(SetScore.Calculate(85, 6) > SetScore.Calculate(80, 8));
    }
}
