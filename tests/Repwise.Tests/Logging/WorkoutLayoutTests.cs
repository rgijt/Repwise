using Repwise.Core.Domain;
using Repwise.Core.Logging;
using static Repwise.Tests.Support.Sets;

namespace Repwise.Tests.Logging;

public class WorkoutLayoutTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid(), D = Guid.NewGuid();
    private static readonly DateTimeOffset T0 = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    private static Workout Planned(bool active, Guid[] planned, Guid[] list) => new()
    {
        Id = Guid.NewGuid(),
        StartedAt = T0,
        EndedAt = active ? null : T0.AddHours(1),
        PlanId = Guid.NewGuid(),
        PlanName = "Chest day",
        PlannedExerciseIds = planned,
        ExerciseIds = list,
    };

    [Fact]
    public void Active_UsesListOrder_ThenUnlistedLogged()
    {
        var w = Planned(active: true, [A, B], [A, B]);
        var sets = new[] { S(80, 8, exercise: D, order: 1), S(80, 8, exercise: B, order: 2) };

        Assert.Equal([A, B, D], WorkoutLayout.CardOrder(w, sets));
    }

    [Fact]
    public void Finished_UsesFirstSetOrder()
    {
        var w = Planned(active: false, [A, B], [A, B]);
        var sets = new[] { S(80, 8, exercise: B, order: 1), S(80, 8, exercise: A, order: 2), S(80, 8, exercise: B, order: 3) };

        Assert.Equal([B, A], WorkoutLayout.CardOrder(w, sets));
    }

    [Fact]
    public void Finished_AppendsUnloggedAdditions_NotPlannedOnes()
    {
        var w = Planned(active: false, [A, B], [A, B, C]);
        var sets = new[] { S(80, 8, exercise: B, order: 1) };

        Assert.Equal([B, C], WorkoutLayout.CardOrder(w, sets));
    }

    [Fact]
    public void Skipped_FinishedOnly_InPlanOrder()
    {
        var sets = new[] { S(80, 8, exercise: B, order: 1) };

        Assert.Equal([A, C], WorkoutLayout.Skipped(Planned(active: false, [A, B, C], [A, B, C]), sets));
        Assert.Empty(WorkoutLayout.Skipped(Planned(active: true, [A, B, C], [A, B, C]), sets));
    }

    [Fact]
    public void IsNotInPlan_OnlyForPlanWorkouts()
    {
        var w = Planned(active: false, [A], [A, D]);
        Assert.False(WorkoutLayout.IsNotInPlan(w, A));
        Assert.True(WorkoutLayout.IsNotInPlan(w, D));
        Assert.False(WorkoutLayout.IsNotInPlan(w with { PlanId = null, PlannedExerciseIds = [] }, D));
    }

    [Fact]
    public void Finished_ShowsPinnedCards_AndDoesNotListThemAsSkipped()
    {
        var w = Planned(active: false, [A, B, C], [A, B, C]);
        var sets = new[] { S(80, 8, exercise: B, order: 1) };

        Assert.Equal([B, C], WorkoutLayout.CardOrder(w, sets, pinned: [C]));
        Assert.Equal([A], WorkoutLayout.Skipped(w, sets, pinned: [C]));
    }
}
