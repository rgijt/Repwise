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
        await exercises.SaveAsync(new Exercise
        {
            Id = Guid.NewGuid(), Name = "My Machine", Equipment = Equipment.Machine, IsCustom = true, LowerIsBetter = true,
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
    });

    private async Task ClearAll()
    {
        await _store.ClearAsync(StoreNames.Exercises);
        await _store.ClearAsync(StoreNames.Workouts);
        await _store.ClearAsync(StoreNames.Sets);
        await _store.ClearAsync(StoreNames.Plans);
        await _store.ClearAsync(StoreNames.Routines);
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

    [Fact]
    public async Task Export_HasSchemaVersionAndTimestamp_AndReadableEnums()
    {
        await SeedData();
        using var doc = JsonDocument.Parse(await Backup.ExportAsync());

        Assert.Equal(3, doc.RootElement.GetProperty("schemaVersion").GetInt32());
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
    [InlineData("""{"schemaVersion":3,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[]}""")]
    [InlineData("""{"schemaVersion":4,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[]}""")]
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
            """{"schemaVersion":4,"exportedAt":"2026-12-18T10:00:00+00:00","exercises":[],"workouts":[],"sets":[],"plans":[],"routines":[]}"""));
        Assert.Equal("This backup has version 4; this app can restore versions 1, 2 and 3.", e.Message);
    }
}
