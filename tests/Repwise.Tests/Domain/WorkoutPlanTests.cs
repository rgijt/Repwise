using System.Text.Json;
using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class WorkoutPlanTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void OldWorkoutJson_DeserializesWithEmptyPlanFields()
    {
        var json = """{"id":"6b0b8f43-58c4-4d0c-a2a8-5b1c2f1f0a11","startedAt":"2026-12-01T10:00:00+00:00"}""";

        var workout = JsonSerializer.Deserialize<Workout>(json, Web)!;

        Assert.Null(workout.PlanId);
        Assert.Null(workout.PlanName);
        Assert.NotNull(workout.PlannedExerciseIds);
        Assert.Empty(workout.PlannedExerciseIds);
        Assert.NotNull(workout.ExerciseIds);
        Assert.Empty(workout.ExerciseIds);
    }

    [Fact]
    public void Workout_RoundTripsPlanFields()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
        var workout = new Workout
        {
            Id = Guid.NewGuid(),
            PlanId = Guid.NewGuid(),
            PlanName = "Chest day",
            PlannedExerciseIds = [a, b],
            ExerciseIds = [c, b],
        };

        var back = JsonSerializer.Deserialize<Workout>(JsonSerializer.Serialize(workout, Web), Web)!;

        Assert.Equal(workout.PlanId, back.PlanId);
        Assert.Equal("Chest day", back.PlanName);
        Assert.Equal([a, b], back.PlannedExerciseIds);
        Assert.Equal([c, b], back.ExerciseIds);
    }

    [Fact]
    public void Plan_DefaultsToEmptyList()
    {
        var plan = new WorkoutPlan { Id = Guid.NewGuid(), Name = "Back" };
        Assert.Empty(plan.ExerciseIds);
        Assert.False(plan.IsArchived);
    }
}
