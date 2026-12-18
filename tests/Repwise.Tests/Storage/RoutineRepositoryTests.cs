using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

public class RoutineRepositoryTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private RoutineRepository Repo => new(_store, _time);
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), X = Guid.NewGuid();
    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    /// <summary>Pattern A, B, rest from 1 Dec 2026, open-ended.</summary>
    private static Routine New(string name = "PPL", DateOnly? start = null, DateOnly? end = null, bool draft = false) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        StartDate = draft ? null : start ?? D(12, 1),
        EndDate = end,
        Days = [A, B, null],
    };

    private async Task<string> SaveError(Routine r) =>
        (await Assert.ThrowsAsync<RoutineValidationException>(() => Repo.SaveAsync(r))).Message;

    private async Task<string> ChangeError(Func<RoutineRepository, Task> change) =>
        (await Assert.ThrowsAsync<RoutineValidationException>(() => change(Repo))).Message;

    [Fact]
    public async Task Save_TrimsNameAndStamps()
    {
        var saved = await Repo.SaveAsync(New("  PPL 9-day ") with { Changes = [new(D(12, 20), DayChangeKind.Skip)] });

        var loaded = (await Repo.GetAsync(saved.Id))!;
        Assert.Equal("PPL 9-day", loaded.Name);
        Assert.Equal(_time.GetUtcNow(), loaded.CreatedAt);
        Assert.Equal(_time.GetUtcNow(), loaded.UpdatedAt);
        Assert.Empty(loaded.Changes);
        Assert.Equal([A, B, null], loaded.Days);
    }

    [Fact]
    public async Task Save_EmptyName() => Assert.Equal("A routine needs a name.", await SaveError(New(" ")));

    [Fact]
    public async Task Save_EndWithoutStart() =>
        Assert.Equal("Set a start date before an end date.", await SaveError(New(draft: true) with { EndDate = D(12, 31) }));

    [Fact]
    public async Task Save_EndBeforeStart() =>
        Assert.Equal("The end date can't be before the start date.", await SaveError(New(start: D(12, 10), end: D(12, 9))));

    [Fact]
    public async Task Save_StartWithoutDays() =>
        Assert.Equal("Add at least one day before setting a start date.", await SaveError(New() with { Days = [] }));

    [Fact]
    public async Task Save_DraftWithoutDays_IsAllowed() =>
        Assert.Empty((await Repo.SaveAsync(New(draft: true) with { Days = [] })).Days);

    [Fact]
    public async Task Save_Overlap()
    {
        await Repo.SaveAsync(New("Strength", D(12, 1), D(12, 31)));
        Assert.Equal("These dates overlap with “Strength”. Only one routine can run at a time.",
            await SaveError(New("Cardio", D(12, 31))));
        Assert.Single(await Repo.GetAllAsync());
    }

    [Fact]
    public async Task Save_DraftsNeverOverlap()
    {
        await Repo.SaveAsync(New("Strength"));
        await Repo.SaveAsync(New("Idea", draft: true));
        await Repo.SaveAsync(New("Idea 2", draft: true));
        Assert.Equal(3, (await Repo.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Save_OverlapIgnoresDeletedAndSelf()
    {
        var old = await Repo.SaveAsync(New("Old"));
        await Repo.DeleteAsync(old.Id);
        var current = await Repo.SaveAsync(New("Current"));

        var edited = await Repo.SaveAsync(current with { EndDate = D(12, 31) });

        Assert.Equal(D(12, 31), edited.EndDate);
        Assert.Equal(["Current"], (await Repo.GetAllAsync()).Select(r => r.Name));
    }

    [Fact]
    public async Task Save_KeepsStoredChanges()
    {
        var original = await Repo.SaveAsync(New());
        await Repo.SkipAsync(original.Id, D(12, 20));

        await Repo.SaveAsync(original with { Name = "Renamed" });

        var loaded = (await Repo.GetAsync(original.Id))!;
        Assert.Equal("Renamed", loaded.Name);
        Assert.Equal([new RoutineDayChange(D(12, 20), DayChangeKind.Skip)], loaded.Changes);
        Assert.Equal(original.CreatedAt, loaded.CreatedAt);
    }

    [Fact]
    public async Task Skip_Replace_Trade_StoreEntries()
    {
        var r = await Repo.SaveAsync(New());
        await Repo.SkipAsync(r.Id, D(12, 18));
        await Repo.ReplaceAsync(r.Id, D(12, 22), X);
        await Repo.ReplaceAsync(r.Id, D(12, 23), null);
        var traded = await Repo.TradeAsync(r.Id, D(12, 19), D(12, 21));

        Assert.Equal(
            [
                new RoutineDayChange(D(12, 18), DayChangeKind.Skip),
                new RoutineDayChange(D(12, 22), DayChangeKind.Replace, X),
                new RoutineDayChange(D(12, 23), DayChangeKind.Replace),
                new RoutineDayChange(D(12, 19), DayChangeKind.Trade, OtherDate: D(12, 21)),
                new RoutineDayChange(D(12, 21), DayChangeKind.Trade, OtherDate: D(12, 19)),
            ],
            traded.Changes);
        Assert.Equal(traded.Changes, (await Repo.GetAsync(r.Id))!.Changes);
    }

    [Fact]
    public async Task Change_PastDay()
    {
        var r = await Repo.SaveAsync(New());
        Assert.Equal("Past days can't be changed.", await ChangeError(repo => repo.SkipAsync(r.Id, D(12, 17))));
        Assert.Equal("Past days can't be changed.", await ChangeError(repo => repo.TradeAsync(r.Id, D(12, 19), D(12, 17))));
    }

    [Fact]
    public async Task Change_OutsideRoutine()
    {
        var r = await Repo.SaveAsync(New(end: D(12, 20)));
        Assert.Equal("This day is outside the routine.", await ChangeError(repo => repo.ReplaceAsync(r.Id, D(12, 21), X)));
        Assert.Equal("This day is outside the routine.", await ChangeError(repo => repo.TradeAsync(r.Id, D(12, 19), D(12, 21))));
    }

    [Fact]
    public async Task Change_AlreadyChanged()
    {
        var r = await Repo.SaveAsync(New());
        await Repo.SkipAsync(r.Id, D(12, 19));
        Assert.Equal("This day already has a change. Undo it first.", await ChangeError(repo => repo.SkipAsync(r.Id, D(12, 19))));
        Assert.Equal("This day already has a change. Undo it first.", await ChangeError(repo => repo.TradeAsync(r.Id, D(12, 20), D(12, 19))));
    }

    [Fact]
    public async Task IgnoredTrade_DoesNotBlockTheDay()
    {
        var r = await Repo.SaveAsync(New());
        await Repo.TradeAsync(r.Id, D(12, 24), D(12, 26));
        await Repo.SaveAsync(r with { EndDate = D(12, 25) });

        var skipped = await Repo.SkipAsync(r.Id, D(12, 24));
        Assert.Equal([new RoutineDayChange(D(12, 24), DayChangeKind.Skip)], skipped.Changes);

        await Repo.UndoAsync(r.Id, D(12, 24));
        await Repo.SaveAsync(r with { EndDate = null });
        await Repo.TradeAsync(r.Id, D(12, 24), D(12, 26));
        await Repo.SaveAsync(r with { EndDate = D(12, 25) });
        var traded = await Repo.TradeAsync(r.Id, D(12, 20), D(12, 24));
        Assert.Equal(
            [
                new RoutineDayChange(D(12, 20), DayChangeKind.Trade, OtherDate: D(12, 24)),
                new RoutineDayChange(D(12, 24), DayChangeKind.Trade, OtherDate: D(12, 20)),
            ],
            traded.Changes);
    }

    [Fact]
    public async Task Trade_WithItself()
    {
        var r = await Repo.SaveAsync(New());
        Assert.Equal("Pick a different day to trade with.", await ChangeError(repo => repo.TradeAsync(r.Id, D(12, 19), D(12, 19))));
    }

    [Fact]
    public async Task Undo_Trade_RemovesBothSides()
    {
        var r = await Repo.SaveAsync(New());
        await Repo.TradeAsync(r.Id, D(12, 19), D(12, 21));

        var undone = await Repo.UndoAsync(r.Id, D(12, 21));

        Assert.Empty(undone.Changes);
        Assert.Empty((await Repo.GetAsync(r.Id))!.Changes);
    }

    [Fact]
    public async Task Undo_TradeWhoseOtherSideIsPast_RemovesBoth()
    {
        var r = await Repo.SaveAsync(New());
        var stored = (await Repo.GetAsync(r.Id))! with
        {
            Changes =
            [
                new(D(12, 17), DayChangeKind.Trade, OtherDate: D(12, 19)),
                new(D(12, 19), DayChangeKind.Trade, OtherDate: D(12, 17)),
            ],
        };
        await _store.PutAsync(StoreNames.Routines, stored);

        var undone = await Repo.UndoAsync(r.Id, D(12, 19));

        Assert.Empty(undone.Changes);
    }

    [Fact]
    public async Task Undo_DayWithoutChange_DoesNothing()
    {
        var r = await Repo.SaveAsync(New());
        await Repo.SkipAsync(r.Id, D(12, 20));

        var after = await Repo.UndoAsync(r.Id, D(12, 19));

        Assert.Single(after.Changes);
    }

    [Fact]
    public async Task Today_UsesLocalZone()
    {
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 18, 23, 30, 0, TimeSpan.Zero));
        _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("UTC+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1"));
        var r = await Repo.SaveAsync(New());

        Assert.Equal("Past days can't be changed.", await ChangeError(repo => repo.SkipAsync(r.Id, D(12, 18))));
        Assert.Single((await Repo.SkipAsync(r.Id, D(12, 19))).Changes);
    }

    [Fact]
    public async Task Delete_IsSoft()
    {
        var r = await Repo.SaveAsync(New());
        await Repo.DeleteAsync(r.Id);

        Assert.Empty(await Repo.GetAllAsync());
        Assert.Null(await Repo.GetAsync(r.Id));
        Assert.NotNull(Assert.Single(await _store.GetAllAsync<Routine>(StoreNames.Routines)).DeletedAt);
    }

    [Fact]
    public async Task ReplaceAll_IncludesRoutines()
    {
        await Repo.SaveAsync(New("Old"));
        var replacement = New("Restored");

        await _store.ReplaceAllAsync([], [], [], [], [replacement]);

        Assert.Equal(["Restored"], (await Repo.GetAllAsync()).Select(r => r.Name));
    }
}
