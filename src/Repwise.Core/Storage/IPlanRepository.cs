using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public interface IPlanRepository
{
    /// <summary>Plans that are not deleted, in the order they were created.</summary>
    Task<IReadOnlyList<WorkoutPlan>> GetAllAsync(bool includeArchived = false);
    /// <summary>Null when missing or deleted.</summary>
    Task<WorkoutPlan?> GetAsync(Guid id);
    /// <summary>Trims the name (must not be empty) and drops duplicate exercises.</summary>
    Task<WorkoutPlan> SaveAsync(WorkoutPlan plan);
    Task DeleteAsync(Guid id);
}
