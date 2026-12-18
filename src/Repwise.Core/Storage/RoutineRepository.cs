using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public sealed class RoutineRepository(IRecordStore store, TimeProvider time) : IRoutineRepository
{
    /// <summary>Every read-then-write goes through this, so concurrent edits never overwrite each other.</summary>
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    private async Task<List<Routine>> Live() =>
        (await store.GetAllAsync<Routine>(StoreNames.Routines)).Where(r => r.DeletedAt is null).ToList();

    public async Task<IReadOnlyList<Routine>> GetAllAsync() => (await Live()).OrderBy(r => r.CreatedAt).ToList();

    public async Task<Routine?> GetAsync(Guid id) => (await Live()).SingleOrDefault(r => r.Id == id);

    public Task<Routine> SaveAsync(Routine routine) => Locked(async () =>
    {
        var name = routine.Name?.Trim() ?? string.Empty;
        if (name.Length == 0) Fail("A routine needs a name.");
        if (routine.StartDate is null && routine.EndDate is not null) Fail("Set a start date before an end date.");
        if (routine.EndDate < routine.StartDate) Fail("The end date can't be before the start date.");
        if (routine.StartDate is not null && routine.Days.Count == 0) Fail("Add at least one day before setting a start date.");

        var live = await Live();
        var other = live.FirstOrDefault(r => r.Id != routine.Id && RoutineSchedule.Overlaps(r, routine));
        if (other is not null) Fail($"These dates overlap with “{other.Name}”. Only one routine can run at a time.");

        var stored = live.SingleOrDefault(r => r.Id == routine.Id);
        var now = time.GetUtcNow();
        var saved = routine with
        {
            Name = name,
            Days = routine.Days.ToList(),
            Changes = stored?.Changes ?? [],
            CreatedAt = stored?.CreatedAt ?? (routine.CreatedAt == default ? now : routine.CreatedAt),
            UpdatedAt = now,
        };
        await store.PutAsync(StoreNames.Routines, saved);
        return saved;
    });

    public Task DeleteAsync(Guid id) => Locked(async () =>
    {
        var routine = (await store.GetAllAsync<Routine>(StoreNames.Routines)).Single(r => r.Id == id);
        var now = time.GetUtcNow();
        await store.PutAsync(StoreNames.Routines, routine with { DeletedAt = now, UpdatedAt = now });
        return routine;
    });

    public Task<Routine> SkipAsync(Guid id, DateOnly date) =>
        Change(id, r => { Changeable(r, date); return [new(date, DayChangeKind.Skip)]; });

    public Task<Routine> ReplaceAsync(Guid id, DateOnly date, Guid? planId) =>
        Change(id, r => { Changeable(r, date); return [new(date, DayChangeKind.Replace, planId)]; });

    public Task<Routine> TradeAsync(Guid id, DateOnly date, DateOnly otherDate) => Change(id, r =>
    {
        if (date == otherDate) Fail("Pick a different day to trade with.");
        Changeable(r, date);
        Changeable(r, otherDate);
        return [new(date, DayChangeKind.Trade, OtherDate: otherDate), new(otherDate, DayChangeKind.Trade, OtherDate: date)];
    });

    public Task<Routine> UndoAsync(Guid id, DateOnly date) => Locked(async () =>
    {
        var routine = await Required(id);
        var change = routine.Changes.FirstOrDefault(c => c.Date == date);
        if (change is null) return routine;

        var remove = change is { Kind: DayChangeKind.Trade, OtherDate: { } other } ? new[] { date, other } : [date];
        return await Put(routine with { Changes = routine.Changes.Where(c => !remove.Contains(c.Date)).ToList() });
    });

    /// <summary>
    /// Validates through <paramref name="entries"/> (which throws on refusal) and appends what it returns.
    /// Entries left on those dates no longer have any effect (a trade whose other side fell outside the
    /// routine), so they are dropped together with their other side.
    /// </summary>
    private Task<Routine> Change(Guid id, Func<Routine, RoutineDayChange[]> entries) => Locked(async () =>
    {
        var routine = await Required(id);
        var added = entries(routine);
        var stale = routine.Changes.Where(c => added.Any(a => a.Date == c.Date))
            .SelectMany(c => c.OtherDate is { } other ? new[] { c.Date, other } : [c.Date])
            .ToHashSet();
        return await Put(routine with { Changes = [.. routine.Changes.Where(c => !stale.Contains(c.Date)), .. added] });
    });

    private void Changeable(Routine routine, DateOnly date)
    {
        if (date < Today) Fail("Past days can't be changed.");
        if (!RoutineSchedule.Covers(routine, date)) Fail("This day is outside the routine.");
        // Only a change that still has an effect counts; an ignored trade leaves the day free.
        if (RoutineSchedule.Resolve(routine, date)!.IsChanged) Fail("This day already has a change. Undo it first.");
    }

    private async Task<Routine> Required(Guid id) =>
        (await Live()).SingleOrDefault(r => r.Id == id) ?? throw new InvalidOperationException($"Routine {id} not found.");

    private async Task<Routine> Put(Routine routine)
    {
        var saved = routine with { UpdatedAt = time.GetUtcNow() };
        await store.PutAsync(StoreNames.Routines, saved);
        return saved;
    }

    private async Task<T> Locked<T>(Func<Task<T>> action)
    {
        await _writeLock.WaitAsync();
        try { return await action(); }
        finally { _writeLock.Release(); }
    }

    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    private static void Fail(string message) => throw new RoutineValidationException(message);
}
