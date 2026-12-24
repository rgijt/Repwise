using Repwise.Core.Domain;

namespace Repwise.Core.Metrics;

/// <param name="First">The first session ever, also when it is before the period.</param>
/// <param name="Latest">The latest session in the period; the same session as <paramref name="First"/> when there is nothing to compare.</param>
public sealed record ExerciseStrength(Exercise Exercise, SessionProgress First, SessionProgress Latest);

/// <param name="Exercises">Exercises with a primary target in this body part, in order first performed in the period.</param>
public sealed record BodyPartSummary(
    BodyPart BodyPart,
    decimal Sets,
    IReadOnlyList<ExerciseStrength> Exercises,
    IReadOnlyDictionary<Muscle, decimal> SetsPerMuscle)
{
    public IReadOnlyList<string> ExerciseNames => Exercises.Select(e => e.Exercise.Name).Distinct().ToList();
}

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

        var strength = performed.DistinctBy(e => e.Id).ToDictionary(e => e.Id, e =>
        {
            var sessions = ExerciseProgress.Build(e, workouts, sets);
            return new ExerciseStrength(e, sessions[0], sessions.Last(x => inPeriod.ContainsKey(x.WorkoutId)));
        });

        var bodyParts = Enum.GetValues<BodyPart>().Select(part =>
        {
            var muscles = MuscleGroups.MusclesOf(part).ToDictionary(m => m, m => perMuscle[m]);
            // Each set counts once per body part, with its largest factor there: 4 squat sets = 4 leg sets.
            var partSets = performed.Sum(e => e.Targets
                .Where(t => MuscleGroups.BodyPartOf(t.Muscle) == part)
                .Select(t => t.Factor)
                .DefaultIfEmpty(0m)
                .Max());
            var primary = performed
                .Where(e => e.Targets.Any(t => t.Factor >= 1.0m && MuscleGroups.BodyPartOf(t.Muscle) == part))
                .DistinctBy(e => e.Id)
                .Select(e => strength[e.Id])
                .ToList();
            return new BodyPartSummary(part, partSets, primary, muscles);
        }).ToList();

        return new MuscleReport(
            period,
            perMuscle,
            bodyParts,
            perMuscle.Where(kv => kv.Value == 0).Select(kv => kv.Key).ToList(),
            bodyParts.Where(b => b.Sets == 0).Select(b => b.BodyPart).ToList());
    }
}
