using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

/// <summary>How far a rest is: <paramref name="Progress"/> from 0 to 1, and the time still to wait.</summary>
public readonly record struct RestState(double Progress, TimeSpan Left)
{
    public bool IsDone => Left == TimeSpan.Zero;

    /// <summary>"1:15 left" or "Rest done". A started second counts as left, so "0:00 left" never shows.</summary>
    public string Label => IsDone ? "Rest done" : $"{SetFormat.Elapsed(TimeSpan.FromSeconds(Math.Ceiling(Left.TotalSeconds)))} left";
}

/// <summary>The rest after a set. Worked out from the stored time of the set, so it survives closing the app.</summary>
public static class RestTimer
{
    /// <summary>The set logged last among a workout's live sets, warm-ups included.</summary>
    public static WorkoutSet? LastLogged(IReadOnlyList<WorkoutSet> sets) =>
        sets.OrderBy(s => s.CompletedAt).ThenBy(s => s.Order).LastOrDefault();

    /// <summary>The exercise's current rest time; 2:00 when it or its family is missing.</summary>
    public static int SecondsFor(Exercise? exercise, IReadOnlyList<ExerciseFamily> families) =>
        families.FirstOrDefault(f => f.Id == exercise?.FamilyId)?.RestSeconds ?? ExerciseFamily.DefaultRestSeconds;

    public static RestState At(DateTimeOffset loggedAt, int restSeconds, DateTimeOffset now)
    {
        var rest = TimeSpan.FromSeconds(restSeconds);
        var elapsed = now - loggedAt;
        // The phone's clock can be set back after a set was logged.
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        return elapsed >= rest ? new RestState(1, TimeSpan.Zero) : new RestState(elapsed / rest, rest - elapsed);
    }
}
