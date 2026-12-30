using System.Text.Json;
using System.Text.Json.Serialization;
using Repwise.Core.Domain;
using Repwise.Core.Storage;

namespace Repwise.Core.Backup;

/// <summary>Exports all data (soft-deleted records included) to one JSON file and restores it.</summary>
public sealed class BackupService(IRecordStore store, TimeProvider time)
{
    /// <summary>2 adds plans, 3 adds routines, 4 adds exercise families, 5 adds the profile,
    /// 6 adds seated and direction to exercises, 7 adds expected sets to plans and workouts,
    /// 8 adds the rest time to exercise families.
    /// Older files are still restored (without what they lack); they leave the profile on the phone as it is.</summary>
    public const int SchemaVersion = 8;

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
        IReadOnlyList<WorkoutPlan>? Plans = null,
        IReadOnlyList<Routine>? Routines = null,
        IReadOnlyList<ExerciseFamily>? Families = null,
        IReadOnlyList<Profile>? Profiles = null);

    public async Task<string> ExportAsync()
    {
        var file = new BackupFile(
            SchemaVersion,
            time.GetUtcNow(),
            await store.GetAllAsync<Exercise>(StoreNames.Exercises),
            await store.GetAllAsync<Workout>(StoreNames.Workouts),
            await store.GetAllAsync<WorkoutSet>(StoreNames.Sets),
            await store.GetAllAsync<WorkoutPlan>(StoreNames.Plans),
            await store.GetAllAsync<Routine>(StoreNames.Routines),
            await store.GetAllAsync<ExerciseFamily>(StoreNames.Families),
            await store.GetAllAsync<Profile>(StoreNames.Profile));
        return JsonSerializer.Serialize(file, Options);
    }

    /// <summary>
    /// Replaces all data with the backup. The whole file is validated first: on any problem
    /// a <see cref="BackupFormatException"/> is thrown and existing data is left untouched.
    /// </summary>
    public async Task ImportAsync(string json)
    {
        var file = Parse(json);

        await store.ReplaceAllAsync(file.Exercises!, file.Workouts!, file.Sets!, file.Plans ?? [], file.Routines ?? [], file.Families ?? [], file.Profiles);
        // Files from before families: seeds the library and moves their exercises into families.
        await new ExerciseCatalog(store, time).EnsureAsync();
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
        if (file.SchemaVersion is not (>= 1 and <= SchemaVersion))
            throw new BackupFormatException($"This backup has version {file.SchemaVersion}; this app can restore versions 1 to {SchemaVersion}.");
        if (file.Exercises is null || file.Workouts is null || file.Sets is null)
            throw new BackupFormatException("This backup is incomplete: exercises, workouts or sets are missing.");
        if (file.SchemaVersion >= 2 && file.Plans is null)
            throw new BackupFormatException("This backup is incomplete: plans are missing.");
        if (file.SchemaVersion >= 3 && file.Routines is null)
            throw new BackupFormatException("This backup is incomplete: routines are missing.");
        if (file.SchemaVersion >= 4 && file.Families is null)
            throw new BackupFormatException("This backup is incomplete: exercise families are missing.");
        if (file.SchemaVersion >= 5 && file.Profiles is null)
            throw new BackupFormatException("This backup is incomplete: the profile is missing.");
        if (file.SchemaVersion == 1) file = file with { Plans = [] };
        if (file.SchemaVersion <= 2) file = file with { Routines = [] };
        if (file.SchemaVersion <= 3) file = file with { Families = [] };
        if (file.SchemaVersion <= 4) file = file with { Profiles = null };

        IEnumerable<Entity> all = [.. file.Exercises, .. file.Workouts, .. file.Sets, .. file.Plans!, .. file.Routines!, .. file.Families!, .. file.Profiles ?? []];
        if (all.Any(e => e is null || e.Id == Guid.Empty))
            throw new BackupFormatException("This backup contains records without an id.");
        return file;
    }
}
