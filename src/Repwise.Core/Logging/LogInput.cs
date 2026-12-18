using System.Globalization;

namespace Repwise.Core.Logging;

/// <summary>Parsing of the typed weight.</summary>
public static class LogInput
{
    public const decimal MaxWeightKg = 1000m;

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
}
