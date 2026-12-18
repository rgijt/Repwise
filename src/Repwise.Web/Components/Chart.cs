namespace Repwise.Web.Components;

/// <summary>A chart point. Marked points (PRs) are highlighted; Label is shown on hover/tap.</summary>
public sealed record ChartPoint(DateTimeOffset X, decimal Y, bool Marked, string Label);

public sealed record ChartSeries(string Name, IReadOnlyList<ChartPoint> Points);
