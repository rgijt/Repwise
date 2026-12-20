using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public static class StoreNames
{
    public const string Exercises = "exercises";
    public const string Workouts = "workouts";
    public const string Sets = "sets";
    public const string Plans = "plans";
    public const string Routines = "routines";
    public const string Families = "families";
}

/// <summary>Raw persistent storage (IndexedDB in the app). Returns soft-deleted records too.</summary>
public interface IRecordStore
{
    Task<IReadOnlyList<T>> GetAllAsync<T>(string store);
    /// <summary>Insert or replace by Id. Completes when the write is durable.</summary>
    Task PutAsync<T>(string store, T record) where T : Entity;
    Task PutManyAsync<T>(string store, IReadOnlyList<T> records) where T : Entity;
    Task ClearAsync(string store);
    /// <summary>
    /// Replaces the contents of all stores in one atomic operation:
    /// either everything is replaced or nothing changes.
    /// </summary>
    Task ReplaceAllAsync(IReadOnlyList<Exercise> exercises, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets, IReadOnlyList<WorkoutPlan> plans, IReadOnlyList<Routine> routines, IReadOnlyList<ExerciseFamily> families);
}
