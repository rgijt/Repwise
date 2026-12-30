using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

public class WorkoutRepositoryTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private WorkoutRepository Repo => new(_store, _time);
    private static readonly Guid Bench = Guid.NewGuid();

    [Fact]
    public async Task Start_WhenActiveExists_Throws()
    {
        await Repo.StartAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Repo.StartAsync());
    }

    [Fact]
    public async Task Start_CopiesExpectedSets_ThreeWhenUnset_AndLaterPlanEditsDoNotChangeThem()
    {
        var other = Guid.NewGuid();
        var plan = new WorkoutPlan
        {
            Id = Guid.NewGuid(), Name = "P", ExerciseIds = [Bench, other],
            SetsPerExercise = new Dictionary<Guid, int> { [Bench] = 4 },
        };
        var plans = new PlanRepository(_store, _time);
        var w = await Repo.StartAsync(await plans.SaveAsync(plan));

        await plans.SaveAsync(plan with { SetsPerExercise = new Dictionary<Guid, int> { [Bench] = 5 } });
        await Repo.AddExerciseAsync(w.Id, Guid.NewGuid());

        var active = (await Repo.GetActiveAsync())!;
        Assert.Equal(2, active.ExpectedSets.Count);
        Assert.Equal(4, active.ExpectedSets[Bench]);
        Assert.Equal(3, active.ExpectedSets[other]);
    }

    [Fact]
    public async Task Finish_SetsEndedAt_AndClearsActive()
    {
        var w = await Repo.StartAsync();
        _time.Advance(TimeSpan.FromHours(1));

        var finished = await Repo.FinishAsync(w.Id);

        Assert.Equal(_time.GetUtcNow(), finished.EndedAt);
        Assert.Null(await Repo.GetActiveAsync());
    }

    [Fact]
    public async Task AddSet_AssignsIncreasingOrder_AndCompletedAtNow()
    {
        var w = await Repo.StartAsync();
        await Repo.AddSetAsync(w.Id, Bench, 80, 8, false);
        await Repo.AddSetAsync(w.Id, Bench, 80, 8, false);
        _time.Advance(TimeSpan.FromMinutes(3));
        var third = await Repo.AddSetAsync(w.Id, Bench, 80, 7, false);

        Assert.Equal([1, 2, 3], (await Repo.GetSetsAsync(w.Id)).Select(s => s.Order));
        Assert.Equal(_time.GetUtcNow(), third.CompletedAt);
    }

    [Fact]
    public async Task DeleteSet_IsSoft()
    {
        var w = await Repo.StartAsync();
        var set = await Repo.AddSetAsync(w.Id, Bench, 80, 8, false);

        await Repo.DeleteSetAsync(set.Id);

        Assert.Empty(await Repo.GetSetsAsync(w.Id));
        var raw = Assert.Single(await _store.GetAllAsync<WorkoutSet>(StoreNames.Sets));
        Assert.NotNull(raw.DeletedAt);
    }

    [Fact]
    public async Task DeleteWorkout_SoftDeletesItsSets()
    {
        var w = await Repo.StartAsync();
        await Repo.AddSetAsync(w.Id, Bench, 80, 8, false);

        await Repo.DeleteAsync(w.Id);

        Assert.Empty(await Repo.GetAllSetsAsync());
        Assert.Empty(await Repo.GetAllAsync());
        Assert.All(await _store.GetAllAsync<WorkoutSet>(StoreNames.Sets), s => Assert.NotNull(s.DeletedAt));
    }

    [Fact]
    public async Task GetAll_OrdersNewestFirst()
    {
        var old = await Repo.CreatePastAsync(_time.GetUtcNow().AddDays(-7));
        var newer = await Repo.CreatePastAsync(_time.GetUtcNow().AddDays(-1));
        var middle = await Repo.CreatePastAsync(_time.GetUtcNow().AddDays(-3));

        Assert.Equal([newer.Id, middle.Id, old.Id], (await Repo.GetAllAsync()).Select(w => w.Id));
    }

    [Fact]
    public async Task CreatePast_IsNotActive()
    {
        var past = await Repo.CreatePastAsync(_time.GetUtcNow().AddDays(-2));
        Assert.False(past.IsActive);
        Assert.Null(await Repo.GetActiveAsync());
    }
}
