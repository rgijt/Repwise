using Repwise.Core.Domain;
using Repwise.Core.Logging;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Logging;

public class WorkoutFocusTests
{
    [Theory]
    [InlineData(0, 3, -60, 5, 1)]
    [InlineData(1, 3, 60, 5, 0)]
    [InlineData(0, 3, 60, 0, 0)]
    [InlineData(2, 3, -60, 0, 2)]
    [InlineData(1, 3, -40, 0, 1)]
    [InlineData(1, 3, -60, 80, 1)]
    public void Swipe(int index, int count, double dx, double dy, int expected) =>
        Assert.Equal(expected, WorkoutFocus.Swipe(index, count, dx, dy));

    [Fact]
    public void StartIndex_IsLastLoggedExercise()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
        Assert.Equal(1, WorkoutFocus.StartIndex([a, b, c], [S(80, 8, exercise: c, order: 1), S(80, 8, exercise: b, order: 2)]));
    }

    [Fact]
    public void StartIndex_NoSets_IsZero() =>
        Assert.Equal(0, WorkoutFocus.StartIndex([Guid.NewGuid()], []));

    [Theory]
    [InlineData(3, 3, 2)]
    [InlineData(0, 0, 0)]
    [InlineData(1, 3, 1)]
    public void Clamp(int index, int count, int expected) =>
        Assert.Equal(expected, WorkoutFocus.Clamp(index, count));

    [Fact]
    public void PlanProgress_CountsListExercisesWithSets()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
        var workout = new Workout { Id = Guid.NewGuid(), PlanId = Guid.NewGuid(), ExerciseIds = [a, b, c] };

        var progress = WorkoutFocus.PlanProgress(workout, [S(80, 8, exercise: b), S(80, 8, exercise: b), S(10, 10, exercise: Guid.NewGuid())]);

        Assert.Equal((1, 3), progress);
    }

    [Theory]
    [InlineData(0, 3, 0, 0)]
    [InlineData(0, 3, 30, 1)]
    [InlineData(0, 3, 89.6, 2)]
    [InlineData(0, 3, 500, 2)]
    [InlineData(2, 3, -60, 1)]
    [InlineData(2, 3, -500, 0)]
    [InlineData(1, 3, 20, 1)]
    public void DragTarget_MovesOneRowPerRowHeight(int start, int count, double dy, int expected) =>
        Assert.Equal(expected, WorkoutFocus.DragTarget(start, count, dy, rowHeight: 56));

    [Theory]
    [InlineData(0, -40, true)]
    [InlineData(10, -40, true)]
    [InlineData(0, -20, false)]
    [InlineData(0, 40, false)]
    [InlineData(60, -40, false)]
    public void IsSwipeUp(double dx, double dy, bool expected) =>
        Assert.Equal(expected, WorkoutFocus.IsSwipeUp(dx, dy));
}
