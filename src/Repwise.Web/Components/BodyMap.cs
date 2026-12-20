using Repwise.Core.Domain;
using Repwise.Core.Metrics;

namespace Repwise.Web.Components;

/// <summary>Links the body figure's regions to the app's muscles, and colors them by planned exercises per cycle.</summary>
public static class BodyMap
{
    private sealed record Entry(string Name, Muscle[] Front, Muscle[] Back);

    private static readonly Dictionary<string, Entry> Regions = new()
    {
        ["chest"] = new("Chest", [Muscle.Chest], []),
        ["deltoids"] = new("Shoulders", [Muscle.FrontDelts, Muscle.SideDelts], [Muscle.RearDelts, Muscle.SideDelts]),
        ["trapezius"] = new("Traps", [Muscle.Traps], [Muscle.Traps]),
        ["upper-back"] = new("Lats and upper back", [], [Muscle.Lats, Muscle.UpperBack]),
        ["lower-back"] = new("Lower back", [], [Muscle.LowerBack]),
        ["biceps"] = new("Biceps", [Muscle.Biceps], []),
        ["triceps"] = new("Triceps", [Muscle.Triceps], [Muscle.Triceps]),
        ["forearm"] = new("Forearms", [Muscle.Forearms], [Muscle.Forearms]),
        ["abs"] = new("Abs", [Muscle.Abs], []),
        ["obliques"] = new("Obliques", [Muscle.Obliques], []),
        ["quadriceps"] = new("Quads", [Muscle.Quads], []),
        ["hamstring"] = new("Hamstrings", [], [Muscle.Hamstrings]),
        ["gluteal"] = new("Glutes", [], [Muscle.Glutes]),
        ["calves"] = new("Calves", [Muscle.Calves], [Muscle.Calves]),
        ["adductors"] = new("Adductors", [Muscle.Adductors], [Muscle.Adductors]),
    };

    /// <summary>The app muscles a region shows on a side ("front" or "back"); empty for regions the app doesn't track.</summary>
    public static IReadOnlyList<Muscle> MusclesOf(string side, string slug) =>
        Regions.TryGetValue(slug, out var e) ? (side == "front" ? e.Front : e.Back) : [];

    /// <summary>Exercises per cycle shown by a region: the sum of its muscles. Null for regions the app doesn't track.</summary>
    public static decimal? Value(string side, string slug, PlannedSpread planned)
    {
        var muscles = MusclesOf(side, slug);
        return muscles.Count == 0 ? null : muscles.Sum(m => planned.PerMuscle[m]);
    }

    /// <summary>The largest region value over both sides.</summary>
    public static decimal Max(PlannedSpread planned) =>
        AllRegions().Select(r => Value(r.Side, r.Slug, planned) ?? 0m).DefaultIfEmpty(0m).Max();

    /// <summary>Untracked → body grey; 0 → dim; otherwise by share of the largest value, in four accent steps.</summary>
    public static string Fill(decimal? value, decimal max)
    {
        if (value is not { } v) return "#292524";
        if (v == 0 || max == 0) return "#3a3533";
        var share = v / max;
        return share <= 0.25m ? "#ffd4b3" : share <= 0.5m ? "#ffb07a" : share <= 0.75m ? "#ff8a3d" : "#f2711f";
    }

    /// <summary>Region names with a planned value above 0, largest first ("Chest, Triceps, …").</summary>
    public static IReadOnlyList<string> PlannedNames(PlannedSpread planned) =>
        AllRegions()
            .Select(r => (Regions.TryGetValue(r.Slug, out var e) ? e.Name : null, Value: Value(r.Side, r.Slug, planned) ?? 0m))
            .Where(x => x.Item1 is not null && x.Value > 0)
            .GroupBy(x => x.Item1!)
            .Select(g => (Name: g.Key, Value: g.Max(x => x.Value)))
            .OrderByDescending(x => x.Value)
            .Select(x => x.Name)
            .ToList();

    /// <summary>How hard an exercise works a region: its strongest target among the region's muscles.</summary>
    public enum TargetLevel { Untracked, None, Secondary, Primary }

    public const string PrimaryFill = "#f2711f";
    public const string SecondaryFill = "#8f4a22";

    /// <summary>Primary when any of the region's muscles is a primary target (factor 1.0), else secondary when any is targeted at all.</summary>
    public static TargetLevel LevelOf(string side, string slug, IReadOnlyList<MuscleTarget> targets)
    {
        var muscles = MusclesOf(side, slug);
        if (muscles.Count == 0) return TargetLevel.Untracked;
        var factor = targets.Where(t => muscles.Contains(t.Muscle)).Select(t => t.Factor).DefaultIfEmpty(0m).Max();
        return factor >= 1.0m ? TargetLevel.Primary : factor > 0 ? TargetLevel.Secondary : TargetLevel.None;
    }

    public static string TargetFill(TargetLevel level) => level switch
    {
        TargetLevel.Primary => PrimaryFill,
        TargetLevel.Secondary => SecondaryFill,
        TargetLevel.None => "#3a3533",
        _ => "#292524",
    };

    private static IEnumerable<(string Side, string Slug)> AllRegions() =>
        BodyFigureArtwork.Front.Select(r => ("front", r.Slug)).Concat(BodyFigureArtwork.Back.Select(r => ("back", r.Slug)));
}
