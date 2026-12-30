using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public sealed class PlanRepository(IRecordStore store, TimeProvider time) : IPlanRepository
{
    private async Task<IEnumerable<WorkoutPlan>> Live() =>
        (await store.GetAllAsync<WorkoutPlan>(StoreNames.Plans)).Where(p => p.DeletedAt is null);

    public async Task<IReadOnlyList<WorkoutPlan>> GetAllAsync(bool includeArchived = false) =>
        (await Live()).Where(p => includeArchived || !p.IsArchived).OrderBy(p => p.CreatedAt).ToList();

    public async Task<WorkoutPlan?> GetAsync(Guid id) => (await Live()).SingleOrDefault(p => p.Id == id);

    public async Task<WorkoutPlan> SaveAsync(WorkoutPlan plan)
    {
        var name = plan.Name?.Trim() ?? string.Empty;
        if (name.Length == 0) throw new ArgumentException("A plan needs a name.", nameof(plan));

        var now = time.GetUtcNow();
        var exerciseIds = plan.ExerciseIds.Distinct().ToList();
        var saved = plan with
        {
            Name = name,
            ExerciseIds = exerciseIds,
            SetsPerExercise = exerciseIds.Where(plan.SetsPerExercise.ContainsKey).ToDictionary(id => id, plan.SetsFor),
            CreatedAt = plan.CreatedAt == default ? now : plan.CreatedAt,
            UpdatedAt = now,
        };
        await store.PutAsync(StoreNames.Plans, saved);
        return saved;
    }

    public async Task DeleteAsync(Guid id)
    {
        var plan = (await store.GetAllAsync<WorkoutPlan>(StoreNames.Plans)).Single(p => p.Id == id);
        var now = time.GetUtcNow();
        await store.PutAsync(StoreNames.Plans, plan with { DeletedAt = now, UpdatedAt = now });
    }
}
