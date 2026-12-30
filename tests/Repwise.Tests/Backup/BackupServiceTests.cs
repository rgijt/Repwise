using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Backup;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Backup;

public class BackupServiceTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private BackupService Backup => new(_store, _time);

    private async Task<string> SeedData()
    {
        var exercises = new ExerciseRepository(_store, _time);
        var workouts = new WorkoutRepository(_store, _time);
        await new ExerciseCatalog(_store, _time).EnsureAsync();
        var family = new ExerciseFamily { Id = Guid.NewGuid(), Name = "My Pulldown", IsCustom = true };
        await _store.PutAsync(StoreNames.Families, family);
        await exercises.SaveAsync(new Exercise
        {
            Id = Guid.NewGuid(), FamilyId = family.Id, Name = "My Machine", Equipment = Equipment.Machine, IsCustom = true, LowerIsBetter = true,
            Targets = [new MuscleTarget(Muscle.Lats, 1.0m), new MuscleTarget(Muscle.Biceps, 0.5m)],
        });
        var w = await workouts.CreatePastAsync(_time.GetUtcNow().AddDays(-1));
        await workouts.SaveAsync(w with { Notes = "Heavy day" });
        await workouts.AddSetAsync(w.Id, SeedCatalog.Exercises[0].Id, 82.5m, 6, false);
        var deleted = await workouts.AddSetAsync(w.Id, SeedCatalog.Exercises[0].Id, 40, 10, true);
        await workouts.DeleteSetAsync(deleted.Id);
        var plans = new PlanRepository(_store, _time);
        await plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Chest day", ExerciseIds = [SeedCatalog.Exercises[0].Id] });
        var old = await plans.SaveAsync(new WorkoutPlan { Id = Guid.NewGuid(), Name = "Old plan" });
        await plans.DeleteAsync(old.Id);
        var routines = new RoutineRepository(_store, _time);
        var routine = await routines.SaveAsync(new Routine
        {
            Id = Guid.NewGuid(), Name = "PPL", StartDate = new DateOnly(2026, 12, 1), Days = [SeedCatalog.Exercises[0].Id, null],
        });
        await routines.SkipAsync(routine.Id, new DateOnly(2026, 12, 19));
        await routines.ReplaceAsync(routine.Id, new DateOnly(2026, 12, 20), null);
        var gone = await routines.SaveAsync(new Routine { Id = Guid.NewGuid(), Name = "Gone" });
        await routines.DeleteAsync(gone.Id);
        return await Snapshot();
    }

    /// <summary>Raw store contents as canonical JSON, sorted by id.</summary>
    private async Task<string> Snapshot() => JsonSerializer.Serialize(new
    {
        exercises = (await _store.GetAllAsync<Exercise>(StoreNames.Exercises)).OrderBy(e => e.Id),
        workouts = (await _store.GetAllAsync<Workout>(StoreNames.Workouts)).OrderBy(e => e.Id),
        sets = (await _store.GetAllAsync<WorkoutSet>(StoreNames.Sets)).OrderBy(e => e.Id),
        plans = (await _store.GetAllAsync<WorkoutPlan>(StoreNames.Plans)).OrderBy(e => e.Id),
        routines = (await _store.GetAllAsync<Routine>(StoreNames.Routines)).OrderBy(e => e.Id),
        families = (await _store.GetAllAsync<ExerciseFamily>(StoreNames.Families)).OrderBy(e => e.Id),
    });

    private async Task ClearAll()
    {
        await _store.ClearAsync(StoreNames.Exercises);
        await _store.ClearAsync(StoreNames.Workouts);
        await _store.ClearAsync(StoreNames.Sets);
        await _store.ClearAsync(StoreNames.Plans);
        await _store.ClearAsync(StoreNames.Routines);
        await _store.ClearAsync(StoreNames.Families);
    }

    [Fact]
    public async Task ExportThenImport_RoundTripsAllRecords_IncludingDeleted()
    {
        var before = await SeedData();
        var json = await Backup.ExportAsync();
        await ClearAll();

        await Backup.ImportAsync(json);

        Assert.Equal(before, await Snapshot());
        Assert.Contains(await _store.GetAllAsync<WorkoutSet>(StoreNames.Sets), s => s.DeletedAt is not null);
    }

    [Theory]
    [InlineData("91.2")]
    [InlineData("23.7")]
    [InlineData("999.99")]
    public async Task ExportThenImport_KeepsDecimalWeights(string weight)
    {
        var kg = decimal.Parse(weight, CultureInfo.InvariantCulture);
        var workouts = new WorkoutRepository(_store, _time);
        await new ExerciseCatalog(_store, _time).EnsureAsync();
        var w = await workouts.CreatePastAsync(_time.GetUtcNow().AddDays(-1));
        await workouts.AddSetAsync(w.Id, SeedCatalog.Exercises[0].Id, kg, 6, false);
        var json = await Backup.ExportAsync();
        await ClearAll();

        await Backup.ImportAsync(json);

        Assert.Equal(kg, Assert.Single(await workouts.GetSetsAsync(w.Id)).WeightKg);
    }

    [Fact]
    public async Task Export_HasSchemaVersionAndTimestamp_AndReadableEnums()
    {
        await SeedData();
        using var doc = JsonDocument.Parse(await Backup.ExportAsync());

        Assert.Equal(8, doc.RootElement.GetProperty("schemaVersion").GetInt32());
        var routine = Assert.Single(doc.RootElement.GetProperty("routines").EnumerateArray(), r => r.GetProperty("name").GetString() == "PPL");
        Assert.Equal("2026-12-01", routine.GetProperty("startDate").GetString());
        Assert.Equal(2, routine.GetProperty("changes").GetArrayLength());
        Assert.Contains(doc.RootElement.GetProperty("plans").EnumerateArray(), p => p.GetProperty("name").GetString() == "Chest day");
        Assert.Equal(_time.GetUtcNow(), doc.RootElement.GetProperty("exportedAt").GetDateTimeOffset());
        Assert.Contains(doc.RootElement.GetProperty("exercises").EnumerateArray(),
            e => e.GetProperty("equipment").GetString() == "Machine");
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("")]
    [InlineData("""{"schemaVersion":2,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[]}""")]
    [InlineData("""{"schemaVersion":1,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[]}""")]
    [InlineData("""{"schemaVersion":1,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[{"name":"x"}],"workouts":[],"sets":[]}""")]
    [InlineData("""[1,2,3]""")]
    [InlineData("""{"schemaVersion":6,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[],"families":[]}""")]
    [InlineData("""{"schemaVersion":5,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[],"families":[]}""")]
    [InlineData("""{"schemaVersion":5,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[],"families":[],"profiles":[{"username":"x"}]}""")]
    [InlineData("""{"schemaVersion":5,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[],"families":[],"profiles":[null]}""")]
    [InlineData("""{"schemaVersion":3,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[]}""")]
    [InlineData("""{"schemaVersion":4,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[]}""")]
    [InlineData("""{"schemaVersion":4,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[],"families":[{"name":"x"}]}""")]
    [InlineData("""{"schemaVersion":3,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[{"name":"x"}]}""")]
    [InlineData("""{"schemaVersion":2,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[{"name":"x"}]}""")]
    public async Task Import_Invalid_Throws_AndLeavesDataUntouched(string json)
    {
        var before = await SeedData();

        await Assert.ThrowsAsync<BackupFormatException>(() => Backup.ImportAsync(json));

        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Import_ReplacesAtomically_NeverClearsStoresOneByOne()
    {
        await SeedData();
        var json = await Backup.ExportAsync();
        var gated = new GatedRecordStore(_store);

        await new BackupService(gated, _time).ImportAsync(json);

        Assert.Equal(0, gated.Clears);
    }

    [Fact]
    public async Task Import_ReplacesExistingData()
    {
        await SeedData();
        var json = await Backup.ExportAsync();
        var extra = new Exercise { Id = Guid.NewGuid(), Name = "Only before import" };
        await _store.PutAsync(StoreNames.Exercises, extra);

        await Backup.ImportAsync(json);

        Assert.DoesNotContain(await _store.GetAllAsync<Exercise>(StoreNames.Exercises), e => e.Id == extra.Id);
    }

    [Fact]
    public async Task Import_Version1_RestoresData_AndClearsPlans()
    {
        await SeedData();
        using var exported = JsonDocument.Parse(await Backup.ExportAsync());
        var v1 = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            exportedAt = exported.RootElement.GetProperty("exportedAt"),
            exercises = exported.RootElement.GetProperty("exercises"),
            workouts = exported.RootElement.GetProperty("workouts"),
            sets = exported.RootElement.GetProperty("sets"),
        });

        await Backup.ImportAsync(v1);

        Assert.Empty(await _store.GetAllAsync<WorkoutPlan>(StoreNames.Plans));
        Assert.Empty(await _store.GetAllAsync<Routine>(StoreNames.Routines));
        Assert.Single(await _store.GetAllAsync<Workout>(StoreNames.Workouts));
    }

    [Fact]
    public async Task Import_Version2_RestoresPlans_AndClearsRoutines()
    {
        await SeedData();
        using var exported = JsonDocument.Parse(await Backup.ExportAsync());
        var v2 = JsonSerializer.Serialize(new
        {
            schemaVersion = 2,
            exportedAt = exported.RootElement.GetProperty("exportedAt"),
            exercises = exported.RootElement.GetProperty("exercises"),
            workouts = exported.RootElement.GetProperty("workouts"),
            sets = exported.RootElement.GetProperty("sets"),
            plans = exported.RootElement.GetProperty("plans"),
        });

        await Backup.ImportAsync(v2);

        Assert.Empty(await _store.GetAllAsync<Routine>(StoreNames.Routines));
        Assert.Equal(2, (await _store.GetAllAsync<WorkoutPlan>(StoreNames.Plans)).Count);
    }

    [Fact]
    public async Task Import_Version3_WithoutRoutines_SaysSo()
    {
        var e = await Assert.ThrowsAsync<BackupFormatException>(() => Backup.ImportAsync(
            """{"schemaVersion":3,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[]}"""));
        Assert.Equal("This backup is incomplete: routines are missing.", e.Message);
    }

    [Fact]
    public async Task Import_OverlappingRoutines_RestoredAsIs()
    {
        var a = new Routine { Id = Guid.NewGuid(), Name = "A", StartDate = new DateOnly(2026, 12, 1), Days = [null] };
        var b = a with { Id = Guid.NewGuid(), Name = "B" };
        await _store.PutAsync(StoreNames.Routines, a);
        await _store.PutAsync(StoreNames.Routines, b);
        var json = await Backup.ExportAsync();
        await ClearAll();

        await Backup.ImportAsync(json);

        Assert.Equal(["A", "B"], (await _store.GetAllAsync<Routine>(StoreNames.Routines)).Select(r => r.Name).Order());
    }

    [Fact]
    public async Task Import_NewerVersion_SaysWhichVersionsWork()
    {
        var e = await Assert.ThrowsAsync<BackupFormatException>(() => Backup.ImportAsync(
            """{"schemaVersion":9,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[],"families":[]}"""));
        Assert.Equal("This backup has version 9; this app can restore versions 1 to 8.", e.Message);
    }

    [Fact]
    public async Task ExportImport_KeepsPlanSets_AndWorkoutExpectedSets()
    {
        await SeedData();
        var exercise = Guid.NewGuid();
        var plan = new WorkoutPlan
        {
            Id = Guid.NewGuid(), Name = "Sets", ExerciseIds = [exercise],
            SetsPerExercise = new Dictionary<Guid, int> { [exercise] = 4 },
        };
        var workout = new Workout { Id = Guid.NewGuid(), ExpectedSets = new Dictionary<Guid, int> { [exercise] = 4 } };
        await _store.PutAsync(StoreNames.Plans, plan);
        await _store.PutAsync(StoreNames.Workouts, workout);
        var json = await Backup.ExportAsync();
        await ClearAll();

        await Backup.ImportAsync(json);

        Assert.Equal(4, (await _store.GetAllAsync<WorkoutPlan>(StoreNames.Plans)).Single(p => p.Id == plan.Id).SetsFor(exercise));
        Assert.Equal(4, (await _store.GetAllAsync<Workout>(StoreNames.Workouts)).Single(w => w.Id == workout.Id).ExpectedSets[exercise]);
    }

    [Fact]
    public async Task Import_Version6_PlansExpectThreeSets()
    {
        var plan = Guid.NewGuid();
        var exercise = Guid.NewGuid();
        var json = $$"""
            {"schemaVersion":6,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],
             "plans":[{"id":"{{plan}}","name":"Old","exerciseIds":["{{exercise}}"]}],"routines":[],"families":[],"profiles":[]}
            """;

        await Backup.ImportAsync(json);

        var loaded = (await _store.GetAllAsync<WorkoutPlan>(StoreNames.Plans)).Single(p => p.Id == plan);
        Assert.Empty(loaded.SetsPerExercise);
        Assert.Equal(3, loaded.SetsFor(exercise));
    }

    [Fact]
    public async Task Import_v4WithoutFamilies_Throws()
    {
        var e = await Assert.ThrowsAsync<BackupFormatException>(() => Backup.ImportAsync(
            """{"schemaVersion":4,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[]}"""));
        Assert.Equal("This backup is incomplete: exercise families are missing.", e.Message);
    }

    [Fact]
    public async Task Export_IncludesFamilies_AndSchema8()
    {
        await SeedData();
        using var doc = JsonDocument.Parse(await Backup.ExportAsync());

        Assert.Equal(8, doc.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Contains(doc.RootElement.GetProperty("families").EnumerateArray(),
            f => f.GetProperty("name").GetString() == "Bench Press");
    }

    [Fact]
    public async Task RoundTrip_v4_RestoresFamiliesAndVariations()
    {
        var before = await SeedData();
        var json = await Backup.ExportAsync();
        await ClearAll();

        await Backup.ImportAsync(json);

        Assert.Equal(before, await Snapshot());
        var exercises = await _store.GetAllAsync<Exercise>(StoreNames.Exercises);
        Assert.NotEmpty(await _store.GetAllAsync<ExerciseFamily>(StoreNames.Families));
        Assert.All(exercises, e => Assert.NotNull(e.FamilyId));
    }

    [Fact]
    public async Task RoundTrip_v6_KeepsSeatedAndDirection()
    {
        var family = new ExerciseFamily { Id = Guid.NewGuid(), Name = "Curl", Targets = [new(Muscle.Biceps, 1.0m)], IsCustom = true };
        var variation = new Exercise { Id = Guid.NewGuid(), Name = "x", Equipment = Equipment.Dumbbell, Seated = true, Direction = Direction.Incline };
        await new ExerciseFamilyRepository(_store, _time).SaveAsync(family, [variation]);
        var json = await Backup.ExportAsync();
        await ClearAll();

        await Backup.ImportAsync(json);

        var restored = Assert.Single(await _store.GetAllAsync<Exercise>(StoreNames.Exercises), e => e.Id == variation.Id);
        Assert.True(restored.Seated);
        Assert.Equal(Direction.Incline, restored.Direction);
        Assert.Equal("Seated Incline Dumbbell Curl", restored.Name);
    }

    [Fact]
    public async Task Import_v5File_KeepsNamesAndSets()
    {
        var familyId = "6a2b6a50-0000-4000-8000-00000000000a";
        var exerciseId = "6a2b6a50-0000-4000-8000-00000000000b";
        var v5 = $$"""
        {"schemaVersion":5,"exportedAt":"2026-12-18T10:00:00+00:00",
         "exercises":[{"id":"{{exerciseId}}","createdAt":"2026-01-01T00:00:00+00:00","updatedAt":"2026-01-01T00:00:00+00:00","deletedAt":null,
           "name":"Cable Seated Row","equipment":"Cable","targets":[{"muscle":"UpperBack","factor":1.0}],"lowerIsBetter":false,
           "familyId":"{{familyId}}","attachment":null,"singleArm":false,"isCustom":true,"isArchived":false}],
         "workouts":[{"id":"6a2b6a50-0000-4000-8000-000000000001","createdAt":"2026-12-01T10:00:00+00:00","updatedAt":"2026-12-01T10:00:00+00:00","deletedAt":null,
           "startedAt":"2026-12-01T10:00:00+00:00","endedAt":null,"notes":null}],
         "sets":[{"id":"6a2b6a50-0000-4000-8000-000000000002","createdAt":"2026-12-01T10:00:00+00:00","updatedAt":"2026-12-01T10:00:00+00:00","deletedAt":null,
           "workoutId":"6a2b6a50-0000-4000-8000-000000000001","exerciseId":"{{exerciseId}}","weightKg":62.5,"reps":8,"isWarmup":false}],
         "plans":[],"routines":[],
         "families":[{"id":"{{familyId}}","createdAt":"2026-01-01T00:00:00+00:00","updatedAt":"2026-01-01T00:00:00+00:00","deletedAt":null,
           "name":"Seated Row","targets":[{"muscle":"UpperBack","factor":1.0}],"isCustom":true}],
         "profiles":[]}
        """;

        await Backup.ImportAsync(v5);

        var row = Assert.Single(await _store.GetAllAsync<Exercise>(StoreNames.Exercises), e => e.Id == Guid.Parse(exerciseId));
        Assert.Equal("Cable Seated Row", row.Name);
        Assert.False(row.Seated);
        Assert.Null(row.Direction);
        var set = Assert.Single(await _store.GetAllAsync<WorkoutSet>(StoreNames.Sets));
        Assert.Equal((row.Id, 62.5m, 8), (set.ExerciseId, set.WeightKg, set.Reps));
    }

    [Fact]
    public async Task Import_v3File_MigratesIntoFamilies()
    {
        var benchId = "0f1d0e0a-486f-4056-b130-7ccd1c75bfea";
        var v3 = $$"""
        {"schemaVersion":3,"exportedAt":"2026-12-18T10:00:00+00:00",
         "exercises":[{"id":"{{benchId}}","createdAt":"2026-01-01T00:00:00+00:00","updatedAt":"2026-01-01T00:00:00+00:00","deletedAt":null,
           "name":"Bench Press","equipment":"Barbell","targets":[{"muscle":"Chest","factor":1.0}],"lowerIsBetter":false,"isCustom":false,"isArchived":false}],
         "workouts":[{"id":"6a2b6a50-0000-4000-8000-000000000001","createdAt":"2026-12-01T10:00:00+00:00","updatedAt":"2026-12-01T10:00:00+00:00","deletedAt":null,
           "startedAt":"2026-12-01T10:00:00+00:00","endedAt":null,"notes":null}],
         "sets":[{"id":"6a2b6a50-0000-4000-8000-000000000002","createdAt":"2026-12-01T10:00:00+00:00","updatedAt":"2026-12-01T10:00:00+00:00","deletedAt":null,
           "workoutId":"6a2b6a50-0000-4000-8000-000000000001","exerciseId":"{{benchId}}","weight":80,"reps":5,"isWarmup":false}],
         "plans":[],"routines":[]}
        """;

        await Backup.ImportAsync(v3);

        var exercises = await _store.GetAllAsync<Exercise>(StoreNames.Exercises);
        Assert.All(exercises, e => Assert.NotNull(e.FamilyId));
        var set = Assert.Single(await _store.GetAllAsync<WorkoutSet>(StoreNames.Sets));
        var bench = Assert.Single(exercises, e => e.Id == set.ExerciseId);
        Assert.Equal("Barbell Bench Press", bench.Name);
        Assert.Contains(await _store.GetAllAsync<ExerciseFamily>(StoreNames.Families), f => f.Id == bench.FamilyId);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public async Task Import_FileWithoutRestTimes_GivesTwoMinutes(int version)
    {
        var id = Guid.NewGuid();
        var json = $$"""
        {"schemaVersion":{{version}},"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[],
         "families":[{"id":"{{id}}","name":"My Curl","targets":[{"muscle":"Biceps","factor":1.0}],"isCustom":true}],"profiles":[]}
        """;

        await Backup.ImportAsync(json);

        var families = await _store.GetAllAsync<ExerciseFamily>(StoreNames.Families);
        Assert.Contains(families, f => f.Id == id);
        Assert.All(families, f => Assert.Equal(120, f.RestSeconds));
    }

    [Fact]
    public async Task RoundTrip_KeepsRestTime()
    {
        var family = new ExerciseFamily { Id = Guid.NewGuid(), Name = "My Curl", Targets = [new(Muscle.Biceps, 1.0m)], IsCustom = true, RestSeconds = 180 };
        await new ExerciseFamilyRepository(_store, _time).SaveAsync(family, [new Exercise { Id = Guid.NewGuid(), Name = "x", Equipment = Equipment.Dumbbell }]);
        var json = await Backup.ExportAsync();
        await ClearAll();

        await Backup.ImportAsync(json);

        Assert.Equal(180, Assert.Single(await _store.GetAllAsync<ExerciseFamily>(StoreNames.Families), f => f.Id == family.Id).RestSeconds);
    }
}
