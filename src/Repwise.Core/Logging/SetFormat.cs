using System.Globalization;
using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

public static class SetFormat
{
    /// <summary>Weight in the current culture, e.g. "82.5" or "82,5".</summary>
    public static string Kg(decimal kg) => kg.ToString("0.##", CultureInfo.CurrentCulture);

    /// <summary>"80 kg × 8, 8, 7" when all sets share a weight, else "80×8, 80×8, 82.5×6".</summary>
    public static string Compact(IReadOnlyList<WorkoutSet> sets)
    {
        if (sets.Count == 0) return "";
        return sets.All(s => s.WeightKg == sets[0].WeightKg)
            ? $"{Kg(sets[0].WeightKg)} kg × {string.Join(", ", sets.Select(s => s.Reps))}"
            : string.Join(", ", sets.Select(s => $"{Kg(s.WeightKg)}×{s.Reps}"));
    }

    /// <summary>"42:17" under an hour, "1:05:30" from an hour.</summary>
    public static string Elapsed(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        return elapsed.TotalHours >= 1 ? $@"{(int)elapsed.TotalHours}:{elapsed:mm\:ss}" : elapsed.ToString(@"m\:ss");
    }

    /// <summary>"12 Dec · 80 kg × 8".</summary>
    public static string Recent(RecentSet recent) =>
        $"{recent.Date.ToLocalTime().ToString("d MMM", CultureInfo.CurrentCulture)} · {Kg(recent.Set.WeightKg)} kg × {recent.Set.Reps}";
}
