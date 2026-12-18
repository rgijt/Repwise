using System.Text.Json;
using System.Text.Json.Serialization;
using Repwise.Core.Domain;
using Repwise.Core.Storage;

namespace Repwise.Core.Backup;

/// <summary>Exports all data (soft-deleted records included) to one JSON file and restores it.</summary>
public sealed class BackupService(IRecordStore store, TimeProvider time)
{
    /// <summary>2 adds plans. Version 1 files are still restored (with no plans).</summary>
    public const int SchemaVersion = 2;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record BackupFile(
        int SchemaVersion,
        DateTimeOffset ExportedAt,
        IReadOnlyList<Exercise>? Exercises,
        IReadOnlyList<Workout>? Workouts,
        IReadOnlyList<WorkoutSet>? Sets,
        IReadOnlyList<WorkoutPlan>? Plans = null);

    public async Task<string> ExportAsync()
    {
        var file = new BackupFile(
            SchemaVersion,
            time.GetUtcNow(),
            await store.GetAllAsync<Exercise>(StoreNames.Exercises),
            await store.GetAllAsync<Workout>(StoreNames.Workouts),
            await store.GetAllAsync<WorkoutSet>(StoreNames.Sets),
            await store.GetAllAsync<WorkoutPlan>(StoreNames.Plans));
        return JsonSerializer.Serialize(file, Options);
    }

    /// <summary>
    /// Replaces all data with the backup. The whole file is validated first: on any problem
    /// a <see cref="BackupFormatException"/> is thrown and existing data is left untouched.
    /// </summary>
    public async Task ImportAsync(string json)
    {
        var file = Parse(json);

        await store.ReplaceAllAsync(file.Exercises!, file.Workouts!, file.Sets!, file.Plans ?? [], []);
    }

    /// <summary>Checks a backup without changing anything. Throws <see cref="BackupFormatException"/> when invalid.</summary>
    public static void Validate(string json) => Parse(json);

    private static BackupFile Parse(string json)
    {
        BackupFile? file;
        try
        {
            file = JsonSerializer.Deserialize<BackupFile>(json, Options);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or ArgumentException)
        {
            throw new BackupFormatException("This file is not a Repwise backup.", e);
        }

        if (file is null) throw new BackupFormatException("This file is not a Repwise backup.");
        if (file.SchemaVersion is not (1 or 2))
            throw new BackupFormatException($"This backup has version {file.SchemaVersion}; this app can restore versions 1 and 2.");
        if (file.Exercises is null || file.Workouts is null || file.Sets is null)
            throw new BackupFormatException("This backup is incomplete: exercises, workouts or sets are missing.");
        if (file.SchemaVersion == 2 && file.Plans is null)
            throw new BackupFormatException("This backup is incomplete: plans are missing.");
        if (file.SchemaVersion == 1) file = file with { Plans = [] };

        IEnumerable<Entity> all = [.. file.Exercises, .. file.Workouts, .. file.Sets, .. file.Plans!];
        if (all.Any(e => e is null || e.Id == Guid.Empty))
            throw new BackupFormatException("This backup contains records without an id.");
        return file;
    }
}
