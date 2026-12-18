using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

/// <summary>Rules for the one-exercise-at-a-time workout screen.</summary>
public static class WorkoutFocus
{
    public const double MinSwipePx = 50;

    /// <summary>Finger moving left goes to the next exercise, right to the previous; no wrapping.</summary>
    public static int Swipe(int index, int count, double dx, double dy)
    {
        if (Math.Abs(dx) < MinSwipePx || Math.Abs(dx) <= Math.Abs(dy)) return index;
        return Clamp(dx < 0 ? index + 1 : index - 1, count);
    }

    /// <summary>Where a reopened workout lands: the exercise of the most recently logged set.</summary>
    public static int StartIndex(IReadOnlyList<Guid> order, IReadOnlyList<WorkoutSet> sets)
    {
        var last = sets.MaxBy(s => s.Order);
        return last is null ? 0 : Math.Max(0, order.ToList().IndexOf(last.ExerciseId));
    }

    public static int Clamp(int index, int count) => count == 0 ? 0 : Math.Clamp(index, 0, count - 1);

    public static (int Done, int Total) PlanProgress(Workout workout, IReadOnlyList<WorkoutSet> sets)
    {
        var logged = sets.Select(s => s.ExerciseId).ToHashSet();
        return (workout.ExerciseIds.Count(logged.Contains), workout.ExerciseIds.Count);
    }
}
