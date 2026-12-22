using System.Globalization;

namespace Repwise.Core.Logging;

/// <summary>Parsing of the typed weight.</summary>
public static class WeightInput
{
    public const decimal MaxWeightKg = 1000m;

    /// <summary>
    /// Accepts "82.5" and "82,5" (Dutch keyboards) regardless of culture, keeps up to two decimals as typed
    /// (more are rounded to the nearest 0.01 kg), and allows 0–1000 kg.
    /// </summary>
    public static bool TryParse(string? text, out decimal kg)
    {
        kg = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var normalized = text.Trim().Replace(',', '.');
        if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return false;
        var rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
        if (rounded > MaxWeightKg) return false;
        kg = rounded;
        return true;
    }
}
