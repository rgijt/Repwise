using Repwise.Core.Domain;
using Repwise.Core.Storage;

namespace Repwise.Tests.Support;

/// <summary>
/// Wraps a store so writes can be held "in flight" (like a slow IndexedDB transaction),
/// and counts reads per store.
/// </summary>
public sealed class GatedRecordStore(IRecordStore inner) : IRecordStore
{
    private TaskCompletionSource? _gate;
    public Dictionary<string, int> Reads { get; } = new();
    public int Clears { get; private set; }

    /// <summary>Hold every write until <see cref="Release"/>.</summary>
    public void Hold() => _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release() => _gate?.TrySetResult();

    private async Task Wait()
    {
        if (_gate is { } g) await g.Task;
    }

    public Task<IReadOnlyList<T>> GetAllAsync<T>(string store)
    {
        Reads[store] = Reads.GetValueOrDefault(store) + 1;
        return inner.GetAllAsync<T>(store);
    }

    public async Task PutAsync<T>(string store, T record) where T : Entity
    {
        await Wait();
        await inner.PutAsync(store, record);
    }

    public async Task PutManyAsync<T>(string store, IReadOnlyList<T> records) where T : Entity
    {
        await Wait();
        await inner.PutManyAsync(store, records);
    }

    public async Task ClearAsync(string store)
    {
        Clears++;
        await Wait();
        await inner.ClearAsync(store);
    }

    public async Task ReplaceAllAsync(IReadOnlyList<Exercise> exercises, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets, IReadOnlyList<WorkoutPlan> plans, IReadOnlyList<Routine> routines, IReadOnlyList<ExerciseFamily> families, IReadOnlyList<Profile>? profiles = null)
    {
        await Wait();
        await inner.ReplaceAllAsync(exercises, workouts, sets, plans, routines, families, profiles);
    }
}
