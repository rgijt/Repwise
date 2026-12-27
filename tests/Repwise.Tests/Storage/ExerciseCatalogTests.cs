using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

public class ExerciseCatalogTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private ExerciseCatalog Catalog => new(_store, _time);
    private ExerciseRepository Repo => new(_store, _time);

    private static readonly Guid BenchId = Guid.Parse("0f1d0e0a-486f-4056-b130-7ccd1c75bfea");
    private static readonly Guid DumbbellBenchId = Guid.Parse("efaf0c89-6fce-4f50-a394-1a36e1365944");
    private static readonly Guid HammerCurlId = Guid.Parse("22929475-284d-40d0-96bd-13e4c4b272ea");
    private static readonly ExerciseFamily BenchFamily = SeedCatalog.Families.Single(f => f.Name == "Bench Press");
    private static readonly ExerciseFamily HammerFamily = SeedCatalog.Families.Single(f => f.Name == "Hammer Curl");

    private static Exercise LegacyExercise(Guid id, string name, Equipment eq, MuscleTarget[] targets,
        bool lowerIsBetter = false, bool isCustom = false) =>
        new()
        {
            Id = id, Name = name, Equipment = eq, Targets = targets, LowerIsBetter = lowerIsBetter, IsCustom = isCustom,
            FamilyId = null, CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            UpdatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        };

    private static readonly MuscleTarget[] Biceps = [new(Muscle.Biceps, 1.0m), new(Muscle.Forearms, 0.5m)];

    private Task<IReadOnlyList<Exercise>> Exercises() => _store.GetAllAsync<Exercise>(StoreNames.Exercises);
    private Task<IReadOnlyList<ExerciseFamily>> Families() => _store.GetAllAsync<ExerciseFamily>(StoreNames.Families);
    private async Task<Exercise> Exercise(Guid id) => (await Exercises()).Single(e => e.Id == id);
    private async Task<ExerciseFamily> Family(Guid id) => (await Families()).Single(f => f.Id == id);

    private Task Legacy(params Exercise[] exercises) => _store.PutManyAsync(StoreNames.Exercises, exercises);

    [Fact]
    public async Task EnsureAsync_OnEmptyStore_AddsAllFamiliesAndExercises()
    {
        await Catalog.EnsureAsync();

        Assert.Equal(43, (await Families()).Count);
        var exercises = await Exercises();
        Assert.Equal(123, exercises.Count);
        Assert.All(exercises, e => Assert.NotNull(e.FamilyId));
        Assert.All(exercises, e => Assert.Equal(_time.GetUtcNow(), e.CreatedAt));
    }

    [Fact]
    public async Task EnsureAsync_AddsOnlyMissingSeed()
    {
        await _store.PutManyAsync(StoreNames.Exercises, SeedCatalog.Exercises.Skip(1).ToList());
        await Catalog.EnsureAsync();
        Assert.Equal(SeedCatalog.Exercises.Count, (await Exercises()).Count);
    }

    [Fact]
    public async Task EnsureAsync_KeepsNamesThatAlreadySayInclineOrSeated()
    {
        await Catalog.EnsureAsync();
        var before = (await Exercises()).Where(e => e.Name is "Barbell Incline Bench Press" or "Cable Seated Row").ToList();
        Assert.Equal(2, before.Count);

        _time.Advance(TimeSpan.FromHours(1));
        await Catalog.EnsureAsync();

        Assert.All(before, b => Assert.False(b.Seated));
        Assert.All(before, b => Assert.Null(b.Direction));
        foreach (var exercise in before) Assert.Equal(exercise, await Exercise(exercise.Id));
    }

    [Fact]
    public async Task EnsureAsync_SecondRun_WritesNothing()
    {
        await Legacy(
            LegacyExercise(BenchId, "Bench Press", Equipment.Barbell, [new(Muscle.Chest, 1.0m)]),
            LegacyExercise(Guid.NewGuid(), "My Curl", Equipment.Dumbbell, Biceps, isCustom: true),
            LegacyExercise(Guid.NewGuid(), "Cable Fly", Equipment.Cable, [new(Muscle.Chest, 1.0m)], isCustom: true));
        await Catalog.EnsureAsync();
        var families = await Families();
        var exercises = await Exercises();

        _time.Advance(TimeSpan.FromHours(1));
        var gated = new GatedRecordStore(_store);
        gated.Hold(); // any write would hang the run
        var run = new ExerciseCatalog(gated, _time).EnsureAsync();

        Assert.True(run.IsCompleted, "second run tried to write");
        await run;
        Assert.Equal(families, await Families());
        Assert.Equal(exercises, await Exercises());
    }

    [Fact]
    public async Task EnsureAsync_AfterRemovingSeedFamily_DoesNotReseed()
    {
        await Catalog.EnsureAsync();
        var twist = (await Families()).Single(f => f.Name == "Russian Twist");
        await new ExerciseFamilyRepository(_store, _time).RemoveAsync(twist.Id);
        var families = await Families();
        var exercises = await Exercises();
        Assert.Equal(3, exercises.Count(e => e.FamilyId == twist.Id && e.DeletedAt is not null));

        _time.Advance(TimeSpan.FromHours(1));
        var gated = new GatedRecordStore(_store);
        gated.Hold();
        var run = new ExerciseCatalog(gated, _time).EnsureAsync();

        Assert.True(run.IsCompleted, "ensure tried to write");
        await run;
        Assert.Equal(families, await Families());
        Assert.Equal(exercises, await Exercises());
        Assert.NotNull((await Family(twist.Id)).DeletedAt);
    }

    [Fact]
    public async Task EnsureAsync_DoesNotOverwriteMigratedExercise()
    {
        await Catalog.EnsureAsync();
        var bench = (await Repo.GetAsync(BenchId))!;
        await Repo.SaveAsync(bench with { Targets = [new MuscleTarget(Muscle.Chest, 1.0m)], IsArchived = true });

        await Catalog.EnsureAsync();

        var after = await Exercise(BenchId);
        Assert.Single(after.Targets);
        Assert.True(after.IsArchived);
    }

    [Fact]
    public async Task Migrates_OldBuiltIn_KeepsId_RenamesAndGroups()
    {
        await Legacy(LegacyExercise(HammerCurlId, "Hammer Curl", Equipment.Dumbbell, Biceps) with { IsArchived = true });

        await Catalog.EnsureAsync();

        var hammer = await Exercise(HammerCurlId);
        Assert.Equal("Dumbbell Hammer Curl", hammer.Name);
        Assert.Equal(HammerFamily.Id, hammer.FamilyId);
        Assert.True(hammer.IsArchived);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), hammer.CreatedAt);
        Assert.Equal(123, (await Exercises()).Count);
    }

    [Fact]
    public async Task Migrates_OldBuiltIn_TakesSeedShape_KeepsDeletedAt()
    {
        var deletedAt = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var dipId = Guid.Parse("480aacee-9ab5-4acc-ab4f-31a202fb3f8a");
        await Legacy(LegacyExercise(dipId, "Assisted Dip", Equipment.Machine,
            [new(Muscle.Chest, 1.0m), new(Muscle.Triceps, 0.5m), new(Muscle.FrontDelts, 0.5m)], lowerIsBetter: true) with { DeletedAt = deletedAt });

        await Catalog.EnsureAsync();

        var dip = await Exercise(dipId);
        Assert.Equal(Equipment.AssistedMachine, dip.Equipment);
        Assert.True(dip.LowerIsBetter);
        Assert.Equal("Assisted Dip", dip.Name);
        Assert.Equal(deletedAt, dip.DeletedAt);
    }

    [Fact]
    public async Task Migrates_EditedSeedMuscles_BecomeFamilyMuscles()
    {
        await Legacy(LegacyExercise(BenchId, "Bench Press", Equipment.Barbell, [new(Muscle.Chest, 1.0m)]));

        await Catalog.EnsureAsync();

        Assert.Equal([new MuscleTarget(Muscle.Chest, 1.0m)], (await Family(BenchFamily.Id)).Targets);
        Assert.Equal([new MuscleTarget(Muscle.Chest, 1.0m)], (await Exercise(BenchId)).Targets);
        Assert.Equal([new MuscleTarget(Muscle.Chest, 1.0m)], (await Exercise(DumbbellBenchId)).Targets);
    }

    [Fact]
    public async Task Migrates_ReorderedSeedMuscles_KeepSeedFamilyMuscles()
    {
        await Legacy(LegacyExercise(BenchId, "Bench Press", Equipment.Barbell,
            [new(Muscle.FrontDelts, 0.5m), new(Muscle.Chest, 1.0m), new(Muscle.Triceps, 0.5m)]));

        await Catalog.EnsureAsync();

        Assert.Equal(BenchFamily.Targets, (await Family(BenchFamily.Id)).Targets);
    }

    [Fact]
    public async Task Migrates_Custom_ToOwnFamily_KeepsName()
    {
        var id = Guid.NewGuid();
        await Legacy(LegacyExercise(id, "My Curl", Equipment.Dumbbell, Biceps, isCustom: true));

        await Catalog.EnsureAsync();

        var family = await Family(id);
        Assert.Equal("My Curl", family.Name);
        Assert.True(family.IsCustom);
        Assert.Equal(Biceps, family.Targets);
        var ex = await Exercise(id);
        Assert.Equal("My Curl", ex.Name);
        Assert.Equal(id, ex.FamilyId);
        Assert.Equal(Equipment.Dumbbell, ex.Equipment);
        Assert.Null(ex.Attachment);
        Assert.False(ex.SingleArm);
        Assert.True(ex.IsCustom);
        Assert.Equal(44, (await Families()).Count);
    }

    [Fact]
    public async Task Migrates_CustomLowerIsBetter_ToAssistedMachine()
    {
        var id = Guid.NewGuid();
        await Legacy(LegacyExercise(id, "My Assisted", Equipment.Machine, [new(Muscle.Lats, 1.0m)], lowerIsBetter: true, isCustom: true));

        await Catalog.EnsureAsync();

        var ex = await Exercise(id);
        Assert.Equal(Equipment.AssistedMachine, ex.Equipment);
        Assert.True(ex.LowerIsBetter);
        Assert.Equal("My Assisted", ex.Name);
    }

    [Fact]
    public async Task Migrates_CustomNamedLikeSeed_GetsCustomSuffix()
    {
        var id = Guid.NewGuid();
        await Legacy(LegacyExercise(id, "cable fly", Equipment.Cable, [new(Muscle.Chest, 1.0m)], isCustom: true),
            LegacyExercise(Guid.NewGuid(), "Hammer Curl", Equipment.Cable, Biceps, isCustom: true));

        await Catalog.EnsureAsync();

        Assert.Equal("cable fly (custom)", (await Exercise(id)).Name);
        Assert.Equal("cable fly (custom)", (await Family(id)).Name);
        Assert.Contains(await Exercises(), e => e.Name == "Cable Fly" && !e.IsCustom);
        Assert.Contains(await Families(), f => f.Name == "Hammer Curl (custom)" && f.IsCustom);
    }

    [Fact]
    public async Task Migrates_HalfFinishedRun_Completes()
    {
        var customId = Guid.NewGuid();
        Exercise[] legacy =
        [
            LegacyExercise(BenchId, "Bench Press", Equipment.Barbell, [new(Muscle.Chest, 1.0m)]),
            LegacyExercise(HammerCurlId, "Hammer Curl", Equipment.Dumbbell, Biceps),
            LegacyExercise(customId, "Cable Fly", Equipment.Cable, [new(Muscle.Chest, 1.0m)], isCustom: true),
        ];
        await Legacy(legacy);
        await Catalog.EnsureAsync();
        var families = await Families();
        // Simulate a run that stored the families and then stopped before writing exercises.
        await _store.ClearAsync(StoreNames.Exercises);
        await Legacy(legacy);

        await Catalog.EnsureAsync();

        Assert.Equal(families.Count, (await Families()).Count);
        Assert.Equal(44, families.Count);
        var exercises = await Exercises();
        Assert.All(exercises, e => Assert.NotNull(e.FamilyId));
        Assert.Equal("Barbell Bench Press", (await Exercise(BenchId)).Name);
        Assert.Equal([new MuscleTarget(Muscle.Chest, 1.0m)], (await Exercise(BenchId)).Targets);
        Assert.Equal("Dumbbell Hammer Curl", (await Exercise(HammerCurlId)).Name);
        Assert.Equal("Cable Fly (custom)", (await Exercise(customId)).Name);
        Assert.Equal(customId, (await Exercise(customId)).FamilyId);
    }

    [Fact]
    public async Task Migrates_KeepsSetsPointingAtSameIds()
    {
        await Legacy(LegacyExercise(BenchId, "Bench Press", Equipment.Barbell,
            [new(Muscle.Chest, 1.0m), new(Muscle.Triceps, 0.5m), new(Muscle.FrontDelts, 0.5m)]));
        var workouts = new WorkoutRepository(_store, _time);
        var w = await workouts.CreatePastAsync(_time.GetUtcNow().AddDays(-1));
        var set = await workouts.AddSetAsync(w.Id, BenchId, 80, 5, false);

        await Catalog.EnsureAsync();

        var resolved = await Repo.GetAsync(set.ExerciseId);
        Assert.NotNull(resolved);
        Assert.Equal("Barbell Bench Press", resolved.Name);
        Assert.Equal(BenchFamily.Id, resolved.FamilyId);
    }

    private static readonly Guid PullUpId = Guid.Parse("af0afcaa-7d07-4335-a47b-299870cbcabf");
    private static readonly MuscleTarget[] PullUpTargets = [new(Muscle.Lats, 1.0m), new(Muscle.Biceps, 0.5m), new(Muscle.UpperBack, 0.5m)];

    [Fact]
    public async Task Migrates_BuiltInWithEditedLowerIsBetter_ToOwnCustomFamily()
    {
        await Legacy(LegacyExercise(PullUpId, "Pull-Up", Equipment.Bodyweight, PullUpTargets, lowerIsBetter: true));

        await Catalog.EnsureAsync();

        var ex = await Exercise(PullUpId);
        Assert.Equal(Equipment.AssistedMachine, ex.Equipment);
        Assert.Equal(ProgressionType.Assisted, ex.ProgressionType);
        Assert.Equal("Pull-Up (custom)", ex.Name);
        Assert.Equal(PullUpId, ex.FamilyId);
        Assert.False(ex.IsCustom);
        var family = await Family(PullUpId);
        Assert.Equal("Pull-Up (custom)", family.Name);
        Assert.True(family.IsCustom);
        Assert.Equal(PullUpTargets, family.Targets);
        Assert.Contains(await Families(), f => f.Name == "Pull-Up" && !f.IsCustom);
    }

    [Fact]
    public async Task Migrates_BuiltInWithEditedEquipment_ToOwnCustomFamily_KeepsEquipment()
    {
        await Legacy(LegacyExercise(HammerCurlId, "Hammer Curl", Equipment.Cable, Biceps));

        await Catalog.EnsureAsync();

        var ex = await Exercise(HammerCurlId);
        Assert.Equal(Equipment.Cable, ex.Equipment);
        Assert.Null(ex.Attachment);
        Assert.Equal(HammerCurlId, ex.FamilyId);
        Assert.Equal("Hammer Curl (custom)", ex.Name);
        Assert.True((await Family(HammerCurlId)).IsCustom);
        Assert.Contains(await Families(), f => f.Id == HammerFamily.Id);
    }

    [Fact]
    public async Task Migrates_DivertedBuiltIn_EditedMusclesDoNotChangeSeedFamily()
    {
        await Legacy(LegacyExercise(HammerCurlId, "Hammer Curl", Equipment.Cable, [new(Muscle.Forearms, 1.0m)]));

        await Catalog.EnsureAsync();

        Assert.Equal(HammerFamily.Targets, (await Family(HammerFamily.Id)).Targets);
        Assert.Equal([new MuscleTarget(Muscle.Forearms, 1.0m)], (await Family(HammerCurlId)).Targets);
    }

    [Fact]
    public async Task Migrates_UneditedBuiltIn_NextToDivertedOne_JoinsSeedFamily()
    {
        await Legacy(
            LegacyExercise(PullUpId, "Pull-Up", Equipment.Bodyweight, PullUpTargets, lowerIsBetter: true),
            LegacyExercise(BenchId, "Bench Press", Equipment.Barbell,
                [new(Muscle.Chest, 1.0m), new(Muscle.Triceps, 0.5m), new(Muscle.FrontDelts, 0.5m)]));

        await Catalog.EnsureAsync();

        var bench = await Exercise(BenchId);
        Assert.Equal(BenchFamily.Id, bench.FamilyId);
        Assert.Equal("Barbell Bench Press", bench.Name);
    }

    [Fact]
    public async Task Migrates_DivertedBuiltIn_SecondRunWritesNothing()
    {
        await Legacy(
            LegacyExercise(PullUpId, "Pull-Up", Equipment.Bodyweight, PullUpTargets, lowerIsBetter: true),
            LegacyExercise(HammerCurlId, "Hammer Curl", Equipment.Cable, Biceps) with { DeletedAt = _time.GetUtcNow() });
        await Catalog.EnsureAsync();
        var families = await Families();
        var exercises = await Exercises();

        _time.Advance(TimeSpan.FromHours(1));
        var gated = new GatedRecordStore(_store);
        gated.Hold();
        var run = new ExerciseCatalog(gated, _time).EnsureAsync();

        Assert.True(run.IsCompleted, "second run tried to write");
        await run;
        Assert.Equal(families, await Families());
        Assert.Equal(exercises, await Exercises());
    }

    [Fact]
    public async Task Migrates_ExerciseWhoseFamilyIsMissing_LikePreFamily()
    {
        var id = Guid.NewGuid();
        await Legacy(
            LegacyExercise(id, "My Curl", Equipment.Dumbbell, Biceps, isCustom: true) with { FamilyId = Guid.NewGuid() },
            LegacyExercise(HammerCurlId, "Dumbbell Hammer Curl", Equipment.Dumbbell, Biceps) with { FamilyId = Guid.NewGuid() });

        await Catalog.EnsureAsync();

        var custom = await Exercise(id);
        Assert.Equal(id, custom.FamilyId);
        Assert.Equal("My Curl", (await Family(id)).Name);
        var hammer = await Exercise(HammerCurlId);
        Assert.Equal(HammerFamily.Id, hammer.FamilyId);
        Assert.Equal("Dumbbell Hammer Curl", hammer.Name);
    }

    [Fact]
    public async Task Migrates_LiveExerciseWhoseFamilyIsDeleted_LikePreFamily()
    {
        var id = Guid.NewGuid();
        var deletedFamily = new ExerciseFamily
        {
            Id = Guid.NewGuid(), Name = "Gone", Targets = Biceps, IsCustom = true,
            CreatedAt = _time.GetUtcNow(), UpdatedAt = _time.GetUtcNow(), DeletedAt = _time.GetUtcNow(),
        };
        await _store.PutManyAsync(StoreNames.Families, [deletedFamily]);
        await Legacy(LegacyExercise(id, "My Curl", Equipment.Dumbbell, Biceps, isCustom: true) with { FamilyId = deletedFamily.Id });

        await Catalog.EnsureAsync();

        Assert.Equal(id, (await Exercise(id)).FamilyId);
        Assert.Null((await Family(id)).DeletedAt);
    }
}
