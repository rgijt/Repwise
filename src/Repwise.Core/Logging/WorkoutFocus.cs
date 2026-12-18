using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

/// <summary>Rules for the one-exercise-at-a-time workout screen.</summary>
public static class WorkoutFocus
{
    public const double MinSwipePx = 50;
    public const double MinSwipeUpPx = 30;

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

    /// <summary>An upward drag on the panel handle: mostly vertical and at least <see cref="MinSwipeUpPx"/>.</summary>
    public static bool IsSwipeUp(double dx, double dy) => dy <= -MinSwipeUpPx && Math.Abs(dy) > Math.Abs(dx);

    /// <summary>The row a dragged row lands on after moving <paramref name="dy"/> pixels.</summary>
    public static int DragTarget(int start, int count, double dy, double rowHeight) =>
        Clamp(start + (int)Math.Round(dy / rowHeight, MidpointRounding.AwayFromZero), count);

    public static int Clamp(int index, int count) => count == 0 ? 0 : Math.Clamp(index, 0, count - 1);

    public static (int Done, int Total) PlanProgress(Workout workout, IReadOnlyList<WorkoutSet> sets)
    {
        var logged = sets.Select(s => s.ExerciseId).ToHashSet();
        return (workout.ExerciseIds.Count(logged.Contains), workout.ExerciseIds.Count);
    }
}
