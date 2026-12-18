using Repwise.Core.Domain;

namespace Repwise.Tests.Support;

/// <summary>Builders for test sets and workouts.</summary>
public static class Sets
{
    public static WorkoutSet S(decimal kg, int reps, bool warmup = false, Guid? workout = null, Guid? exercise = null, int order = 0) => new()
    {
        Id = Guid.NewGuid(),
        WorkoutId = workout ?? Guid.Empty,
        ExerciseId = exercise ?? Guid.Empty,
        WeightKg = kg,
        Reps = reps,
        IsWarmup = warmup,
        Order = order,
    };

    public static Workout W(DateTimeOffset startedAt, bool deleted = false) => new()
    {
        Id = Guid.NewGuid(),
        StartedAt = startedAt,
        EndedAt = startedAt.AddHours(1),
        DeletedAt = deleted ? startedAt : null,
    };
}
