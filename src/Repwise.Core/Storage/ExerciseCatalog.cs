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
        // An exercise whose family is missing, or deleted while the exercise is live, is handled as if it had none.
        var preFamily = storedExercises.Where(e => !HasUsableFamily(e, families)).ToList();
        // Built-ins the owner gave other equipment or "lower is better" keep that shape in a family of their own,
        // so their logged sets keep their meaning; so do built-ins whose library family was deleted.
        var builtIn = preFamily.Where(e => SeedExercises.ContainsKey(e.Id) && !KeepsOwnShape(e, families)).ToList();
        var custom = preFamily.Where(e => !SeedExercises.ContainsKey(e.Id) || KeepsOwnShape(e, families)).ToList();
        var builtInIds = builtIn.Select(e => e.Id).ToHashSet();

        // 1. Families: seed families not stored yet, and one custom family per pre-family custom (or own-shape built-in) exercise.
        var newFamilies = new List<ExerciseFamily>();
        foreach (var seed in SeedCatalog.Families.Where(f => !families.ContainsKey(f.Id)))
        {
            var family = seed with { Targets = EditedTargets(seed, exercisesById, builtInIds) ?? seed.Targets, CreatedAt = now, UpdatedAt = now };
            families[family.Id] = family;
            newFamilies.Add(family);
        }

        var customNames = custom.ToDictionary(e => e.Id,
            e => SeedNames.Contains(e.Name.Trim()) ? e.Name + CustomSuffix : e.Name);
        foreach (var exercise in custom.Where(e => !families.TryGetValue(e.Id, out var own) || !Usable(own, e)))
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
                Seated = seed.Seated,
                Direction = seed.Direction,
                LowerIsBetter = seed.LowerIsBetter,
                Name = VariationName.For(family.Name, family.Targets, seed.Equipment, seed.Attachment, seed.SingleArm, seed.Seated, seed.Direction),
                Targets = family.Targets,
                UpdatedAt = now,
            });
        }

        // 3. Pre-family custom exercises (and own-shape built-ins) join their own family and keep their name (unless it clashes with the library).
        foreach (var exercise in custom)
        {
            exerciseWrites.Add(exercise with
            {
                FamilyId = exercise.Id,
                Equipment = exercise.LowerIsBetter ? Equipment.AssistedMachine : exercise.Equipment,
                Attachment = null,
                SingleArm = false,
                Seated = false,
                Direction = null,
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
                Name = VariationName.For(family.Name, family.Targets, seed.Equipment, seed.Attachment, seed.SingleArm, seed.Seated, seed.Direction),
                Targets = family.Targets,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        // 5. Exercises after families, so a family always exists before anything points at it.
        if (exerciseWrites.Count > 0)
            await store.PutManyAsync(StoreNames.Exercises, exerciseWrites);
    }

    private static bool Usable(ExerciseFamily family, Exercise exercise) => family.DeletedAt is null || exercise.DeletedAt is not null;

    private static bool HasUsableFamily(Exercise exercise, IReadOnlyDictionary<Guid, ExerciseFamily> families) =>
        exercise.FamilyId is { } id && families.TryGetValue(id, out var family) && Usable(family, exercise);

    /// <summary>
    /// True for a built-in that cannot take its seed shape: the owner changed its equipment or "lower is better"
    /// (it matches neither its pre-family shape nor its current seed shape), or its stored library family is deleted
    /// while the exercise is live.
    /// </summary>
    private static bool KeepsOwnShape(Exercise exercise, IReadOnlyDictionary<Guid, ExerciseFamily> storedFamilies)
    {
        if (!SeedExercises.TryGetValue(exercise.Id, out var seed)) return false;
        if (storedFamilies.TryGetValue(seed.FamilyId!.Value, out var seedFamily) && !Usable(seedFamily, exercise)) return true;
        var shape = new LegacySeedShape(exercise.Equipment, exercise.LowerIsBetter);
        if (shape == new LegacySeedShape(seed.Equipment, seed.LowerIsBetter)) return false;
        return LegacySeedShapes.ById.TryGetValue(exercise.Id, out var legacy) && shape != legacy;
    }

    /// <summary>
    /// The muscles of the first pre-family built-in exercise of this family (by seed order) that joins the family and
    /// whose muscles differ from its old seed definition, i.e. the owner edited them; null when none was edited.
    /// </summary>
    private static IReadOnlyList<MuscleTarget>? EditedTargets(ExerciseFamily seed, IReadOnlyDictionary<Guid, Exercise> stored,
        IReadOnlySet<Guid> joining)
    {
        foreach (var variation in SeedCatalog.Exercises.Where(e => e.FamilyId == seed.Id))
        {
            if (!joining.Contains(variation.Id) || !stored.TryGetValue(variation.Id, out var exercise)) continue;
            if (!LegacySeedTargets.ById.TryGetValue(variation.Id, out var legacy)) continue;
            if (!exercise.Targets.ToHashSet().SetEquals(legacy)) return exercise.Targets;
        }
        return null;
    }
}
