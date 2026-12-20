using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class ExerciseUsageTests
{
    private static readonly Guid Ex = Guid.NewGuid();

    private static bool Used(WorkoutSet[]? sets = null, Workout[]? workouts = null, WorkoutPlan[]? plans = null) =>
        ExerciseUsage.IsUsed(Ex, sets ?? [], workouts ?? [], plans ?? []);

    [Fact] public void Unused_WhenNothingReferencesIt() => Assert.False(Used());

    [Fact]
    public void Used_ByASet() =>
        Assert.True(Used(sets: [new WorkoutSet { Id = Guid.NewGuid(), ExerciseId = Ex }]));

    [Fact]
    public void DeletedSet_DoesNotCount() =>
        Assert.False(Used(sets: [new WorkoutSet { Id = Guid.NewGuid(), ExerciseId = Ex, DeletedAt = DateTimeOffset.UtcNow }]));

    [Fact]
    public void Used_ByWorkoutExerciseList() =>
        Assert.True(Used(workouts: [new Workout { Id = Guid.NewGuid(), ExerciseIds = [Ex] }]));

    [Fact]
    public void Used_ByWorkoutPlannedExercises() =>
        Assert.True(Used(workouts: [new Workout { Id = Guid.NewGuid(), PlannedExerciseIds = [Ex] }]));

    [Fact]
    public void DeletedWorkoutPlannedExercises_DoNotCount() =>
        Assert.False(Used(workouts: [new Workout { Id = Guid.NewGuid(), PlannedExerciseIds = [Ex], DeletedAt = DateTimeOffset.UtcNow }]));

    [Fact]
    public void Used_ByPlan() =>
        Assert.True(Used(plans: [new WorkoutPlan { Id = Guid.NewGuid(), Name = "P", ExerciseIds = [Ex] }]));

    [Fact]
    public void DeletedWorkoutAndPlan_DoNotCount()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.False(Used(
            workouts: [new Workout { Id = Guid.NewGuid(), ExerciseIds = [Ex], DeletedAt = now }],
            plans: [new WorkoutPlan { Id = Guid.NewGuid(), Name = "P", ExerciseIds = [Ex], DeletedAt = now }]));
    }
}
