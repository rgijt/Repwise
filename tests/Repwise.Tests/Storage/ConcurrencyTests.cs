using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

public class ConcurrencyTests
{
    private readonly GatedRecordStore _store = new(new InMemoryRecordStore());
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task ConcurrentStart_CreatesOnlyOneActiveWorkout()
    {
        var repo = new WorkoutRepository(_store, _time);
        _store.Hold();

        var first = repo.StartAsync();
        var second = repo.StartAsync();
        _store.Release();

        await first;
        await Assert.ThrowsAsync<InvalidOperationException>(() => second);
        Assert.Single(await repo.GetAllAsync());
    }

    [Fact]
    public async Task ConcurrentAddSet_GetsDistinctOrders()
    {
        var repo = new WorkoutRepository(_store, _time);
        var w = await repo.StartAsync();
        _store.Hold();

        var a = repo.AddSetAsync(w.Id, Guid.NewGuid(), 80, 8, false);
        var b = repo.AddSetAsync(w.Id, Guid.NewGuid(), 80, 8, false);
        _store.Release();
        await Task.WhenAll(a, b);

        Assert.Equal([1, 2], (await repo.GetSetsAsync(w.Id)).Select(s => s.Order));
    }
}

public class ExerciseListConcurrencyTests
{
    private readonly GatedRecordStore _store = new(new InMemoryRecordStore());
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task AddExercise_TwiceConcurrently_BothKept()
    {
        var repo = new WorkoutRepository(_store, _time);
        var w = await repo.StartAsync();
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        _store.Hold();

        var first = repo.AddExerciseAsync(w.Id, a);
        var second = repo.AddExerciseAsync(w.Id, b);
        _store.Release();
        await Task.WhenAll(first, second);

        Assert.Equal([a, b], (await repo.GetActiveAsync())!.ExerciseIds);
    }
}
