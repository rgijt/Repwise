using Bunit;
using Repwise.Web.Components;

namespace Repwise.Tests.Web;

public class LineChartTests : BunitContext
{
    private static readonly DateTimeOffset D = new(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);

    private static ChartPoint P(int day, decimal y, bool marked = false) => new(D.AddDays(day), y, marked, $"{y}");

    private static double Cy(AngleSharp.Dom.IElement circle) =>
        double.Parse(circle.GetAttribute("cy")!, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void RendersOneCirclePerPoint()
    {
        var cut = Render<LineChart>(p => p.Add(x => x.Series, [new ChartSeries("Score", [P(0, 90), P(7, 95), P(14, 100)])]));
        Assert.Equal(3, cut.FindAll("[data-testid=chart-point]").Count);
    }

    [Fact]
    public void MarkedPoints_HavePrClass()
    {
        var cut = Render<LineChart>(p => p.Add(x => x.Series, [new ChartSeries("Score", [P(0, 90), P(7, 95, marked: true)])]));
        var points = cut.FindAll("[data-testid=chart-point]");
        Assert.DoesNotContain("pr", points[0].GetAttribute("class")!.Split(' '));
        Assert.Contains("pr", points[1].GetAttribute("class")!.Split(' '));
    }

    [Fact]
    public void HigherValue_IsHigherOnScreen_ByDefault()
    {
        var cut = Render<LineChart>(p => p.Add(x => x.Series, [new ChartSeries("Score", [P(0, 90), P(7, 100)])]));
        var points = cut.FindAll("[data-testid=chart-point]");
        Assert.True(Cy(points[1]) < Cy(points[0]));
    }

    [Fact]
    public void InvertY_PutsLowerValueHigher()
    {
        var cut = Render<LineChart>(p => p
            .Add(x => x.Series, [new ChartSeries("Assistance", [P(0, 30), P(7, 25)])])
            .Add(x => x.InvertY, true));
        var points = cut.FindAll("[data-testid=chart-point]");
        Assert.True(Cy(points[1]) < Cy(points[0]));
    }

    [Fact]
    public void SinglePoint_DoesNotDivideByZero()
    {
        var cut = Render<LineChart>(p => p.Add(x => x.Series, [new ChartSeries("Score", [P(0, 90)])]));
        var cy = Cy(cut.Find("[data-testid=chart-point]"));
        Assert.False(double.IsNaN(cy));
    }

    [Fact]
    public void NoPoints_ShowsEmptyMessage()
    {
        var cut = Render<LineChart>(p => p.Add(x => x.Series, [new ChartSeries("Score", [])]));
        Assert.Empty(cut.FindAll("[data-testid=chart-point]"));
        Assert.Contains("No data", cut.Markup);
    }
}
