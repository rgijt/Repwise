using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

/// <summary>
/// Routines and their day changes. Every refusal throws <see cref="RoutineValidationException"/>
/// with a message for the user. "Today" is the local date of the injected TimeProvider.
/// </summary>
public interface IRoutineRepository
{
    /// <summary>Routines that are not deleted, in the order they were created.</summary>
    Task<IReadOnlyList<Routine>> GetAllAsync();
    /// <summary>Null when missing or deleted.</summary>
    Task<Routine?> GetAsync(Guid id);
    /// <summary>
    /// Saves name, dates and days. Validates them and refuses overlapping date ranges.
    /// Day changes are never taken from the argument: an existing routine keeps its stored changes.
    /// </summary>
    Task<Routine> SaveAsync(Routine routine);
    Task DeleteAsync(Guid id);

    Task<Routine> SkipAsync(Guid id, DateOnly date);
    /// <summary>A null plan replaces the day with rest.</summary>
    Task<Routine> ReplaceAsync(Guid id, DateOnly date, Guid? planId);
    Task<Routine> TradeAsync(Guid id, DateOnly date, DateOnly otherDate);
    /// <summary>Removes the date's change; for a trade, both sides. Does nothing if the date has no change.</summary>
    Task<Routine> UndoAsync(Guid id, DateOnly date);
}
