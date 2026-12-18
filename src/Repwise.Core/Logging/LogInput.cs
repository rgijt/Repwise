using System.Globalization;

namespace Repwise.Core.Logging;

/// <summary>Parsing of typed set values. Weight is typed by hand; reps also have ± buttons.</summary>
public static class LogInput
{
    public const int RepsStep = 1;
    public const decimal MaxWeightKg = 1000m;
    public const int MinReps = 1;
    public const int MaxReps = 200;

    /// <summary>
    /// Accepts "82.5" and "82,5" (Dutch keyboards) regardless of culture, rounds to the nearest 0.25 kg,
    /// and allows 0–1000 kg.
    /// </summary>
    public static bool TryParseWeight(string? text, out decimal kg)
    {
        kg = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var normalized = text.Trim().Replace(',', '.');
        if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return false;
        var rounded = Math.Round(value * 4, MidpointRounding.AwayFromZero) / 4;
        if (rounded > MaxWeightKg) return false;
        kg = rounded;
        return true;
    }

    /// <summary>Whole numbers from 1 to 200.</summary>
    public static bool TryParseReps(string? text, out int reps)
    {
        reps = 0;
        if (!int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value)) return false;
        if (value is < MinReps or > MaxReps) return false;
        reps = value;
        return true;
    }
}
