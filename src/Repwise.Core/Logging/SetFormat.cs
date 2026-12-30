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

    /// <summary>A local time of day: "18:42", or "6:42 PM" on the 12-hour clock.</summary>
    public static string Clock(DateTimeOffset local, bool twelveHour) =>
        local.ToString(twelveHour ? "h:mm tt" : "HH:mm", CultureInfo.InvariantCulture);

    /// <summary>
    /// When a set was logged, in <paramref name="zone"/>: "18:42", or "29 Dec, 20:15" when that is another day
    /// than the workout's. Null without a stored time.
    /// </summary>
    public static string? LoggedAt(DateTimeOffset completedAt, DateTimeOffset workoutStartedAt, bool twelveHour, TimeZoneInfo zone)
    {
        if (completedAt == default) return null;
        var logged = TimeZoneInfo.ConvertTime(completedAt, zone);
        var time = Clock(logged, twelveHour);
        return logged.Date == TimeZoneInfo.ConvertTime(workoutStartedAt, zone).Date
            ? time
            : $"{logged.ToString("d MMM", CultureInfo.CurrentCulture)}, {time}";
    }

    /// <summary>"12 Dec · 80 kg × 8", or "12 Dec · BW + 10 kg × 8" for a bodyweight exercise.</summary>
    public static string Recent(RecentSet recent, ProgressionType type = ProgressionType.Weighted) =>
        $"{recent.Date.ToLocalTime().ToString("d MMM", CultureInfo.CurrentCulture)} · {Entry(recent.Set, type)}";

    /// <summary>One set: "80 kg × 8"; bodyweight "BW × 10" or "BW + 10 kg × 8"; assisted "20 kg assist × 8".</summary>
    public static string Entry(WorkoutSet set, ProgressionType type) => type switch
    {
        ProgressionType.Bodyweight when set.WeightKg == 0 => $"BW × {set.Reps}",
        ProgressionType.Bodyweight => $"BW + {Kg(set.WeightKg)} kg × {set.Reps}",
        ProgressionType.Assisted => $"{Kg(set.WeightKg)} kg assist × {set.Reps}",
        _ => $"{Kg(set.WeightKg)} kg × {set.Reps}",
    };
}
