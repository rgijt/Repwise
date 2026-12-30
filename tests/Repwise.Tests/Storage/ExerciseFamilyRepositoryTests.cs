using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

public class ExerciseFamilyRepositoryTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private ExerciseFamilyRepository Repo => new(_store, _time);

    private static readonly MuscleTarget[] Biceps = [new(Muscle.Biceps, 1.0m), new(Muscle.Forearms, 0.5m)];

    private static ExerciseFamily Family(string name = "Hammer Curl", IReadOnlyList<MuscleTarget>? targets = null, Guid? id = null) =>
        new() { Id = id ?? Guid.NewGuid(), Name = name, Targets = targets ?? Biceps };

    private static Exercise Var(Equipment equipment, Attachment? attachment = null, bool singleArm = false, Guid? id = null) =>
        new() { Id = id ?? Guid.NewGuid(), Name = "x", Equipment = equipment, Attachment = attachment, SingleArm = singleArm };

    [Fact]
    public async Task SaveAsync_SeatedAndDirection_AreSeparateVariations()
    {
        var family = Family("Curl");

        var (_, vars) = await Repo.SaveAsync(family,
        [
            Var(Equipment.Dumbbell),
            Var(Equipment.Dumbbell) with { Seated = true },
            Var(Equipment.Dumbbell) with { Direction = Direction.Incline },
            Var(Equipment.Dumbbell) with { Direction = Direction.Decline },
        ]);

        Assert.Equal(["Dumbbell Curl", "Seated Dumbbell Curl", "Incline Dumbbell Curl", "Decline Dumbbell Curl"], vars.Select(v => v.Name));
        var stored = await Repo.GetVariationsAsync(family.Id);
        Assert.Single(stored, v => v.Seated);
        Assert.Equal(2, stored.Count(v => v.Direction is not null));
    }

    [Fact]
    public async Task SaveAsync_SameSeatedDirectionTwice_Throws()
    {
        var variation = Var(Equipment.Dumbbell) with { Seated = true, Direction = Direction.Incline };

        Assert.Equal("“Seated Incline Dumbbell Curl” is listed twice.",
            await Error(Family("Curl"), variation, variation with { Id = Guid.NewGuid() }));
        await AssertStoreEmpty();
    }

    private async Task<string> Error(ExerciseFamily f, params Exercise[] v) =>
        (await Assert.ThrowsAsync<FamilyValidationException>(() => Repo.SaveAsync(f, v))).Message;

    private async Task AssertStoreEmpty()
    {
        Assert.Empty(await _store.GetAllAsync<ExerciseFamily>(StoreNames.Families));
    }

    [Fact]
    public async Task SaveAsync_WritesFamilyAndNamedVariations()
    {
        var family = Family();
        var (saved, vars) = await Repo.SaveAsync(family, [Var(Equipment.Dumbbell), Var(Equipment.Cable, Attachment.Rope, true)]);

        Assert.Equal(["Dumbbell Hammer Curl", "Single Arm Rope Cable Hammer Curl"], vars.Select(v => v.Name));
        Assert.All(vars, v => { Assert.Equal(family.Id, v.FamilyId); Assert.Equal(family.Targets, v.Targets); });
        Assert.Equal(_time.GetUtcNow(), saved.CreatedAt);
        Assert.Equal(2, (await _store.GetAllAsync<Exercise>(StoreNames.Exercises)).Count);
        Assert.Equal(2, (await Repo.GetVariationsAsync(family.Id)).Count);
        Assert.NotNull(await Repo.GetAsync(family.Id));
    }

    [Fact]
    public async Task SaveAsync_RenamingFamily_RenamesAllItsVariations()
    {
        var family = Family();
        var (_, vars) = await Repo.SaveAsync(family, [Var(Equipment.Dumbbell)]);

        var (_, renamed) = await Repo.SaveAsync(family with { Name = "Zottman Curl" }, vars);

        Assert.Equal("Dumbbell Zottman Curl", renamed.Single().Name);
        Assert.Equal("Dumbbell Zottman Curl", (await Repo.GetVariationsAsync(family.Id)).Single().Name);
    }

    [Fact]
    public async Task SaveAsync_ChangingMuscles_RewritesTargetsOnEveryVariation()
    {
        var family = Family();
        var (_, vars) = await Repo.SaveAsync(family, [Var(Equipment.Dumbbell), Var(Equipment.Cable)]);
        MuscleTarget[] targets = [new(Muscle.Forearms, 1.0m)];

        await Repo.SaveAsync(family with { Targets = targets }, vars);

        Assert.All(await Repo.GetVariationsAsync(family.Id), v => Assert.Equal(targets, v.Targets));
    }

    [Fact]
    public async Task SaveAsync_AssistedMachine_SetsLowerIsBetter()
    {
        var (_, vars) = await Repo.SaveAsync(Family("Pull-Up"), [Var(Equipment.AssistedMachine), Var(Equipment.Bodyweight)]);

        Assert.True(vars.Single(v => v.Equipment == Equipment.AssistedMachine).LowerIsBetter);
        Assert.False(vars.Single(v => v.Equipment == Equipment.Bodyweight).LowerIsBetter);
    }

    [Fact]
    public async Task SaveAsync_RenameColliding_WithOtherFamilysVariation_Throws_AndWritesNothing()
    {
        await Repo.SaveAsync(Family("Hammer Curl"), [Var(Equipment.Dumbbell)]);
        var other = Family("Zottman Curl");
        var (_, vars) = await Repo.SaveAsync(other, [Var(Equipment.Dumbbell)]);
        var before = (await _store.GetAllAsync<Exercise>(StoreNames.Exercises)).OrderBy(e => e.Name).ToList();

        var message = await Error(other with { Name = "hammer curl" }, vars.ToArray());

        Assert.Equal("There is already an exercise called “hammer curl”.", message);
        Assert.Equal(before, (await _store.GetAllAsync<Exercise>(StoreNames.Exercises)).OrderBy(e => e.Name).ToList());
        Assert.Equal("Zottman Curl", (await Repo.GetAsync(other.Id))!.Name);
    }

    [Fact]
    public async Task SaveAsync_CollidingWithOtherFamilysVariationName_Throws()
    {
        await Repo.SaveAsync(Family("Hammer Curl"), [Var(Equipment.Dumbbell)]);
        await _store.PutAsync(StoreNames.Exercises, new Exercise { Id = Guid.NewGuid(), Name = "Dumbbell Preacher Curl", IsArchived = true });

        Assert.Equal("There is already an exercise called “Dumbbell Preacher Curl”.",
            await Error(Family("Preacher Curl"), Var(Equipment.Dumbbell)));
        Assert.Single(await _store.GetAllAsync<ExerciseFamily>(StoreNames.Families));
        Assert.Equal(2, (await _store.GetAllAsync<Exercise>(StoreNames.Exercises)).Count);
    }

    [Fact]
    public async Task SaveAsync_DuplicateCombo_Throws()
    {
        Assert.Equal("“Dumbbell Hammer Curl” is listed twice.",
            await Error(Family(), Var(Equipment.Dumbbell), Var(Equipment.Dumbbell)));
        await AssertStoreEmpty();
    }

    [Fact]
    public async Task SaveAsync_AttachmentOnBarbell_Throws() =>
        Assert.Equal("Only cable variations can have an attachment.", await Error(Family(), Var(Equipment.Barbell, Attachment.Rope)));

    [Fact]
    public async Task SaveAsync_SingleArmBarbell_Throws() =>
        Assert.Equal("Barbell can't be single arm.", await Error(Family(), Var(Equipment.Barbell, singleArm: true)));

    [Fact]
    public async Task SaveAsync_NoVariations_Throws() =>
        Assert.Equal("Add at least one variation.", await Error(Family()));

    [Fact]
    public async Task SaveAsync_EmptyName_NoPrimary_DuplicateMuscle_Throw()
    {
        Assert.Equal("Give the exercise a name.", await Error(Family("  "), Var(Equipment.Dumbbell)));
        Assert.Equal("Pick at least one primary muscle.", await Error(Family(targets: [new(Muscle.Biceps, 0.5m)]), Var(Equipment.Dumbbell)));
        Assert.Equal("Each muscle can be listed only once.",
            await Error(Family(targets: [new(Muscle.Biceps, 1.0m), new(Muscle.Biceps, 0.5m)]), Var(Equipment.Dumbbell)));
    }

    [Fact]
    public async Task SaveAsync_DuplicateFamilyName_Throws()
    {
        await Repo.SaveAsync(Family("Hammer Curl"), [Var(Equipment.Dumbbell)]);

        Assert.Equal("There is already an exercise called “hammer curl”.",
            await Error(Family("hammer curl"), Var(Equipment.Cable)));
    }

    [Fact]
    public async Task SaveAsync_SoftDeletedVariation_IsWritten_AndIgnoredByValidation()
    {
        var family = Family();
        var (_, vars) = await Repo.SaveAsync(family, [Var(Equipment.Dumbbell), Var(Equipment.Cable)]);
        var dumbbell = vars.Single(v => v.Equipment == Equipment.Dumbbell);

        await Repo.SaveAsync(family, [dumbbell with { DeletedAt = _time.GetUtcNow() }, Var(Equipment.Dumbbell)]);

        var all = (await _store.GetAllAsync<Exercise>(StoreNames.Exercises)).Where(e => e.Name == "Dumbbell Hammer Curl").ToList();
        Assert.Equal(2, all.Count);
        Assert.Single(all, e => e.DeletedAt is not null);
        Assert.Equal(2, (await Repo.GetVariationsAsync(family.Id)).Count);
    }

    [Fact]
    public async Task SaveAsync_AllVariationsDeleted_Throws()
    {
        var family = Family();
        var (_, vars) = await Repo.SaveAsync(family, [Var(Equipment.Dumbbell)]);

        Assert.Equal("Add at least one variation.",
            await Error(family, vars[0] with { DeletedAt = _time.GetUtcNow() }));
    }

    [Fact]
    public async Task SaveAsync_StoredVariationNotPassed_IsLeftAlone()
    {
        var family = Family();
        await Repo.SaveAsync(family, [Var(Equipment.Dumbbell)]);

        var (_, vars) = await Repo.SaveAsync(family, [Var(Equipment.Cable)]);

        Assert.Equal("Cable Hammer Curl", vars.Single().Name);
        Assert.Equal(2, (await Repo.GetVariationsAsync(family.Id)).Count);
    }

    [Fact]
    public async Task GetAllAsync_SkipsDeleted_OrdersByName()
    {
        var b = Family("Bench");
        var a = Family("arnold");
        var gone = Family("Zed");
        await Repo.SaveAsync(b, [Var(Equipment.Barbell)]);
        await Repo.SaveAsync(a, [Var(Equipment.Dumbbell)]);
        var (savedGone, _) = await Repo.SaveAsync(gone, [Var(Equipment.Dumbbell)]);
        await _store.PutAsync(StoreNames.Families, savedGone with { DeletedAt = _time.GetUtcNow() });

        Assert.Equal(["arnold", "Bench"], (await Repo.GetAllAsync()).Select(f => f.Name));
        Assert.Null(await Repo.GetAsync(gone.Id));
    }

    [Fact]
    public async Task ReplaceAll_ReplacesFamilies()
    {
        await _store.PutAsync(StoreNames.Families, Family("Old"));
        var replacement = Family("New");

        await _store.ReplaceAllAsync([], [], [], [], [], [replacement]);

        Assert.Equal(["New"], (await _store.GetAllAsync<ExerciseFamily>(StoreNames.Families)).Select(f => f.Name));
    }
    [Fact]
    public async Task RemoveAsync_UnusedVariations_DeletesThemAndTheFamily()
    {
        var family = Family();
        await Repo.SaveAsync(family, [Var(Equipment.Dumbbell), Var(Equipment.Cable)]);

        await Repo.RemoveAsync(family.Id);

        Assert.Null(await Repo.GetAsync(family.Id));
        Assert.Empty(await Repo.GetVariationsAsync(family.Id));
        Assert.All(await _store.GetAllAsync<Exercise>(StoreNames.Exercises), e => Assert.Equal(_time.GetUtcNow(), e.DeletedAt));
    }

    [Fact]
    public async Task RemoveAsync_UsedVariation_ArchivesIt_KeepsFamily()
    {
        var family = Family();
        var (_, vars) = await Repo.SaveAsync(family, [Var(Equipment.Dumbbell), Var(Equipment.Cable), Var(Equipment.Kettlebell)]);
        var used = vars.Single(v => v.Equipment == Equipment.Dumbbell);
        await _store.PutAsync(StoreNames.Sets, new WorkoutSet { Id = Guid.NewGuid(), WorkoutId = Guid.NewGuid(), ExerciseId = used.Id, Reps = 8 });

        await Repo.RemoveAsync(family.Id);

        Assert.NotNull(await Repo.GetAsync(family.Id));
        var after = await Repo.GetVariationsAsync(family.Id);
        Assert.Equal(used.Id, after.Single().Id);
        Assert.True(after.Single().IsArchived);
        Assert.Equal(2, (await _store.GetAllAsync<Exercise>(StoreNames.Exercises)).Count(e => e.DeletedAt is not null));
    }

    [Fact]
    public async Task RemoveAsync_PlanInArchivedPlan_CountsAsUsed()
    {
        var family = Family();
        var (_, vars) = await Repo.SaveAsync(family, [Var(Equipment.Dumbbell)]);
        await _store.PutAsync(StoreNames.Plans, new WorkoutPlan { Id = Guid.NewGuid(), Name = "Old", ExerciseIds = [vars[0].Id], IsArchived = true });

        await Repo.RemoveAsync(family.Id);

        Assert.True((await Repo.GetVariationsAsync(family.Id)).Single().IsArchived);
        Assert.NotNull(await Repo.GetAsync(family.Id));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(90)]
    [InlineData(600)]
    public async Task SaveAsync_AcceptsRestTimeInRange(int seconds)
    {
        var (saved, _) = await Repo.SaveAsync(Family() with { RestSeconds = seconds }, [Var(Equipment.Dumbbell)]);

        Assert.Equal(seconds, (await Repo.GetAsync(saved.Id))!.RestSeconds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(14)]
    [InlineData(100)]
    [InlineData(615)]
    public async Task SaveAsync_RefusesOtherRestTimes(int seconds)
    {
        Assert.Equal("Rest time must be 0:15 to 10:00, in steps of 15 seconds.",
            await Error(Family() with { RestSeconds = seconds }, Var(Equipment.Dumbbell)));
        await AssertStoreEmpty();
    }
}
