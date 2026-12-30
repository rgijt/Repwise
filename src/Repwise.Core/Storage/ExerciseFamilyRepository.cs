using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public sealed class ExerciseFamilyRepository(IRecordStore store, TimeProvider time) : IExerciseFamilyRepository
{
    /// <summary>Every read-then-write goes through this, so concurrent saves never validate against stale data.</summary>
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private async Task<List<ExerciseFamily>> Live() =>
        (await store.GetAllAsync<ExerciseFamily>(StoreNames.Families)).Where(f => f.DeletedAt is null).ToList();

    public async Task<IReadOnlyList<ExerciseFamily>> GetAllAsync() =>
        (await Live()).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<ExerciseFamily?> GetAsync(Guid id) => (await Live()).FirstOrDefault(f => f.Id == id);

    public async Task<IReadOnlyList<Exercise>> GetVariationsAsync(Guid familyId) =>
        (await store.GetAllAsync<Exercise>(StoreNames.Exercises))
            .Where(e => e.FamilyId == familyId && e.DeletedAt is null)
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public async Task<(ExerciseFamily Family, IReadOnlyList<Exercise> Variations)> SaveAsync(
        ExerciseFamily family, IReadOnlyList<Exercise> variations)
    {
        await _writeLock.WaitAsync();
        try
        {
            var name = family.Name?.Trim() ?? string.Empty;
            var targets = family.Targets.ToList();
            var live = variations.Where(v => v.DeletedAt is null).ToList();

            if (name.Length == 0) Fail("Give the exercise a name.");
            if (!targets.Any(t => t.Factor == 1.0m)) Fail("Pick at least one primary muscle.");
            if (targets.GroupBy(t => t.Muscle).Any(g => g.Count() > 1)) Fail("Each muscle can be listed only once.");
            if (family.RestSeconds is < ExerciseFamily.MinRestSeconds or > ExerciseFamily.MaxRestSeconds
                || family.RestSeconds % ExerciseFamily.RestStepSeconds != 0)
                Fail("Rest time must be 0:15 to 10:00, in steps of 15 seconds.");
            if (live.Count == 0) Fail("Add at least one variation.");
            foreach (var v in live)
            {
                if (v.Attachment is not null && v.Equipment != Equipment.Cable) Fail("Only cable variations can have an attachment.");
                if (v.SingleArm && !EquipmentInfo.AllowsSingleArm(v.Equipment)) Fail($"{EquipmentInfo.Label(v.Equipment)} can't be single arm.");
            }

            var names = live.Select(v => VariationName.For(name, targets, v.Equipment, v.Attachment, v.SingleArm, v.Seated, v.Direction)).ToList();
            var seen = new HashSet<(Equipment, Attachment?, bool, bool, Direction?)>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < live.Count; i++)
                if (!seen.Add((live[i].Equipment, live[i].Attachment, live[i].SingleArm, live[i].Seated, live[i].Direction)) || !seenNames.Add(names[i]))
                    Fail($"“{names[i]}” is listed twice.");

            if ((await Live()).Any(f => f.Id != family.Id && string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)))
                Fail($"There is already an exercise called “{name}”.");

            var passedIds = variations.Select(v => v.Id).ToHashSet();
            var outside = (await store.GetAllAsync<Exercise>(StoreNames.Exercises))
                .Where(e => e.DeletedAt is null && e.FamilyId != family.Id && !passedIds.Contains(e.Id))
                .Select(e => e.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var n in names)
                if (outside.Contains(n)) Fail($"There is already an exercise called “{n}”.");

            var existing = (await store.GetAllAsync<ExerciseFamily>(StoreNames.Families)).FirstOrDefault(f => f.Id == family.Id);
            var now = time.GetUtcNow();
            var savedFamily = family with
            {
                Name = name,
                Targets = targets,
                CreatedAt = existing?.CreatedAt ?? (family.CreatedAt == default ? now : family.CreatedAt),
                UpdatedAt = now,
            };

            var savedVariations = variations.Select(v => v.DeletedAt is not null
                ? v with { UpdatedAt = now }
                : v with
                {
                    FamilyId = family.Id,
                    Targets = targets,
                    Name = VariationName.For(name, targets, v.Equipment, v.Attachment, v.SingleArm, v.Seated, v.Direction),
                    LowerIsBetter = v.Equipment == Equipment.AssistedMachine,
                    CreatedAt = v.CreatedAt == default ? now : v.CreatedAt,
                    UpdatedAt = now,
                }).ToList();

            await store.PutAsync(StoreNames.Families, savedFamily);
            await store.PutManyAsync(StoreNames.Exercises, savedVariations);
            return (savedFamily, savedVariations.Where(v => v.DeletedAt is null).ToList());
        }
        finally { _writeLock.Release(); }
    }

    public async Task RemoveAsync(Guid familyId)
    {
        await _writeLock.WaitAsync();
        try
        {
            var family = (await Live()).FirstOrDefault(f => f.Id == familyId);
            if (family is null) return;
            var sets = await store.GetAllAsync<WorkoutSet>(StoreNames.Sets);
            var workouts = await store.GetAllAsync<Workout>(StoreNames.Workouts);
            var plans = await store.GetAllAsync<WorkoutPlan>(StoreNames.Plans);
            var now = time.GetUtcNow();
            var archivedAny = false;
            var writes = new List<Exercise>();
            foreach (var v in (await store.GetAllAsync<Exercise>(StoreNames.Exercises)).Where(e => e.FamilyId == familyId && e.DeletedAt is null))
            {
                if (ExerciseUsage.IsUsed(v.Id, sets, workouts, plans))
                {
                    archivedAny = true;
                    writes.Add(v with { IsArchived = true, UpdatedAt = now });
                }
                else writes.Add(v with { DeletedAt = now, UpdatedAt = now });
            }
            await store.PutManyAsync(StoreNames.Exercises, writes);
            if (!archivedAny) await store.PutAsync(StoreNames.Families, family with { DeletedAt = now, UpdatedAt = now });
        }
        finally { _writeLock.Release(); }
    }

    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    private static void Fail(string message) => throw new FamilyValidationException(message);
}
