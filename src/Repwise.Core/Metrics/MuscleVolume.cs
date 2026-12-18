using Repwise.Core.Domain;

namespace Repwise.Core.Metrics;

/// <param name="ExerciseNames">Exercises with a primary target in this body part, in order first performed.</param>
public sealed record BodyPartSummary(
    BodyPart BodyPart,
    decimal Sets,
    IReadOnlyList<string> ExerciseNames,
    IReadOnlyDictionary<Muscle, decimal> SetsPerMuscle);

public sealed record MuscleReport(
    Period Period,
    IReadOnlyDictionary<Muscle, decimal> SetsPerMuscle,
    IReadOnlyList<BodyPartSummary> BodyParts,
    IReadOnlyList<Muscle> UntrainedMuscles,
    IReadOnlyList<BodyPart> UntrainedBodyParts)
{
    public decimal AverageSetsPerWeek(Muscle muscle) => SetsPerMuscle[muscle] / Period.Weeks;
}

public static class MuscleVolume
{
    /// <summary>
    /// Weighted working sets per muscle (primary 1.0, secondary 0.5) for workouts whose local start date is in the period.
    /// </summary>
    public static MuscleReport Compute(Period period, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets,
        IReadOnlyDictionary<Guid, Exercise> exercises, TimeZoneInfo timeZone)
    {
        var inPeriod = workouts
            .Where(w => w.DeletedAt is null && period.Contains(Periods.LocalDate(w.StartedAt, timeZone)))
            .ToDictionary(w => w.Id);

        var performed = sets
            .Where(s => s.DeletedAt is null && !s.IsWarmup && inPeriod.ContainsKey(s.WorkoutId) && exercises.ContainsKey(s.ExerciseId))
            .OrderBy(s => inPeriod[s.WorkoutId].StartedAt).ThenBy(s => s.Order)
            .Select(s => exercises[s.ExerciseId])
            .ToList();

        var perMuscle = Enum.GetValues<Muscle>().ToDictionary(m => m, _ => 0m);
        foreach (var target in performed.SelectMany(e => e.Targets))
            perMuscle[target.Muscle] += target.Factor;

        var bodyParts = Enum.GetValues<BodyPart>().Select(part =>
        {
            var muscles = MuscleGroups.MusclesOf(part).ToDictionary(m => m, m => perMuscle[m]);
            // Each set counts once per body part, with its largest factor there: 4 squat sets = 4 leg sets.
            var partSets = performed.Sum(e => e.Targets
                .Where(t => MuscleGroups.BodyPartOf(t.Muscle) == part)
                .Select(t => t.Factor)
                .DefaultIfEmpty(0m)
                .Max());
            var names = performed
                .Where(e => e.Targets.Any(t => t.Factor >= 1.0m && MuscleGroups.BodyPartOf(t.Muscle) == part))
                .Select(e => e.Name)
                .Distinct()
                .ToList();
            return new BodyPartSummary(part, partSets, names, muscles);
        }).ToList();

        return new MuscleReport(
            period,
            perMuscle,
            bodyParts,
            perMuscle.Where(kv => kv.Value == 0).Select(kv => kv.Key).ToList(),
            bodyParts.Where(b => b.Sets == 0).Select(b => b.BodyPart).ToList());
    }
}
