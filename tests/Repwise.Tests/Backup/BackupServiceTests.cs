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
        await exercises.EnsureSeededAsync();
        await exercises.SaveAsync(new Exercise
        {
            Id = Guid.NewGuid(), Name = "My Machine", Equipment = Equipment.Machine, IsCustom = true, LowerIsBetter = true,
            Targets = [new MuscleTarget(Muscle.Lats, 1.0m), new MuscleTarget(Muscle.Biceps, 0.5m)],
        });
        var w = await workouts.CreatePastAsync(_time.GetUtcNow().AddDays(-1));
        await workouts.SaveAsync(w with { Notes = "Heavy day" });
        await workouts.AddSetAsync(w.Id, SeedExercises.All[0].Id, 82.5m, 6, false);
        var deleted = await workouts.AddSetAsync(w.Id, SeedExercises.All[0].Id, 40, 10, true);
        await workouts.DeleteSetAsync(deleted.Id);
        return await Snapshot();
    }

    /// <summary>Raw store contents as canonical JSON, sorted by id.</summary>
    private async Task<string> Snapshot() => JsonSerializer.Serialize(new
    {
        exercises = (await _store.GetAllAsync<Exercise>(StoreNames.Exercises)).OrderBy(e => e.Id),
        workouts = (await _store.GetAllAsync<Workout>(StoreNames.Workouts)).OrderBy(e => e.Id),
        sets = (await _store.GetAllAsync<WorkoutSet>(StoreNames.Sets)).OrderBy(e => e.Id),
    });

    private async Task ClearAll()
    {
        await _store.ClearAsync(StoreNames.Exercises);
        await _store.ClearAsync(StoreNames.Workouts);
        await _store.ClearAsync(StoreNames.Sets);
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

        Assert.Equal(1, doc.RootElement.GetProperty("schemaVersion").GetInt32());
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
}
