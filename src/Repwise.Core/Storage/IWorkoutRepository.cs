using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public interface IWorkoutRepository
{
    Task<Workout?> GetActiveAsync();
    /// <summary>
    /// Starts a workout now, optionally from a plan (its name and exercises are copied).
    /// Throws InvalidOperationException if one is active.
    /// </summary>
    Task<Workout> StartAsync(WorkoutPlan? plan = null);
    /// <summary>Appends an exercise to the workout's list; does nothing if it is already listed.</summary>
    Task<Workout> AddExerciseAsync(Guid workoutId, Guid exerciseId);
    /// <summary>Puts <paramref name="toId"/> in <paramref name="fromId"/>'s place; if it is already listed, only removes fromId.</summary>
    Task<Workout> SwapExerciseAsync(Guid workoutId, Guid fromId, Guid toId);
    Task<Workout> RemoveExerciseAsync(Guid workoutId, Guid exerciseId);
    /// <summary>Moves an exercise to <paramref name="toIndex"/> (clamped) in this workout's list; the plan is untouched.</summary>
    Task<Workout> MoveExerciseAsync(Guid workoutId, Guid exerciseId, int toIndex);
    /// <summary>Changes start time (keeping the duration) and notes, on the latest stored workout.</summary>
    Task<Workout> UpdateDetailsAsync(Guid workoutId, DateTimeOffset startedAt, string? notes);
    /// <summary>Creates a finished workout in the past (EndedAt = startedAt).</summary>
    Task<Workout> CreatePastAsync(DateTimeOffset startedAt);
    Task<Workout> SaveAsync(Workout workout);
    Task<Workout> FinishAsync(Guid workoutId);
    /// <summary>Soft-deletes the workout and its sets.</summary>
    Task DeleteAsync(Guid workoutId);
    /// <summary>Non-deleted workouts, newest StartedAt first.</summary>
    Task<IReadOnlyList<Workout>> GetAllAsync();
    /// <summary>Non-deleted sets of a workout, by Order.</summary>
    Task<IReadOnlyList<WorkoutSet>> GetSetsAsync(Guid workoutId);
    /// <summary>Non-deleted sets of non-deleted workouts.</summary>
    Task<IReadOnlyList<WorkoutSet>> GetAllSetsAsync();
    Task<WorkoutSet> AddSetAsync(Guid workoutId, Guid exerciseId, decimal weightKg, int reps, bool isWarmup);
    Task<WorkoutSet> UpdateSetAsync(WorkoutSet set);
    Task DeleteSetAsync(Guid setId);
}
