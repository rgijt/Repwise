using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

public class PlanRepositoryTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private PlanRepository Repo => new(_store, _time);
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();

    private static WorkoutPlan Plan(string name, params Guid[] ids) => new() { Id = Guid.NewGuid(), Name = name, ExerciseIds = ids };

    [Fact]
    public async Task Save_TrimsName_AndKeepsOrder()
    {
        var saved = await Repo.SaveAsync(Plan("  Chest day ", A, B, C));

        var loaded = (await Repo.GetAsync(saved.Id))!;
        Assert.Equal("Chest day", loaded.Name);
        Assert.Equal([A, B, C], loaded.ExerciseIds);
    }

    [Fact]
    public async Task Save_DropsSetsOfRemovedExercises_AndKeepsThemInRange()
    {
        var saved = await Repo.SaveAsync(Plan("P", A, B) with
        {
            SetsPerExercise = new Dictionary<Guid, int> { [A] = 0, [B] = 11, [C] = 5 },
        });

        var loaded = (await Repo.GetAsync(saved.Id))!;
        Assert.Equal([A, B], loaded.SetsPerExercise.Keys);
        Assert.Equal(1, loaded.SetsFor(A));
        Assert.Equal(10, loaded.SetsFor(B));
    }

    [Fact]
    public async Task Save_EmptyName_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Repo.SaveAsync(Plan("  ", A)));
        Assert.Empty(await Repo.GetAllAsync(includeArchived: true));
    }

    [Fact]
    public async Task Save_RemovesDuplicateExercises()
    {
        var saved = await Repo.SaveAsync(Plan("Back", A, B, A));
        Assert.Equal([A, B], (await Repo.GetAsync(saved.Id))!.ExerciseIds);
    }

    [Fact]
    public async Task GetAll_HidesArchivedAndDeleted_InCreationOrder()
    {
        var p1 = await Repo.SaveAsync(Plan("P1"));
        _time.Advance(TimeSpan.FromMinutes(1));
        var p2 = await Repo.SaveAsync(Plan("P2") with { IsArchived = true });
        _time.Advance(TimeSpan.FromMinutes(1));
        var p3 = await Repo.SaveAsync(Plan("P3"));
        await Repo.DeleteAsync(p3.Id);

        Assert.Equal([p1.Id], (await Repo.GetAllAsync()).Select(p => p.Id));
        Assert.Equal([p1.Id, p2.Id], (await Repo.GetAllAsync(includeArchived: true)).Select(p => p.Id));
        Assert.Null(await Repo.GetAsync(p3.Id));
    }

    [Fact]
    public async Task GetAll_OrderIsCreationNotLastEdit()
    {
        var p1 = await Repo.SaveAsync(Plan("P1"));
        _time.Advance(TimeSpan.FromMinutes(1));
        var p2 = await Repo.SaveAsync(Plan("P2"));
        _time.Advance(TimeSpan.FromMinutes(1));
        await Repo.SaveAsync(p1 with { Name = "P1 renamed" });

        Assert.Equal([p1.Id, p2.Id], (await Repo.GetAllAsync()).Select(p => p.Id));
    }

    [Fact]
    public async Task Save_ExistingPlan_KeepsCreatedAt()
    {
        var first = await Repo.SaveAsync(Plan("Legs"));
        _time.Advance(TimeSpan.FromHours(1));

        var second = await Repo.SaveAsync(first with { Name = "Leg day" });

        Assert.Equal(first.CreatedAt, second.CreatedAt);
        Assert.True(second.UpdatedAt > first.UpdatedAt);
    }
}
