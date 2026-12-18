using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public interface IWorkoutRepository
{
    Task<Workout?> GetActiveAsync();
    /// <summary>Starts a workout now. Throws InvalidOperationException if one is active.</summary>
    Task<Workout> StartAsync();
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
