using Repwise.Core.Domain;
using Repwise.Core.Storage;

namespace Repwise.Tests.Support;

/// <summary>Test double for IndexedDB: keeps records per store, keyed by Id.</summary>
public sealed class InMemoryRecordStore : IRecordStore
{
    private readonly Dictionary<string, Dictionary<Guid, object>> _stores = new();

    private Dictionary<Guid, object> Store(string name) =>
        _stores.TryGetValue(name, out var s) ? s : _stores[name] = new();

    public Task<IReadOnlyList<T>> GetAllAsync<T>(string store) =>
        Task.FromResult<IReadOnlyList<T>>(Store(store).Values.Cast<T>().ToList());

    public Task PutAsync<T>(string store, T record) where T : Entity
    {
        Store(store)[record.Id] = record;
        return Task.CompletedTask;
    }

    public Task PutManyAsync<T>(string store, IReadOnlyList<T> records) where T : Entity
    {
        foreach (var r in records) Store(store)[r.Id] = r;
        return Task.CompletedTask;
    }

    public Task ReplaceAllAsync(IReadOnlyList<Exercise> exercises, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets, IReadOnlyList<WorkoutPlan> plans, IReadOnlyList<Routine> routines, IReadOnlyList<ExerciseFamily> families, IReadOnlyList<Profile>? profiles = null)
    {
        _stores[StoreNames.Exercises] = exercises.ToDictionary(e => e.Id, e => (object)e);
        _stores[StoreNames.Workouts] = workouts.ToDictionary(e => e.Id, e => (object)e);
        _stores[StoreNames.Sets] = sets.ToDictionary(e => e.Id, e => (object)e);
        _stores[StoreNames.Plans] = plans.ToDictionary(e => e.Id, e => (object)e);
        _stores[StoreNames.Routines] = routines.ToDictionary(e => e.Id, e => (object)e);
        _stores[StoreNames.Families] = families.ToDictionary(e => e.Id, e => (object)e);
        if (profiles is not null) _stores[StoreNames.Profile] = profiles.ToDictionary(e => e.Id, e => (object)e);
        return Task.CompletedTask;
    }

    public Task ClearAsync(string store)
    {
        Store(store).Clear();
        return Task.CompletedTask;
    }
}
