using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public interface IExerciseRepository
{
    /// <summary>Non-deleted exercises ordered by name; archived ones only when asked.</summary>
    Task<IReadOnlyList<Exercise>> GetAllAsync(bool includeArchived = false);
    /// <summary>Returns archived exercises too; null when missing or deleted.</summary>
    Task<Exercise?> GetAsync(Guid id);
    /// <summary>Sets CreatedAt on first save and UpdatedAt on every save.</summary>
    Task<Exercise> SaveAsync(Exercise exercise);
    /// <summary>Adds seed exercises whose Id is not stored yet. Never overwrites.</summary>
    Task EnsureSeededAsync();
}
