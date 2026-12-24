using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Backup;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Backup;

public class ProfileBackupTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 17, 0, 0, TimeSpan.Zero));
    private BackupService Backup => new(_store, _time);
    private ProfileRepository Profiles => new(_store, _time);

    private async Task<Profile> SeedProfile()
    {
        await Profiles.SaveDetailsAsync("Sam", "182", "sam@example.com", "1990-05-14");
        return await Profiles.SavePictureAsync("data:image/jpeg;base64,AAAA");
    }

    [Fact]
    public async Task RoundTrip_RestoresProfileAndPicture()
    {
        var saved = await SeedProfile();
        var json = await Backup.ExportAsync();
        await Profiles.SaveDetailsAsync("Other", "", "", "");
        await Profiles.SavePictureAsync(null);

        await Backup.ImportAsync(json);

        Assert.Equal(saved, await Profiles.GetAsync());
        Assert.Equal(5, JsonNode.Parse(json)!["schemaVersion"]!.GetValue<int>());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Import_OlderVersion_LeavesProfile_AndRestoresWorkouts(int version)
    {
        var workout = await new WorkoutRepository(_store, _time).CreatePastAsync(_time.GetUtcNow().AddDays(-1));
        var file = JsonNode.Parse(await Backup.ExportAsync())!.AsObject();
        file["schemaVersion"] = version;
        file.Remove("profiles");
        await _store.ClearAsync(StoreNames.Workouts);
        var saved = await SeedProfile();

        await Backup.ImportAsync(file.ToJsonString());

        Assert.Equal(saved, await Profiles.GetAsync());
        Assert.Equal(workout.Id, Assert.Single(await _store.GetAllAsync<Workout>(StoreNames.Workouts)).Id);
    }

    [Fact]
    public async Task Import_Version5_WithEmptyList_RemovesProfile()
    {
        var json = await Backup.ExportAsync();
        await SeedProfile();

        await Backup.ImportAsync(json);

        Assert.Null(await Profiles.GetAsync());
    }
}
