namespace Repwise.Core.Metrics;

/// <summary>
/// One number (kg) combining weight and reps so different sets can be compared.
/// Epley: weight × (1 + reps / 30); 1 rep = weight. No rep cap.
/// This is the only place the formula lives: swap it here (e.g. Lombardi: weight × reps^0.10).
/// Shown in the UI as "score", never as "1RM".
/// </summary>
public static class SetScore
{
    public static decimal Calculate(decimal weightKg, int reps) =>
        reps <= 1 ? weightKg : weightKg * (1 + reps / 30m);
}
