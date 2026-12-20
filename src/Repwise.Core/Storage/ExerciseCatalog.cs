using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

/// <summary>
/// Keeps the built-in library in the store and moves pre-family exercises into families.
/// Runs on every start; each step skips what is already done, so a rerun after a crash finishes the job
/// and a run with nothing to do writes nothing. Exercise ids never change.
/// </summary>
public sealed class ExerciseCatalog(IRecordStore store, TimeProvider time)
{
    private const string CustomSuffix = " (custom)";

    private static readonly Dictionary<Guid, Exercise> SeedExercises = SeedCatalog.Exercises.ToDictionary(e => e.Id);

    private static readonly HashSet<string> SeedNames = SeedCatalog.Families.Select(f => f.Name)
        .Concat(SeedCatalog.Exercises.Select(e => e.Name))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task EnsureAsync()
    {
        var now = time.GetUtcNow();
        var storedFamilies = await store.GetAllAsync<ExerciseFamily>(StoreNames.Families);
        var storedExercises = await store.GetAllAsync<Exercise>(StoreNames.Exercises);

        var families = storedFamilies.ToDictionary(f => f.Id);
        var exercisesById = storedExercises.ToDictionary(e => e.Id);
        var preFamily = storedExercises.Where(e => e.FamilyId is null).ToList();
        var builtIn = preFamily.Where(e => SeedExercises.ContainsKey(e.Id)).ToList();
        var custom = preFamily.Where(e => !SeedExercises.ContainsKey(e.Id)).ToList();

        // 1. Families: seed families not stored yet, and one custom family per pre-family custom exercise.
        var newFamilies = new List<ExerciseFamily>();
        foreach (var seed in SeedCatalog.Families.Where(f => !families.ContainsKey(f.Id)))
        {
            var family = seed with { Targets = EditedTargets(seed, exercisesById) ?? seed.Targets, CreatedAt = now, UpdatedAt = now };
            families[family.Id] = family;
            newFamilies.Add(family);
        }

        var customNames = custom.ToDictionary(e => e.Id,
            e => SeedNames.Contains(e.Name.Trim()) ? e.Name + CustomSuffix : e.Name);
        foreach (var exercise in custom.Where(e => !families.ContainsKey(e.Id)))
        {
            var family = new ExerciseFamily
            {
                Id = exercise.Id,
                Name = customNames[exercise.Id],
                Targets = exercise.Targets,
                IsCustom = true,
                CreatedAt = now,
                UpdatedAt = now,
                DeletedAt = exercise.DeletedAt,
            };
            families[family.Id] = family;
            newFamilies.Add(family);
        }

        if (newFamilies.Count > 0)
            await store.PutManyAsync(StoreNames.Families, newFamilies);

        var exerciseWrites = new List<Exercise>();

        // 2. Pre-family built-in exercises take the seed shape and their family's name and muscles.
        foreach (var exercise in builtIn)
        {
            var seed = SeedExercises[exercise.Id];
            var family = families[seed.FamilyId!.Value];
            exerciseWrites.Add(exercise with
            {
                FamilyId = family.Id,
                Equipment = seed.Equipment,
                Attachment = seed.Attachment,
                SingleArm = seed.SingleArm,
                LowerIsBetter = seed.LowerIsBetter,
                Name = VariationName.For(family.Name, family.Targets, seed.Equipment, seed.Attachment, seed.SingleArm),
                Targets = family.Targets,
                UpdatedAt = now,
            });
        }

        // 3. Pre-family custom exercises join their own family and keep their name (unless it clashes with the library).
        foreach (var exercise in custom)
        {
            exerciseWrites.Add(exercise with
            {
                FamilyId = exercise.Id,
                Equipment = exercise.LowerIsBetter ? Equipment.AssistedMachine : exercise.Equipment,
                Attachment = null,
                SingleArm = false,
                Name = customNames[exercise.Id],
                UpdatedAt = now,
            });
        }

        // 4. Seed variations not stored yet, with their family's muscles.
        foreach (var seed in SeedCatalog.Exercises.Where(e => !exercisesById.ContainsKey(e.Id)))
        {
            var family = families[seed.FamilyId!.Value];
            exerciseWrites.Add(seed with
            {
                Name = VariationName.For(family.Name, family.Targets, seed.Equipment, seed.Attachment, seed.SingleArm),
                Targets = family.Targets,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        // 5. Exercises after families, so a family always exists before anything points at it.
        if (exerciseWrites.Count > 0)
            await store.PutManyAsync(StoreNames.Exercises, exerciseWrites);
    }

    /// <summary>
    /// The muscles of the first pre-family built-in exercise of this family (by seed order) whose muscles differ
    /// from its old seed definition, i.e. the owner edited them; null when none was edited.
    /// </summary>
    private static IReadOnlyList<MuscleTarget>? EditedTargets(ExerciseFamily seed, IReadOnlyDictionary<Guid, Exercise> stored)
    {
        foreach (var variation in SeedCatalog.Exercises.Where(e => e.FamilyId == seed.Id))
        {
            if (!stored.TryGetValue(variation.Id, out var exercise) || exercise.FamilyId is not null) continue;
            if (!LegacySeedTargets.ById.TryGetValue(variation.Id, out var legacy)) continue;
            if (!exercise.Targets.ToHashSet().SetEquals(legacy)) return exercise.Targets;
        }
        return null;
    }
}
