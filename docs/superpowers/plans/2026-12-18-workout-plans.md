# Workout Plans Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Save named workout plans (ordered exercise lists), start a workout from one in one tap, let the workout deviate (swap, remove, add, any order) without touching the plan, and show afterwards what was actually done.

**Architecture:** A new `WorkoutPlan` entity in its own IndexedDB store, managed by `PlanRepository`. Starting from a plan copies its list into new `Workout` fields (`PlannedExerciseIds` fixed, `ExerciseIds` editable). A pure `WorkoutLayout` in Core decides card order, skipped exercises and "not in plan"; the Blazor `WorkoutEditor` renders it. Backup moves to schema version 2.

**Tech Stack:** .NET 10, Blazor WebAssembly PWA, Tailwind CSS v4, IndexedDB via `wwwroot/js/db.js`, xUnit + bUnit 2 + FakeTimeProvider.

**Spec:** `docs/superpowers/specs/2026-12-18-workout-plans-design.md` (extends `docs/superpowers/specs/2026-12-18-repwise-design.md`).

## Global Constraints

- All entities stay sync-ready: client `Guid` ids, `CreatedAt`/`UpdatedAt` stamped on every write, soft delete via `DeletedAt`, queries hide deleted records.
- Seed ids are fixed forever; new seeds only get added through the existing "missing seeds only" rule.
- A change during a workout never changes a plan. Plans change only in the plan editor.
- Existing workouts (no plan fields) and version 1 backups must keep working.
- Read-then-write operations on workouts are serialized by `WorkoutRepository._writeLock`.
- Weight is typed by hand; existing logging UI is unchanged.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Test command for every task: `dotnet test` from the repo root.

## Review Focus

1. **Stale workout overwrite:** `WorkoutDetail.Save` writes `_workout with { … }` from when the page opened; if an exercise was added in the editor since, the save would wipe `ExerciseIds`. Expected: date/notes save keeps the current exercise list. (Test in Task 5.)
2. **Database upgrade with existing data:** a phone with v1 IndexedDB data opens the new version. Expected: all workouts, sets and exercises are kept and the `plans` store exists. (Browser check in Task 8.)
3. **Swap to an exercise already in the workout:** expected no duplicate card; the swapped card is just removed. (Test in Task 3.)
4. **Double tap on a plan button:** expected exactly one workout started. (Test in Task 6.)
5. **Plan edited or deleted after a workout used it:** expected History still shows the old plan name, old skipped list and old order. (Test in Task 5.)

---

### Task 1: Domain — WorkoutPlan, workout plan fields, new seed exercises

**Files:**
- Create: `src/Repwise.Core/Domain/WorkoutPlan.cs`
- Modify: `src/Repwise.Core/Domain/Workout.cs`, `src/Repwise.Core/Domain/SeedExercises.cs`
- Test: `tests/Repwise.Tests/Domain/WorkoutPlanTests.cs`, `tests/Repwise.Tests/Domain/SeedExercisesTests.cs`

**Interfaces:**
- Produces: `sealed record WorkoutPlan : Entity { required string Name; IReadOnlyList<Guid> ExerciseIds = []; bool IsArchived }`.
- Produces on `Workout`: `Guid? PlanId`, `string? PlanName`, `IReadOnlyList<Guid> PlannedExerciseIds = []`, `IReadOnlyList<Guid> ExerciseIds = []`.

- [ ] **Step 1: Write the failing tests**
  - `WorkoutPlanTests.OldWorkoutJson_DeserializesWithEmptyPlanFields`: deserialize `{"id":"<guid>","startedAt":"2026-12-01T10:00:00+00:00"}` with `JsonSerializerDefaults.Web`; assert `PlanId` null, `PlanName` null, both lists empty (not null).
  - `WorkoutPlanTests.Workout_RoundTripsPlanFields`: serialize and deserialize a workout with all four fields set; assert equal values and list order.
  - `SeedExercisesTests.All_ContainsPlanExercises` (Theory over the table): each `(name, equipment, primary muscle)` exists exactly once: Incline Chest Press/Machine/Chest, Cable Chest Press/Cable/Chest, Shoulder Press Machine/Machine/FrontDelts, Bayesian Curl/Cable/Biceps, Cable Hammer Curl/Cable/Biceps, Cable Wrist Curl/Cable/Forearms, Barbell Upright Row/Barbell/SideDelts, Overhead Cable Triceps Extension/Cable/Triceps.

- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~WorkoutPlanTests|FullyQualifiedName~SeedExercisesTests"` — Expected: FAIL (compile error: `WorkoutPlan`/fields missing; missing seeds).

- [ ] **Step 3: Implement.** Add the record and the four `Workout` properties (lists default to `[]`). Append to `SeedExercises.All`, with these exact ids and the spec's targets:

  | Id | Name | Targets |
  |---|---|---|
  | 278ad333-a424-43c0-a3a1-4dd42153961e | Incline Chest Press | Chest 1.0, FrontDelts 0.5, Triceps 0.5 |
  | a12dea84-9ac6-4aa3-8b66-524d1084ebc4 | Cable Chest Press | Chest 1.0, Triceps 0.5, FrontDelts 0.5 |
  | 5889bb75-9fcd-4dc2-97f8-aaac1b5d9790 | Shoulder Press Machine | FrontDelts 1.0, Triceps 0.5, SideDelts 0.5 |
  | 5bf7efc1-e682-4a1b-8946-0fdae9035378 | Bayesian Curl | Biceps 1.0 |
  | a28b9249-37ae-4fdb-80f0-cc797d710507 | Cable Hammer Curl | Biceps 1.0, Forearms 0.5 |
  | 9c0ec12f-eb0b-4aac-b227-6ac9ff482c50 | Cable Wrist Curl | Forearms 1.0 |
  | da3187a6-b61c-48a5-ba3f-3bb72b21f1cd | Barbell Upright Row | SideDelts 1.0, Traps 0.5, FrontDelts 0.5 |
  | 7dc2a574-17ed-407d-b9d5-2b41641d30de | Overhead Cable Triceps Extension | Triceps 1.0 |

- [ ] **Step 4: Run** `dotnet test` — Expected: all pass (existing seed uniqueness tests included).

- [ ] **Step 5: Commit** `feat: workout plan entity, plan fields on workouts, new built-in exercises`.

### Task 2: Storage — plans store, PlanRepository, ReplaceAll with plans

**Files:**
- Create: `src/Repwise.Core/Storage/IPlanRepository.cs`, `src/Repwise.Core/Storage/PlanRepository.cs`
- Modify: `src/Repwise.Core/Storage/IRecordStore.cs` (StoreNames too), `src/Repwise.Web/Services/IndexedDbRecordStore.cs`, `src/Repwise.Web/wwwroot/js/db.js`, `src/Repwise.Web/Program.cs`, `tests/Repwise.Tests/Support/InMemoryRecordStore.cs`, `tests/Repwise.Tests/Support/GatedRecordStore.cs`, `tests/Repwise.Tests/Web/AppTestContext.cs`, `src/Repwise.Core/Backup/BackupService.cs` (only the call site, passing `[]` for plans until Task 4)
- Test: `tests/Repwise.Tests/Storage/PlanRepositoryTests.cs`

**Interfaces:**
- Produces: `StoreNames.Plans = "plans"`.
- Produces: `IRecordStore.ReplaceAllAsync(IReadOnlyList<Exercise> exercises, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets, IReadOnlyList<WorkoutPlan> plans)` — still one atomic operation.
- Produces `IPlanRepository`:
  - `Task<IReadOnlyList<WorkoutPlan>> GetAllAsync(bool includeArchived = false)` — not deleted, ordered by `CreatedAt` ascending.
  - `Task<WorkoutPlan?> GetAsync(Guid id)` — null when missing or deleted.
  - `Task<WorkoutPlan> SaveAsync(WorkoutPlan plan)` — trims `Name`; throws `ArgumentException` when the trimmed name is empty; removes duplicate ids keeping first occurrence; stamps.
  - `Task DeleteAsync(Guid id)` — soft delete.
- `AppTestContext` gets `protected readonly PlanRepository Plans` registered as `IPlanRepository`.

- [ ] **Step 1: Write the failing tests** in `PlanRepositoryTests` (InMemoryRecordStore + FakeTimeProvider):
  - `Save_TrimsName_AndKeepsOrder`: save `"  Chest day "` with ids [A, B, C] → `GetAsync` returns name `"Chest day"`, ids [A, B, C].
  - `Save_EmptyName_Throws`: `"  "` → `ArgumentException`, nothing stored.
  - `Save_RemovesDuplicateExercises`: [A, B, A] → [A, B].
  - `GetAll_HidesArchivedAndDeleted_InCreationOrder`: create P1, advance time, P2 (archived), P3, delete P3 → default returns [P1]; `includeArchived: true` returns [P1, P2].
  - `Save_ExistingPlan_KeepsCreatedAt`: CreatedAt unchanged, UpdatedAt advanced.

- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~PlanRepositoryTests` — Expected: FAIL (types missing).

- [ ] **Step 3: Implement.** `PlanRepository(IRecordStore store, TimeProvider time)` with the same `Stamp` rule as `WorkoutRepository`. Extend `ReplaceAllAsync` everywhere (in-memory, gated, IndexedDB; `BackupService.ImportAsync` passes `[]` for now). In `db.js`: `DB_VERSION = 2`, `STORES = ["exercises", "workouts", "sets", "plans"]`, `replaceAll(exercises, workouts, sets, plans)`; in `openDb` set `db.onversionchange = () => db.close()` on success so a newer tab is not blocked. Register `IPlanRepository` as singleton in `Program.cs`.

- [ ] **Step 4: Run** `dotnet test` — Expected: all pass.

- [ ] **Step 5: Commit** `feat: plans store and plan repository`.

### Task 3: Workout exercise list — start from plan, add/swap/remove, layout rules

**Files:**
- Create: `src/Repwise.Core/Logging/WorkoutLayout.cs`
- Modify: `src/Repwise.Core/Storage/IWorkoutRepository.cs`, `src/Repwise.Core/Storage/WorkoutRepository.cs`
- Test: `tests/Repwise.Tests/Storage/WorkoutRepositoryTests.cs`, `tests/Repwise.Tests/Storage/ConcurrencyTests.cs`, `tests/Repwise.Tests/Logging/WorkoutLayoutTests.cs`

**Interfaces:**
- Consumes: `WorkoutPlan`, `Workout` plan fields (Task 1).
- Produces on `IWorkoutRepository` (all under `_writeLock`, each re-reads the workout before writing, returns the saved workout):
  - `Task<Workout> StartAsync(WorkoutPlan? plan = null)` — with a plan: `PlanId`, `PlanName`, `PlannedExerciseIds` and `ExerciseIds` copied from it.
  - `Task<Workout> AddExerciseAsync(Guid workoutId, Guid exerciseId)` — appends; no-op if already listed.
  - `Task<Workout> SwapExerciseAsync(Guid workoutId, Guid fromId, Guid toId)` — replaces `fromId` in place; if `toId` is already listed, only removes `fromId`.
  - `Task<Workout> RemoveExerciseAsync(Guid workoutId, Guid exerciseId)`.
  - `Task<Workout> UpdateDetailsAsync(Guid workoutId, DateTimeOffset startedAt, string? notes)` — re-reads, keeps duration (`EndedAt - StartedAt`), sets notes (trimmed, empty → null). Used by Task 5.
- Produces `static class WorkoutLayout`:
  - `IReadOnlyList<Guid> CardOrder(Workout workout, IReadOnlyList<WorkoutSet> sets)` — sets are this workout's live sets. Active: `ExerciseIds` order, then exercises with sets not in that list by first set `Order`. Finished: exercises with sets by first set `Order`, then `ExerciseIds` entries with no sets that are not in `PlannedExerciseIds`.
  - `IReadOnlyList<Guid> Skipped(Workout workout, IReadOnlyList<WorkoutSet> sets)` — empty while active; finished: `PlannedExerciseIds` with no sets, in plan order.
  - `bool IsNotInPlan(Workout workout, Guid exerciseId)` — `PlanId is not null && !PlannedExerciseIds.Contains(exerciseId)`.

- [ ] **Step 1: Write the failing tests.**
  - Repository: `StartAsync_FromPlan_CopiesList` (plan [A, B] → workout `PlanName`, planned [A, B], list [A, B]); `EditingPlanAfterStart_DoesNotChangeWorkout`; `SwapExercise_ReplacesInPlace` ([A, B, C], swap B→D → [A, D, C], planned still [A, B, C]); `SwapExercise_ToExerciseAlreadyListed_RemovesOnly` ([A, B], swap A→B → [B]); `AddExercise_AppendsOnce`; `RemoveExercise_RemovesIt`; `UpdateDetails_KeepsExerciseList` (start, add A, `UpdateDetailsAsync` → list still [A], duration kept).
  - Concurrency (GatedRecordStore, as existing tests): `AddExercise_TwiceConcurrently_BothKept` (add A and B while the store is held → [A, B]).
  - Layout: `Active_UsesListOrder_ThenUnlistedLogged`; `Finished_UsesFirstSetOrder` (planned [A, B], sets logged B then A → [B, A]); `Finished_AppendsUnloggedAdditions_NotPlannedOnes`; `Skipped_FinishedOnly_InPlanOrder` (planned [A, B, C], sets on B → [A, C]; same workout active → []); `IsNotInPlan_OnlyForPlanWorkouts`.

- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~WorkoutRepositoryTests|FullyQualifiedName~ConcurrencyTests|FullyQualifiedName~WorkoutLayoutTests"` — Expected: FAIL (methods missing).

- [ ] **Step 3: Implement** the repository methods and `WorkoutLayout`.

- [ ] **Step 4: Run** `dotnet test` — Expected: all pass.

- [ ] **Step 5: Commit** `feat: workout exercise list with plan copy, swap, add, remove`.

### Task 4: Backup schema version 2

**Files:**
- Modify: `src/Repwise.Core/Backup/BackupService.cs`
- Test: `tests/Repwise.Tests/Backup/BackupServiceTests.cs`

**Interfaces:**
- Consumes: `StoreNames.Plans`, `ReplaceAllAsync(..., plans)` (Task 2).
- Produces: `SchemaVersion = 2`; export `{ schemaVersion, exportedAt, exercises, workouts, sets, plans }`; import accepts 1 (plans = `[]`) and 2 (plans required); other versions refused with `"This backup has version {n}; this app can restore versions 1 and 2."`.

- [ ] **Step 1: Write the failing tests:** `Export_IncludesPlans_AndVersion2`; `Import_Version2_RestoresPlans` (round trip incl. a soft-deleted plan); `Import_Version1_ClearsPlans` (existing plan gone, workouts restored); `Import_Version2_WithoutPlans_IsRefused`; `Import_Version3_IsRefused` (message contains "versions 1 and 2", data untouched). Update the existing version assertion to 2.

- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~BackupServiceTests` — Expected: FAIL.

- [ ] **Step 3: Implement** (add `IReadOnlyList<WorkoutPlan>? Plans` to `BackupFile`; plans are part of the id check).

- [ ] **Step 4: Run** `dotnet test` — Expected: all pass.

- [ ] **Step 5: Commit** `feat: backups include plans (schema version 2)`.

### Task 5: Workout editor — persisted cards, swap/remove, plan deviations afterwards

**Files:**
- Modify: `src/Repwise.Web/Components/WorkoutEditor.razor`, `src/Repwise.Web/Components/ExerciseCard.razor`, `src/Repwise.Web/Pages/WorkoutDetail.razor`, `src/Repwise.Web/Pages/History.razor`
- Test: `tests/Repwise.Tests/Web/WorkoutPageTests.cs`, `tests/Repwise.Tests/Web/HistoryTests.cs`

**Interfaces:**
- Consumes: `WorkoutLayout`, `AddExerciseAsync`, `SwapExerciseAsync`, `RemoveExerciseAsync`, `UpdateDetailsAsync` (Task 3).
- Produces on `ExerciseCard`: `[Parameter] EventCallback OnSwap`, `[Parameter] EventCallback OnRemove`, `[Parameter] bool NotInPlan`. Buttons `data-testid=swap-exercise` / `remove-exercise` render only when `Sets.Count == 0` and the callback has a delegate; badge `data-testid=not-in-plan` when `NotInPlan`.
- `WorkoutEditor`: card order from `WorkoutLayout.CardOrder`; picker in "add" or "swap" mode; `_added` removed (adds go through `AddExerciseAsync`); when the workout is finished and `Skipped` is not empty, renders `data-testid=skipped` with "Skipped: " + names joined by ", ".
- `WorkoutDetail`: shows `PlanName` (`data-testid=plan-name`) under the date when set; `Save` calls `UpdateDetailsAsync`.
- `History`: each row shows `PlanName` (`data-testid=history-plan`) when set.

- [ ] **Step 1: Write the failing tests** (bUnit; create plans/workouts through the repositories, then render):
  - `AddedExercise_SurvivesReload`: start, add Bench Press, dispose and render `WorkoutPage` again → a card for Bench Press.
  - `Swap_ReplacesUnloggedCard`: workout from plan [Incline Chest Press, Dumbbell Fly]; click `swap-exercise` on the first card, pick Incline Dumbbell Press → cards [Incline Dumbbell Press, Dumbbell Fly]; plan unchanged.
  - `LoggedCard_HasNoSwapOrRemove`.
  - `Remove_TakesCardAway`.
  - `FinishedPlanWorkout_ShowsDoneOrder_NotInPlan_AndSkipped` (WorkoutDetail): plan [Incline Chest Press, Dumbbell Fly, Cable Chest Press]; swap first to Incline Dumbbell Press; log Dumbbell Fly then Incline Dumbbell Press; finish → card order [Dumbbell Fly, Incline Dumbbell Press]; `not-in-plan` only on Incline Dumbbell Press; `skipped` text "Skipped: Incline Chest Press, Cable Chest Press"; `plan-name` "Chest day".
  - `RenamingPlanLater_KeepsWorkoutPlanName` (History row still shows the old name).
  - `SaveDetails_KeepsExerciseList` (WorkoutDetail of a finished workout: add an exercise via the editor, then click `save-workout` → the workout still lists it).

- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~WorkoutPageTests|FullyQualifiedName~HistoryTests"` — Expected: the new tests FAIL.

- [ ] **Step 3: Implement.**

- [ ] **Step 4: Run** `dotnet test` — Expected: all pass, including the existing workout page tests.

- [ ] **Step 5: Commit** `feat: workout cards follow the saved list; swap, remove and plan deviations`.

### Task 6: Start screen with plans

**Files:**
- Modify: `src/Repwise.Web/Pages/WorkoutPage.razor`
- Test: `tests/Repwise.Tests/Web/WorkoutPageTests.cs`

**Interfaces:**
- Consumes: `IPlanRepository.GetAllAsync()` (Task 2), `StartAsync(plan)` (Task 3).
- Produces: per active plan with ≥ 1 exercise a button `data-testid=start-plan` showing the name and "N exercises"; the empty-workout button keeps `data-testid=start-workout` (text "Empty workout" when plans are shown, "Start workout" otherwise); with no such plans, a line `data-testid=plans-hint` linking to `settings`. All starts go through the existing `Once` guard.

- [ ] **Step 1: Write the failing tests:** `StartScreen_ListsActivePlansWithExercises` (active, archived, empty plan → only the active non-empty one); `StartPlan_ShowsAllCardsInPlanOrder` (cards show the plan's names in order, each card's "last time" empty for never-done exercises); `StartPlan_DoubleTap_StartsOnce` (GatedRecordStore held, click twice, release → one workout); `NoPlans_ShowsHintAndStartWorkout`.

- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~WorkoutPageTests` — Expected: new tests FAIL.

- [ ] **Step 3: Implement.**

- [ ] **Step 4: Run** `dotnet test` — Expected: all pass.

- [ ] **Step 5: Commit** `feat: start a workout from a plan`.

### Task 7: Plans in Settings and the plan editor

**Files:**
- Create: `src/Repwise.Web/Pages/PlanEdit.razor` (routes `/settings/plans/new`, `/settings/plans/{Id:guid}`)
- Modify: `src/Repwise.Web/Pages/Settings.razor`
- Test: `tests/Repwise.Tests/Web/PlanEditTests.cs`, `tests/Repwise.Tests/Web/SettingsTests.cs`

**Interfaces:**
- Consumes: `IPlanRepository` (Task 2), `ExercisePicker` (`OnPicked`, `OnCancel`).
- Produces in Settings: a "Plans" section above "Exercises": `+ New plan` link to `settings/plans/new`, rows `data-testid=plan-row` (name, exercise count) linking to `settings/plans/{id}`, then a collapsed-by-default "Archived" group with the same rows.
- Produces on `PlanEdit`: `plan-name` input; rows `plan-exercise` with `move-up`, `move-down`, `remove-plan-exercise` (first row has no move-up, last no move-down); `add-plan-exercise` opens the picker (already-listed exercises are ignored); `save-plan` saves and navigates to `settings`, showing `plan-error` "Give the plan a name." when the name is empty; `archive-plan` toggles Archive/Restore (existing plans only, saves immediately); `delete-plan` needs two taps ("Tap again to delete this plan") then soft-deletes and navigates to `settings`. Edits are local until Save.

- [ ] **Step 1: Write the failing tests:** `NewPlan_SaveCreatesPlanInOrder` (name "Chest day", add Incline Chest Press then Dumbbell Fly, save → stored plan with that order); `MoveUpDown_Reorders`; `EmptyName_ShowsError_SavesNothing`; `Archive_HidesFromStartAndRestoreBringsBack` (via repository state); `Delete_NeedsTwoTaps`; `Settings_ListsPlansAndArchivedGroup`; `UnsavedEdits_DoNotChangePlan` (reorder, navigate away without saving → plan unchanged).

- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~PlanEditTests|FullyQualifiedName~SettingsTests"` — Expected: FAIL.

- [ ] **Step 3: Implement**, following `ExerciseEdit.razor`'s structure and styles.

- [ ] **Step 4: Run** `dotnet test` — Expected: all pass.

- [ ] **Step 5: Commit** `feat: create and edit workout plans in Settings`.

### Task 8: Browser check — upgrade with existing data and the full flow

**Files:** none in the repo (scripts in the session scratchpad).

- [ ] **Step 1:** Publish `main` (before this branch) and this branch to two folders, both with base `/Repwise/`. Serve the `main` build with the Pages-like server; in a persistent Playwright profile log one workout with a set.
- [ ] **Step 2:** Serve this branch's build on the same port; reload through the update banner. Expected: the old workout and set are in History; no console errors.
- [ ] **Step 3:** Create plan "Chest day" with three exercises, start it, swap the first, log sets on two cards in a different order, finish, open the workout in History. Expected: plan name, done order, "not in plan" mark and "Skipped:" line as in Task 5; then reload mid-workout earlier in the flow keeps unlogged cards.
- [ ] **Step 4:** Export a backup, check it has `"schemaVersion": 2` and the plan; import it back. Expected: plan and workout still present.
- [ ] **Step 5:** Record the results in the ledger; no commit unless a fix was needed (a fix follows TDD in the owning task's test file).
