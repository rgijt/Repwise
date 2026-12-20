# Exercise Variations Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Group exercises into families (Hammer Curl) whose variations (Dumbbell Hammer Curl, Single Arm Rope Cable Hammer Curl, …) are created in one go, stay separately tracked, and are found under their family in the picker.

**Architecture:** A new `ExerciseFamily` record in a new `families` store holds the name and muscles. `Exercise` stays the loggable unit and gains `FamilyId`, `Attachment` and `SingleArm`; its `Name` and `Targets` are written from the family on every family save. An idempotent `ExerciseCatalog.EnsureAsync()` replaces `EnsureSeededAsync`: it seeds families and variations and migrates pre-family data.

**Tech Stack:** .NET 10, Blazor WebAssembly, IndexedDB via `wwwroot/js/db.js`, xUnit + bUnit.

**Spec:** `docs/superpowers/specs/2026-12-20-exercise-variations-design.md`

## Global Constraints

- Existing exercise IDs never change. Existing `Equipment` values keep their numbers (Barbell 0 … Other 5); new values are appended in this order: `EzBar, MultiGripBar, TrapBar, SmithMachine, Kettlebell, ResistanceBand, AssistedMachine`.
- `Attachment` enum: `Rope, StraightBar, EzBar, VBar, LatBar, Cuff, Other`. No attachment = `null` ("Handle / none"). Only allowed with `Equipment.Cable`.
- Name = `[Single Arm|Single Leg] [Attachment word] [Equipment word] [Family name]`, empty parts skipped, single spaces. Bodyweight, equipment Other and attachment Other contribute no word; AssistedMachine's word is "Assisted". "Single Leg" when the family's first primary muscle is in `BodyPart.Legs`.
- Single arm allowed for: Dumbbell, Machine, Cable, Bodyweight, Other, Kettlebell, ResistanceBand. Not for: Barbell, EzBar, MultiGripBar, TrapBar, SmithMachine, AssistedMachine.
- Equipment UI order: Barbell, EZ Bar, Multi-Grip Bar, Trap Bar, Smith Machine, Dumbbell, Kettlebell, Cable, Machine, Assisted Machine, Resistance Band, Bodyweight, Other.
- `LowerIsBetter` is true exactly when `Equipment == AssistedMachine` for anything saved through a family.
- Exercise names are unique (case-insensitive) across all non-deleted exercises; family names unique across non-deleted families.
- Backup schema 4 adds `Families`; files of version 1–3 still restore.
- User-facing messages are plain sentences shown as is (the `RoutineValidationException` pattern).
- Run all tests with `dotnet test Repwise.slnx` from the repo root. Baseline: 533 passing.

## Review Focus

1. **A seeded exercise whose muscles the owner edited** keeps those muscles after migration, and they become the family's (test in Task 4).
2. **A custom exercise whose name equals a new seed name** (e.g. custom "Cable Fly") gets " (custom)" on itself and its family instead of a duplicate (test in Task 4).
3. **A migration that stopped halfway** (families written, exercises not) finishes on the next start without duplicate or orphan families (test in Task 4).
4. **Restoring a schema-3 backup** after upgrading ends with every exercise in a family and every set still pointing at an existing exercise (test in Task 5).
5. **Renaming a family so a variation name collides** with an exercise in another family is refused and nothing is written (test in Task 3).

---

## File map

| File | Responsibility |
|---|---|
| `src/Repwise.Core/Domain/Muscle.cs` | `Equipment` gains values; new `Attachment` enum |
| `src/Repwise.Core/Domain/Exercise.cs` | new fields; `ProgressionType` rule |
| `src/Repwise.Core/Domain/ExerciseFamily.cs` *(new)* | family record |
| `src/Repwise.Core/Domain/EquipmentInfo.cs` *(new)* | labels, name words, single-arm rule, UI order for equipment and attachments |
| `src/Repwise.Core/Domain/VariationName.cs` *(new)* | name generation |
| `src/Repwise.Core/Domain/SeedCatalog.cs` *(replaces `SeedExercises.cs`)* | seed families + variations |
| `src/Repwise.Core/Domain/LegacySeedTargets.cs` *(new)* | the 54 pre-family seed muscle lists, by ID, frozen |
| `src/Repwise.Core/Storage/IExerciseFamilyRepository.cs`, `ExerciseFamilyRepository.cs`, `FamilyValidationException.cs` *(new)* | family storage + validation |
| `src/Repwise.Core/Storage/ExerciseCatalog.cs` *(new)* | seeding + migration |
| `src/Repwise.Core/Storage/IRecordStore.cs`, `src/Repwise.Web/Services/IndexedDbRecordStore.cs`, `wwwroot/js/db.js`, test stores | families store |
| `src/Repwise.Core/Backup/BackupService.cs` | schema 4 |
| `src/Repwise.Core/Domain/ExerciseUsage.cs` *(new)* | "is this variation used anywhere" |
| `src/Repwise.Core/Logging/PickerGroups.cs` *(new)* | picker grouping and search |
| `src/Repwise.Web/Pages/FamilyEdit.razor` *(new)*, `ExerciseEdit.razor` (becomes redirect), `Settings.razor`, `Components/ExercisePicker.razor` | UI |

---

### Task 1: Domain types and naming

**Files:**
- Modify: `src/Repwise.Core/Domain/Muscle.cs`, `src/Repwise.Core/Domain/Exercise.cs`, `src/Repwise.Web/Services/DisplayNames.cs`
- Create: `src/Repwise.Core/Domain/ExerciseFamily.cs`, `src/Repwise.Core/Domain/EquipmentInfo.cs`, `src/Repwise.Core/Domain/VariationName.cs`
- Test: `tests/Repwise.Tests/Domain/ExerciseTests.cs`, `tests/Repwise.Tests/Domain/VariationNameTests.cs` *(new)*

**Interfaces:**
- Produces:
  - `enum Equipment { Barbell, Dumbbell, Machine, Cable, Bodyweight, Other, EzBar, MultiGripBar, TrapBar, SmithMachine, Kettlebell, ResistanceBand, AssistedMachine }`
  - `enum Attachment { Rope, StraightBar, EzBar, VBar, LatBar, Cuff, Other }`
  - `Exercise` gains `Guid? FamilyId`, `Attachment? Attachment`, `bool SingleArm` (init props).
  - `sealed record ExerciseFamily : Entity { required string Name; IReadOnlyList<MuscleTarget> Targets = []; bool IsCustom; }`
  - `static class EquipmentInfo`: `string Label(Equipment)`, `string? NameWord(Equipment)`, `bool AllowsSingleArm(Equipment)`, `IReadOnlyList<Equipment> UiOrder`, `string Label(Attachment?)` (null → "Handle / none"), `string? NameWord(Attachment?)`.
  - `static class VariationName`: `string For(string familyName, IReadOnlyList<MuscleTarget> familyTargets, Equipment equipment, Attachment? attachment, bool singleArm)`; `string UnilateralLabel(IReadOnlyList<MuscleTarget> familyTargets)` → "Single Arm" / "Single Leg".
  - `DisplayNames.Of(Equipment)` delegates to `EquipmentInfo.Label`.

- [ ] **Step 1: Write the failing tests**

`VariationNameTests` (Hammer Curl targets = Biceps 1.0, Forearms 0.5; Leg Press targets = Quads 1.0):

```csharp
[Theory]
[InlineData(Equipment.Dumbbell, null, false, "Dumbbell Hammer Curl")]
[InlineData(Equipment.Dumbbell, null, true, "Single Arm Dumbbell Hammer Curl")]
[InlineData(Equipment.Cable, Attachment.Rope, false, "Rope Cable Hammer Curl")]
[InlineData(Equipment.Cable, null, true, "Single Arm Cable Hammer Curl")]
[InlineData(Equipment.Cable, Attachment.Rope, true, "Single Arm Rope Cable Hammer Curl")]
[InlineData(Equipment.MultiGripBar, null, false, "Multi-Grip Bar Hammer Curl")]
[InlineData(Equipment.Cable, Attachment.Other, false, "Cable Hammer Curl")]
[InlineData(Equipment.Other, null, false, "Hammer Curl")]
public void For_HammerCurl(Equipment eq, Attachment? att, bool single, string expected)

[Fact] For_Bodyweight_LeavesEquipmentOut → ("Pull-Up", lats, Bodyweight) == "Pull-Up"
[Fact] For_AssistedMachine_SaysAssisted → "Assisted Pull-Up"
[Fact] For_LegFamily_SaysSingleLeg → ("Leg Press", quads, Machine, null, true) == "Single Leg Machine Leg Press"
[Fact] Labels: EquipmentInfo.Label(Equipment.EzBar) == "EZ Bar", Label(Attachment.VBar) == "V-Bar", Label((Attachment?)null) == "Handle / none"
[Fact] UiOrder_HasEveryEquipmentOnce, in the Global Constraints order
[Theory] AllowsSingleArm per the Global Constraints list (one InlineData per enum value)
```

`ExerciseTests` additions:

```csharp
[Fact] EquipmentNumbers_NeverChange: Assert.Equal(0,(int)Equipment.Barbell) … Assert.Equal(5,(int)Equipment.Other); Assert.Equal(12,(int)Equipment.AssistedMachine)
[InlineData(false, Equipment.AssistedMachine, ProgressionType.Assisted)]  // added to ProgressionType_FollowsFlags
```

- [ ] **Step 2: Run, verify they fail** — `dotnet test Repwise.slnx --filter "FullyQualifiedName~VariationName|FullyQualifiedName~ExerciseTests"` → compile errors / FAIL.

- [ ] **Step 3: Implement** the types above. `ProgressionType`: `LowerIsBetter || Equipment == AssistedMachine` → Assisted; Bodyweight → Bodyweight; else Weighted. In `VariationName.For`, "Single Leg" when `familyTargets.FirstOrDefault(t => t.Factor >= 1.0m)` is in `BodyPart.Legs`.

- [ ] **Step 4: Run all tests** — `dotnet test Repwise.slnx` → all pass.

- [ ] **Step 5: Commit** — `git commit -m "feat: equipment, attachments and variation names"`

---

### Task 2: Seed catalog

**Files:**
- Delete: `src/Repwise.Core/Domain/SeedExercises.cs`
- Create: `src/Repwise.Core/Domain/SeedCatalog.cs`, `src/Repwise.Core/Domain/LegacySeedTargets.cs`
- Modify: `src/Repwise.Core/Storage/ExerciseRepository.cs` (`EnsureSeededAsync` reads `SeedCatalog.Exercises`, temporary until Task 4)
- Test: `tests/Repwise.Tests/Domain/SeedExercisesTests.cs` → rename to `SeedCatalogTests.cs`; update seed names used across `tests/` (see Step 4)

**Interfaces:**
- Consumes: Task 1 types, `VariationName.For`.
- Produces:
  - `static class SeedCatalog { IReadOnlyList<ExerciseFamily> Families; IReadOnlyList<Exercise> Exercises; }`. Every exercise has `FamilyId`, `Targets` = its family's, `Name` from `VariationName.For`, `LowerIsBetter = Equipment == AssistedMachine`, `CreatedAt/UpdatedAt = UnixEpoch`. Order = the spec's table order (families, then variations within a family).
  - `static class LegacySeedTargets { IReadOnlyDictionary<Guid, IReadOnlyList<MuscleTarget>> ById; }`: the 54 current seed IDs → their current targets, copied verbatim from `SeedExercises.cs` **before deleting it**. Never edited afterwards.

- [ ] **Step 1: Write the failing tests** in `SeedCatalogTests`. Keep the existing invariant tests, retargeted to `SeedCatalog.Exercises` (unique IDs, unique names, a primary target per family, factors 0.5/1.0, every body part covered, IDs stable), plus:

```csharp
[Fact] Counts: Families.Count == 43, Exercises.Count == 123
[Fact] EveryLegacyId_IsStillASeed: LegacySeedTargets.ById.Keys ⊆ Exercises ids; ById.Count == 54
[Fact] FamilyIds_Unique_AndEveryExerciseHasAKnownFamily
[Fact] Variations_AreUniqueWithinFamily on (Equipment, Attachment, SingleArm)
[Fact] AttachmentOnlyOnCable; SingleArmOnlyWhereAllowed
[Fact] HammerCurl_HasTheOwnersSix: names of family "Hammer Curl" ==
       { "Dumbbell Hammer Curl", "Single Arm Dumbbell Hammer Curl", "Rope Cable Hammer Curl",
         "Single Arm Cable Hammer Curl", "Single Arm Rope Cable Hammer Curl", "Multi-Grip Bar Hammer Curl" }
[Theory] KeptIds_GetNewNames:
  ("0f1d0e0a-486f-4056-b130-7ccd1c75bfea","Barbell Bench Press"),
  ("a28b9249-37ae-4fdb-80f0-cc797d710507","Rope Cable Hammer Curl"),
  ("f7885957-4f32-468f-9191-66ca0ce99721","Cable Fly"),
  ("4caba955-c547-4d34-b61c-1cbc821937b2","Barbell Shoulder Press"),
  ("480aacee-9ab5-4acc-ab4f-31a202fb3f8a","Assisted Dip"),
  ("4a2903fe-5896-4245-ad36-36f2cf337b2b","Machine Hip Adduction"),
  ("473c2d32-4531-4138-ac32-cd52321d0a9b","Rope Cable Face Pull")
[Fact] AssistedVariations_AreAssistedMachine_AndLowerIsBetter (Assisted Dip, Assisted Pull-Up, Assisted Chin-Up)
[Fact] Row_HasUpperBackAndLatsPrimary
```

- [ ] **Step 2: Run, verify they fail.**

- [ ] **Step 3: Implement `SeedCatalog`** exactly per the spec's "Seed library" tables (family name, muscles, variations, which IDs are kept). Write it as one data list using small helpers, e.g. `Family("<guid>", "Hammer Curl", [T(Biceps,1), T(Forearms,0.5)], V("22929475-…", Equipment.Dumbbell), V("<new>", Equipment.Dumbbell, single: true), V("a28b9249-…", Equipment.Cable, Attachment.Rope), …)`. New family and variation IDs: fresh literal GUIDs (`uuidgen`), fixed forever; put the same "never change an id" header comment on the file. Hip Adduction's new variation is `Cuff` + Cable.

- [ ] **Step 4: Update seed names used by tests.** Rerun the whole suite; every failure caused by a renamed seed gets the new name. Known ones: `Bench Press→Barbell Bench Press`, `Squat→Barbell Squat`, `Incline Chest Press→Machine Incline Chest Press`, `Skull Crusher→Barbell Skull Crusher`, `Lat Pulldown→Cable Lat Pulldown`, `Face Pull→Rope Cable Face Pull` (Dip, Pull-Up, Dumbbell Fly and Cable Chest Press are unchanged). Also markup assertions that contain those names. Delete `ExerciseEditTests` cases only in Task 6, not here.

- [ ] **Step 5: Run all tests** → pass.

- [ ] **Step 6: Commit** — `git commit -m "feat: seed library as exercise families"`

---

### Task 3: Families store and repository

**Files:**
- Modify: `src/Repwise.Core/Storage/IRecordStore.cs`, `src/Repwise.Web/Services/IndexedDbRecordStore.cs`, `src/Repwise.Web/wwwroot/js/db.js`, `tests/Repwise.Tests/Support/InMemoryRecordStore.cs`, `tests/Repwise.Tests/Support/GatedRecordStore.cs`, all `ReplaceAllAsync` callers, `src/Repwise.Web/Program.cs`, `tests/Repwise.Tests/Web/AppTestContext.cs`
- Create: `src/Repwise.Core/Storage/IExerciseFamilyRepository.cs`, `ExerciseFamilyRepository.cs`, `FamilyValidationException.cs`
- Test: `tests/Repwise.Tests/Storage/ExerciseFamilyRepositoryTests.cs` *(new)*

**Interfaces:**
- Consumes: Task 1 types, `VariationName.For`, `EquipmentInfo.AllowsSingleArm`.
- Produces:
  - `StoreNames.Families = "families"`.
  - `IRecordStore.ReplaceAllAsync(exercises, workouts, sets, plans, routines, IReadOnlyList<ExerciseFamily> families)`; `db.js`: `DB_VERSION = 4` (comment `4: adds "families"`), `"families"` in `STORES`, `replaceAll(exercises, workouts, sets, plans, routines, families)`.
  - `sealed class FamilyValidationException(string message) : Exception(message)`.
  - `IExerciseFamilyRepository`:
    - `Task<IReadOnlyList<ExerciseFamily>> GetAllAsync()`: non-deleted, ordered by name (current culture, ignore case).
    - `Task<ExerciseFamily?> GetAsync(Guid id)`: null when missing or deleted.
    - `Task<IReadOnlyList<Exercise>> GetVariationsAsync(Guid familyId)`: non-deleted, archived included, ordered by name.
    - `Task<(ExerciseFamily Family, IReadOnlyList<Exercise> Variations)> SaveAsync(ExerciseFamily family, IReadOnlyList<Exercise> variations)`: validates, then stamps timestamps (as `ExerciseRepository.SaveAsync` does), writes the family with `PutAsync`, then every given variation with `PutManyAsync` after setting `FamilyId = family.Id`, `Targets = family.Targets`, `Name = VariationName.For(...)`, `LowerIsBetter = Equipment == AssistedMachine`. Variations not passed are untouched. A variation passed with `DeletedAt` set is written as is (soft delete) and skipped by validation.
  - Registered as a singleton in `Program.cs` and in `AppTestContext` (field `Families`).

Validation, in this order, each throwing `FamilyValidationException` with this exact text:
1. trimmed name empty → `Give the exercise a name.`
2. no target with factor 1.0 → `Pick at least one primary muscle.`
3. a muscle twice → `Each muscle can be listed only once.`
4. no non-deleted variation → `Add at least one variation.`
5. attachment without Cable → `Only cable variations can have an attachment.`
6. single arm where not allowed → `{Label(equipment)} can't be single arm.`
7. two non-deleted variations with the same (Equipment, Attachment, SingleArm), or the same generated name → `“{name}” is listed twice.`
8. another non-deleted family with the same name (case-insensitive) → `There is already an exercise called “{name}”.`
9. a generated name equal (case-insensitive) to a non-deleted exercise outside this family, archived included → `There is already an exercise called “{name}”.`

- [ ] **Step 1: Write the failing tests** in `ExerciseFamilyRepositoryTests` (over `InMemoryRecordStore`):

```csharp
SaveAsync_WritesFamilyAndNamedVariations: Hammer Curl + (Dumbbell), (Cable, Rope, single) →
    names "Dumbbell Hammer Curl", "Single Arm Rope Cable Hammer Curl"; both FamilyId == family.Id; Targets == family.Targets
SaveAsync_RenamingFamily_RenamesAllItsVariations
SaveAsync_ChangingMuscles_RewritesTargetsOnEveryVariation (pass all variations)
SaveAsync_AssistedMachine_SetsLowerIsBetter
SaveAsync_RenameColliding_WithOtherFamilysVariation_Throws_AndWritesNothing   // Review Focus 5: store unchanged after
SaveAsync_DuplicateCombo_Throws "“Dumbbell Hammer Curl” is listed twice."
SaveAsync_AttachmentOnBarbell_Throws; SaveAsync_SingleArmBarbell_Throws "Barbell can't be single arm."
SaveAsync_NoVariations_Throws; SaveAsync_DuplicateFamilyName_Throws
SaveAsync_SoftDeletedVariation_IsWritten_AndIgnoredByValidation
GetAllAsync_SkipsDeleted_OrdersByName
ReplaceAll_ReplacesFamilies (InMemoryRecordStore)
```

- [ ] **Step 2: Run, verify they fail.**
- [ ] **Step 3: Implement** the store changes and the repository.
- [ ] **Step 4: Run all tests** → pass.
- [ ] **Step 5: Commit** — `git commit -m "feat: families store and repository"`

---

### Task 4: Catalog seeding and migration

**Files:**
- Create: `src/Repwise.Core/Storage/ExerciseCatalog.cs`
- Modify: `src/Repwise.Core/Storage/ExerciseRepository.cs`, `IExerciseRepository.cs` (remove `EnsureSeededAsync`), `src/Repwise.Web/Program.cs`, `tests/Repwise.Tests/Web/AppTestContext.cs`, `tests/Repwise.Tests/Backup/BackupServiceTests.cs` (callers)
- Test: `tests/Repwise.Tests/Storage/ExerciseCatalogTests.cs` *(new)*; move the 3 `EnsureSeeded_*` tests from `ExerciseRepositoryTests` into it

**Interfaces:**
- Consumes: `SeedCatalog`, `LegacySeedTargets`, `StoreNames.Families`, `VariationName.For`.
- Produces: `sealed class ExerciseCatalog(IRecordStore store, TimeProvider time) { Task EnsureAsync(); }`, registered as a singleton; `Program.cs` calls it where `EnsureSeededAsync` was.

Algorithm (one pass, reads both stores once):
1. **Families.** For each `SeedCatalog.Families` entry not stored: its targets are the seed's, unless a stored exercise with a legacy ID of that family, `FamilyId == null`, has targets that differ (as a set) from `LegacySeedTargets.ById[id]`. In that case use the first such exercise's targets, by seed order. For each stored pre-family **custom** exercise: a custom family with **`Id = exercise.Id`** (deterministic, so a rerun never duplicates), `Name` = the exercise name, its targets, `IsCustom = true`. `PutManyAsync` all new families **before** any exercise write.
2. **Pre-family built-in exercises** (`FamilyId == null`, ID in `SeedCatalog.Exercises`): take FamilyId, Equipment, Attachment, SingleArm, LowerIsBetter from the seed entry; Name regenerated with the **stored** family's name; Targets = stored family's. Keep IsArchived, DeletedAt, CreatedAt.
3. **Pre-family custom exercises:** `FamilyId = exercise.Id`; `LowerIsBetter` true → `Equipment = AssistedMachine`; Attachment null; SingleArm false; **Name kept**. If the name equals (case-insensitive) any seed family or seed exercise name, append `" (custom)"` to the exercise name and the family name (decide this in step 1, so both get it).
4. Add `SeedCatalog.Exercises` whose ID isn't stored (CreatedAt/UpdatedAt = now), with targets from the stored family.
5. `PutManyAsync` the changed and added exercises. Nothing to do → no writes.

- [ ] **Step 1: Write the failing tests:**

```csharp
EnsureAsync_OnEmptyStore_AddsAllFamiliesAndExercises (43 / 123, every exercise has FamilyId)
EnsureAsync_SecondRun_WritesNothing (count PutMany calls via GatedRecordStore or compare UpdatedAt)
EnsureAsync_DoesNotOverwriteMigratedExercise (edited, archived seed stays edited/archived)
Migrates_OldBuiltIn_KeepsId_RenamesAndGroups: store legacy "Hammer Curl" (id 22929475…, old shape, FamilyId null, IsArchived true)
    → Name "Dumbbell Hammer Curl", FamilyId = Hammer Curl family id, IsArchived still true
Migrates_EditedSeedMuscles_BecomeFamilyMuscles      // Review Focus 1: legacy Bench Press stored with [Chest 1.0] only
    → family "Bench Press".Targets == [Chest 1.0] and Dumbbell Bench Press gets [Chest 1.0] too
Migrates_Custom_ToOwnFamily_KeepsName: custom "My Curl" (Dumbbell) → family Id == exercise Id, name "My Curl", exercise name "My Curl"
Migrates_CustomLowerIsBetter_ToAssistedMachine
Migrates_CustomNamedLikeSeed_GetsCustomSuffix       // Review Focus 2: custom "Cable Fly" → "Cable Fly (custom)" + family "Cable Fly (custom)"; seed Cable Fly still added
Migrates_HalfFinishedRun_Completes                  // Review Focus 3: store families from a first run, exercises still legacy → rerun: family count unchanged, all exercises migrated
Migrates_KeepsSetsPointingAtSameIds: a set on the legacy Bench Press id still resolves to an exercise after EnsureAsync
```

Build legacy records in a test helper `LegacyExercise(Guid id, string name, Equipment eq, MuscleTarget[] targets, bool lowerIsBetter = false, bool isCustom = false)` producing `Exercise` with `FamilyId = null`.

- [ ] **Step 2: Run, verify they fail.**
- [ ] **Step 3: Implement** `ExerciseCatalog.EnsureAsync` per the algorithm; remove `EnsureSeededAsync`; switch all callers.
- [ ] **Step 4: Run all tests** → pass.
- [ ] **Step 5: Commit** — `git commit -m "feat: exercise catalog seeding and family migration"`

---

### Task 5: Backup schema 4

**Files:**
- Modify: `src/Repwise.Core/Backup/BackupService.cs`
- Test: `tests/Repwise.Tests/Backup/BackupServiceTests.cs`

**Interfaces:**
- Consumes: `ExerciseCatalog`, `StoreNames.Families`, 6-argument `ReplaceAllAsync`.
- Produces: `SchemaVersion = 4`; `BackupFile` gains `IReadOnlyList<ExerciseFamily>? Families = null`; `ImportAsync` runs `new ExerciseCatalog(store, time).EnsureAsync()` after `ReplaceAllAsync` (for every version; it's a no-op on a schema-4 file). Version message: `This backup has version {n}; this app can restore versions 1 to 4.`; v4 without families → `This backup is incomplete: exercise families are missing.`

- [ ] **Step 1: Write the failing tests:**

```csharp
Export_IncludesFamilies_AndSchema4
RoundTrip_v4_RestoresFamiliesAndVariations
Import_v3File_MigratesIntoFamilies    // Review Focus 4: v3 JSON with legacy Bench Press + a set on it → after import every exercise has FamilyId, the set's ExerciseId exists, name "Barbell Bench Press"
Import_v4WithoutFamilies_Throws
Import_v5_ThrowsWithVersionMessage
```

- [ ] **Step 2: Run, verify they fail.** · **Step 3: Implement.** · **Step 4: Run all tests** → pass.
- [ ] **Step 5: Commit** — `git commit -m "feat: backup schema 4 with exercise families"`

---

### Task 6: Family create/edit screen and Settings list

**Files:**
- Create: `src/Repwise.Web/Pages/FamilyEdit.razor`, `src/Repwise.Core/Domain/ExerciseUsage.cs`
- Modify: `src/Repwise.Web/Pages/ExerciseEdit.razor` (redirect only), `src/Repwise.Web/Pages/Settings.razor`, `src/Repwise.Web/Components/ExercisePicker.razor` (link target only)
- Test: `tests/Repwise.Tests/Web/FamilyEditTests.cs` *(new; replaces `ExerciseEditTests.cs`)*, `tests/Repwise.Tests/Domain/ExerciseUsageTests.cs` *(new)*, `tests/Repwise.Tests/Web/SettingsTests.cs`

**Interfaces:**
- Consumes: `IExerciseFamilyRepository`, `FamilyValidationException`, `EquipmentInfo`, `VariationName`, `IWorkoutRepository.GetAllSetsAsync/GetAllAsync`, `IPlanRepository.GetAllAsync`.
- Produces:
  - `static class ExerciseUsage { bool IsUsed(Guid exerciseId, IEnumerable<WorkoutSet> sets, IEnumerable<Workout> workouts, IEnumerable<WorkoutPlan> plans); }`: true when a non-deleted set has that ExerciseId, or a non-deleted workout's `ExerciseIds` or a non-deleted plan's `ExerciseIds` contains it.
  - Routes `/settings/families/new`, `/settings/families/{Id:guid}`. `ExerciseEdit.razor` keeps its two routes and only redirects (`replace: true`): `new` → `settings/families/new`; `{id}` → `settings/families/{exercise.FamilyId}`, or shows "Exercise not found." when missing.

Screen (layout per the spec's sketch), test IDs:
- `fam-name`, `add-target`, `target-muscle`, `target-kind`, `remove-target` (same behavior as today's page).
- Adder: `var-equipment` (options in `EquipmentInfo.UiOrder`, labels from `Label`), `var-attachment` (rendered only when Cable; first option "Handle / none" = null), `var-single` (rendered only when `AllowsSingleArm`; its label is `VariationName.UnilateralLabel(current targets)`), `add-variation`. A duplicate combo shows `fam-error` `“{name}” is listed twice.` and isn't added.
- List: `variation-row` per non-deleted variation, showing its generated name live (recomputed from the current name and muscles). New unsaved rows: `remove-variation`. Existing rows: `archive-variation` (text "Archive"/"Unarchive", applied on Save), plus `remove-variation` only when `ExerciseUsage.IsUsed` is false (marks it deleted, applied on Save).
- `save-family`: builds the family + all variations and calls `SaveAsync`. `FamilyValidationException` → message in `fam-error`, stay on page. Success → navigate to `settings`.
- New families and their variations get `IsCustom = true`.

Settings: the Exercises section lists `GetAllAsync()` families as `family-row` links to `settings/families/{id}`, text `{name}` plus `DisplayNames.Count(activeVariations, "variation")`; "+ New exercise" → `settings/families/new`. The picker's "+ Add custom exercise" → `settings/families/new`.

- [ ] **Step 1: Write the failing tests:**

```csharp
// FamilyEditTests
New_HammerCurlWithSixVariations_SavesAllInOneGo → the owner's six names exist, all share one FamilyId, all IsCustom, navigates to settings
   (use name "Hammer Curl 2" to avoid the seed family)
AttachmentPicker_OnlyForCable; SingleArmBox_HiddenForBarbell; SingleArmBox_SaysSingleLeg_ForQuads
Rows_RenameLive_WhenNameChanges
DuplicateVariation_ShowsError_NotAdded
Save_WithoutPrimary_ShowsError_SavesNothing; Save_NameOfExistingFamily_ShowsError
Edit_SeedFamily_AddVariation_KeepsExistingIds
Edit_UsedVariation_HasArchiveButNoRemove; Edit_UnusedVariation_CanBeRemoved (soft-deleted after Save)
OldRoute_RedirectsToFamily: navigate settings/exercises/{Dumbbell Hammer Curl id} → settings/families/{Hammer Curl family id}
// ExerciseUsageTests: used by set / workout list / plan; deleted set doesn't count
// SettingsTests: lists families with variation count; existing exercise-row tests move to family-row
```

- [ ] **Step 2: Run, verify they fail.** · **Step 3: Implement.** Delete `ExerciseEditTests.cs` once its cases are covered here. · **Step 4: Run all tests** → pass.
- [ ] **Step 5: Commit** — `git commit -m "feat: create exercises with variations in one go"`

---

### Task 7: Picker grouped by family

**Files:**
- Create: `src/Repwise.Core/Logging/PickerGroups.cs`
- Modify: `src/Repwise.Web/Components/ExercisePicker.razor`
- Test: `tests/Repwise.Tests/Logging/PickerGroupsTests.cs` *(new)*, picker cases in `tests/Repwise.Tests/Web/PlanEditTests.cs`

**Interfaces:**
- Consumes: `IExerciseFamilyRepository.GetAllAsync`, `IExerciseRepository.GetAllAsync()` (already excludes archived).
- Produces:
  - `sealed record FamilyGroup(ExerciseFamily Family, IReadOnlyList<Exercise> Variations);`
  - `static class PickerGroups { IReadOnlyList<FamilyGroup> Build(IReadOnlyList<ExerciseFamily> families, IReadOnlyList<Exercise> exercises, string query); }`: families ordered by name, variations by name, families with no variations dropped. Empty/whitespace query → every family with its variations. Otherwise (trimmed, current culture, ignore case): family name contains query → all its variations; else only the variations whose name contains it; else dropped.

Picker markup:
- Search: per group a `picker-family-header` (text) and its variations as `picker-item`.
- Browse: Recent unchanged (full names). Then groups by the family's body part (`MuscleGroups.BodyPartOf` of the family's first primary muscle). A group with one variation → one `picker-item` with the variation's name. With more → a `picker-family` button (family name + count); tapping it toggles its `picker-item` rows.

- [ ] **Step 1: Write the failing tests:**

```csharp
// PickerGroupsTests (over SeedCatalog data)
Search_FamilyName_ShowsAllVariations: "hammer curl" → one group "Hammer Curl" with 6 variations
Search_VariationWord_ShowsOnlyMatches: "rope" → Hammer Curl group has only "Rope Cable Hammer Curl" and "Single Arm Rope Cable Hammer Curl"; Triceps Pushdown group has only "Rope Cable Triceps Pushdown"
Search_NoMatch_Empty
ArchivedVariations_Hidden_AndFamilyWithNoneLeft_Dropped (pass exercises without archived ones)
Browse_EmptyQuery_AllFamiliesWithVariations
// PlanEditTests (bUnit)
Picker_SearchHammerCurl_ShowsFamilyHeaderAndSixItems
Picker_Browse_TapFamily_ExpandsVariations_ThenPicks
Picker_SingleVariationFamily_PicksDirectly (e.g. "Push-Up")
```

- [ ] **Step 2: Run, verify they fail.** · **Step 3: Implement.** · **Step 4: Run all tests** — fix any existing picker tests that browse by clicking a now-collapsed item (expand its family first, or search).
- [ ] **Step 5: Commit** — `git commit -m "feat: exercise picker grouped by family"`

---

### Task 8: Run the app end to end

- [ ] **Step 1:** `dotnet test Repwise.slnx` → all pass.
- [ ] **Step 2:** Start the app over an IndexedDB from `main` (run `main` once and log a set on Bench Press, then switch branches). Check: the DB upgrades to version 4 without the "Repwise is updating" notice getting stuck; Bench Press history now shows as "Barbell Bench Press"; Settings lists families; creating "Hammer Curl 2" with six variations works; the plan picker search "hammer curl" shows the group; exporting a backup gives `"schemaVersion": 4` with families.
- [ ] **Step 3:** Commit any fixes — `git commit -m "fix: …"`
