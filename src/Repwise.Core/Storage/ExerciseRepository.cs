using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public sealed class ExerciseRepository(IRecordStore store, TimeProvider time) : IExerciseRepository
{
    public async Task<IReadOnlyList<Exercise>> GetAllAsync(bool includeArchived = false) =>
        (await store.GetAllAsync<Exercise>(StoreNames.Exercises))
            .Where(e => e.DeletedAt is null && (includeArchived || !e.IsArchived))
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public async Task<Exercise?> GetAsync(Guid id) =>
        (await store.GetAllAsync<Exercise>(StoreNames.Exercises)).FirstOrDefault(e => e.Id == id && e.DeletedAt is null);

    public async Task<Exercise> SaveAsync(Exercise exercise)
    {
        var now = time.GetUtcNow();
        var saved = exercise with
        {
            CreatedAt = exercise.CreatedAt == default ? now : exercise.CreatedAt,
            UpdatedAt = now,
        };
        await store.PutAsync(StoreNames.Exercises, saved);
        return saved;
    }

    public async Task EnsureSeededAsync()
    {
        var existing = (await store.GetAllAsync<Exercise>(StoreNames.Exercises)).Select(e => e.Id).ToHashSet();
        var now = time.GetUtcNow();
        var missing = SeedCatalog.Exercises
            .Where(s => !existing.Contains(s.Id))
            .Select(s => s with { CreatedAt = now, UpdatedAt = now })
            .ToList();
        if (missing.Count > 0)
            await store.PutManyAsync(StoreNames.Exercises, missing);
    }
}
