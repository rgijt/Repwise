using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

/// <summary>A workout's own exercise list: copied from a plan, then changed only in the workout.</summary>
public class WorkoutExerciseListTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private WorkoutRepository Repo => new(_store, _time);
    private PlanRepository PlanRepo => new(_store, _time);
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid(), D = Guid.NewGuid();

    private Task<WorkoutPlan> Plan(params Guid[] ids) =>
        PlanRepo.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Chest day", ExerciseIds = ids });

    [Fact]
    public async Task StartAsync_FromPlan_CopiesList()
    {
        var plan = await Plan(A, B);

        var w = await Repo.StartAsync(plan);

        Assert.Equal(plan.Id, w.PlanId);
        Assert.Equal("Chest day", w.PlanName);
        Assert.Equal([A, B], w.PlannedExerciseIds);
        Assert.Equal([A, B], w.ExerciseIds);
    }

    [Fact]
    public async Task StartAsync_WithoutPlan_HasEmptyLists()
    {
        var w = await Repo.StartAsync();
        Assert.Null(w.PlanId);
        Assert.Empty(w.ExerciseIds);
    }

    [Fact]
    public async Task EditingPlanAfterStart_DoesNotChangeWorkout()
    {
        var plan = await Plan(A, B);
        var w = await Repo.StartAsync(plan);

        await PlanRepo.SaveAsync(plan with { Name = "Renamed", ExerciseIds = [C] });

        var active = (await Repo.GetActiveAsync())!;
        Assert.Equal("Chest day", active.PlanName);
        Assert.Equal([A, B], active.PlannedExerciseIds);
        Assert.Equal([A, B], active.ExerciseIds);
    }

    [Fact]
    public async Task SwapExercise_ReplacesInPlace()
    {
        var w = await Repo.StartAsync(await Plan(A, B, C));

        var swapped = await Repo.SwapExerciseAsync(w.Id, B, D);

        Assert.Equal([A, D, C], swapped.ExerciseIds);
        Assert.Equal([A, B, C], swapped.PlannedExerciseIds);
        Assert.Equal([A, D, C], (await Repo.GetActiveAsync())!.ExerciseIds);
    }

    [Fact]
    public async Task SwapExercise_ToExerciseAlreadyListed_RemovesOnly()
    {
        var w = await Repo.StartAsync(await Plan(A, B));
        Assert.Equal([B], (await Repo.SwapExerciseAsync(w.Id, A, B)).ExerciseIds);
    }

    [Fact]
    public async Task AddExercise_AppendsOnce()
    {
        var w = await Repo.StartAsync(await Plan(A));
        await Repo.AddExerciseAsync(w.Id, B);
        Assert.Equal([A, B], (await Repo.AddExerciseAsync(w.Id, B)).ExerciseIds);
    }

    [Fact]
    public async Task RemoveExercise_RemovesIt()
    {
        var w = await Repo.StartAsync(await Plan(A, B));
        Assert.Equal([B], (await Repo.RemoveExerciseAsync(w.Id, A)).ExerciseIds);
    }

    [Fact]
    public async Task UpdateDetails_KeepsExerciseList_AndDuration()
    {
        var w = await Repo.StartAsync();
        await Repo.AddExerciseAsync(w.Id, A);
        _time.Advance(TimeSpan.FromHours(1));
        await Repo.FinishAsync(w.Id);
        var newStart = w.StartedAt.AddDays(-1);

        var updated = await Repo.UpdateDetailsAsync(w.Id, newStart, "  heavy day ");

        Assert.Equal([A], updated.ExerciseIds);
        Assert.Equal(newStart, updated.StartedAt);
        Assert.Equal(newStart.AddHours(1), updated.EndedAt);
        Assert.Equal("heavy day", updated.Notes);
        Assert.Null((await Repo.UpdateDetailsAsync(w.Id, newStart, "   ")).Notes);
    }
}
