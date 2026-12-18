using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public sealed class WorkoutRepository(IRecordStore store, TimeProvider time) : IWorkoutRepository
{
    // Serializes read-then-write operations so a double tap can't start two workouts
    // or give two sets the same Order while an IndexedDB write is still in flight.
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private Task<IReadOnlyList<Workout>> RawWorkouts() => store.GetAllAsync<Workout>(StoreNames.Workouts);
    private Task<IReadOnlyList<WorkoutSet>> RawSets() => store.GetAllAsync<WorkoutSet>(StoreNames.Sets);

    public async Task<Workout?> GetActiveAsync() =>
        (await RawWorkouts()).Where(w => w.DeletedAt is null && w.IsActive).MaxBy(w => w.StartedAt);

    public async Task<Workout> StartAsync()
    {
        await _writeLock.WaitAsync();
        try
        {
            if (await GetActiveAsync() is not null)
                throw new InvalidOperationException("A workout is already in progress.");
            return await SaveAsync(new Workout { Id = Guid.NewGuid(), StartedAt = time.GetUtcNow() });
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public Task<Workout> CreatePastAsync(DateTimeOffset startedAt) =>
        SaveAsync(new Workout { Id = Guid.NewGuid(), StartedAt = startedAt, EndedAt = startedAt });

    public async Task<Workout> SaveAsync(Workout workout)
    {
        var saved = Stamp(workout);
        await store.PutAsync(StoreNames.Workouts, saved);
        return saved;
    }

    public async Task<Workout> FinishAsync(Guid workoutId)
    {
        var workout = await GetWorkout(workoutId);
        return await SaveAsync(workout with { EndedAt = time.GetUtcNow() });
    }

    public async Task DeleteAsync(Guid workoutId)
    {
        var now = time.GetUtcNow();
        var workout = await GetWorkout(workoutId);
        var sets = (await RawSets())
            .Where(s => s.WorkoutId == workoutId && s.DeletedAt is null)
            .Select(s => Stamp(s) with { DeletedAt = now })
            .ToList();
        if (sets.Count > 0) await store.PutManyAsync(StoreNames.Sets, sets);
        await SaveAsync(workout with { DeletedAt = now });
    }

    public async Task<IReadOnlyList<Workout>> GetAllAsync() =>
        (await RawWorkouts()).Where(w => w.DeletedAt is null).OrderByDescending(w => w.StartedAt).ToList();

    public async Task<IReadOnlyList<WorkoutSet>> GetSetsAsync(Guid workoutId) =>
        (await RawSets()).Where(s => s.WorkoutId == workoutId && s.DeletedAt is null).OrderBy(s => s.Order).ToList();

    public async Task<IReadOnlyList<WorkoutSet>> GetAllSetsAsync()
    {
        var live = (await RawWorkouts()).Where(w => w.DeletedAt is null).Select(w => w.Id).ToHashSet();
        return (await RawSets()).Where(s => s.DeletedAt is null && live.Contains(s.WorkoutId)).ToList();
    }

    public async Task<WorkoutSet> AddSetAsync(Guid workoutId, Guid exerciseId, decimal weightKg, int reps, bool isWarmup)
    {
        await _writeLock.WaitAsync();
        try
        {
            return await AddSetLocked(workoutId, exerciseId, weightKg, reps, isWarmup);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task<WorkoutSet> AddSetLocked(Guid workoutId, Guid exerciseId, decimal weightKg, int reps, bool isWarmup)
    {
        var order = (await RawSets()).Where(s => s.WorkoutId == workoutId).Select(s => s.Order).DefaultIfEmpty(0).Max() + 1;
        var set = Stamp(new WorkoutSet
        {
            Id = Guid.NewGuid(),
            WorkoutId = workoutId,
            ExerciseId = exerciseId,
            Order = order,
            WeightKg = weightKg,
            Reps = reps,
            IsWarmup = isWarmup,
            CompletedAt = time.GetUtcNow(),
        });
        await store.PutAsync(StoreNames.Sets, set);
        return set;
    }

    public async Task<WorkoutSet> UpdateSetAsync(WorkoutSet set)
    {
        var saved = Stamp(set);
        await store.PutAsync(StoreNames.Sets, saved);
        return saved;
    }

    public async Task DeleteSetAsync(Guid setId)
    {
        var set = (await RawSets()).Single(s => s.Id == setId);
        await UpdateSetAsync(set with { DeletedAt = time.GetUtcNow() });
    }

    private async Task<Workout> GetWorkout(Guid id) =>
        (await RawWorkouts()).SingleOrDefault(w => w.Id == id)
        ?? throw new InvalidOperationException($"Workout {id} not found.");

    private T Stamp<T>(T entity) where T : Entity
    {
        var now = time.GetUtcNow();
        return entity with { CreatedAt = entity.CreatedAt == default ? now : entity.CreatedAt, UpdatedAt = now };
    }
}
