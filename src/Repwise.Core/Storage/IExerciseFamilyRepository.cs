using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

/// <summary>
/// Exercise families and their variations. Every refusal throws <see cref="FamilyValidationException"/>
/// with a message for the user, before anything is written.
/// </summary>
public interface IExerciseFamilyRepository
{
    /// <summary>Families that are not deleted, ordered by name.</summary>
    Task<IReadOnlyList<ExerciseFamily>> GetAllAsync();
    /// <summary>Null when the family is missing or deleted.</summary>
    Task<ExerciseFamily?> GetAsync(Guid id);
    /// <summary>Variations that are not deleted (archived included), ordered by name.</summary>
    Task<IReadOnlyList<Exercise>> GetVariationsAsync(Guid familyId);
    /// <summary>
    /// Validates, then writes the family and the given variations (named, targeted and linked to the family).
    /// Variations not passed are left untouched. A variation passed with DeletedAt set is written as is.
    /// </summary>
    Task<(ExerciseFamily Family, IReadOnlyList<Exercise> Variations)> SaveAsync(ExerciseFamily family, IReadOnlyList<Exercise> variations);
    /// <summary>
    /// Removes the exercise: each variation with history (including archived plans) is archived, the rest are deleted;
    /// the family is deleted only when nothing was archived.
    /// </summary>
    Task RemoveAsync(Guid familyId);
}
