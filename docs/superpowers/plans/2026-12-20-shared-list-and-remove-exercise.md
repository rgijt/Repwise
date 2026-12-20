# Shared List and Remove Exercise Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One list component in the plan list's look with Removable/Reorderable switches, used by the plan, routine, variation and Settings lists; plus removing a whole exercise.

**Architecture:** A generic Blazor component `ItemList<TItem>` wraps the existing `DragReorder` helper. Lists pass a row template and switches. Removing an exercise is a repository operation (`IExerciseFamilyRepository.RemoveAsync`) that archives or deletes each variation by `ExerciseUsage`.

**Tech Stack:** .NET 10 Blazor WASM, Tailwind, xUnit + bUnit.

**Spec:** `docs/superpowers/specs/2026-12-20-shared-list-and-remove-exercise-design.md`

## Global Constraints

- Look (copied from today's plan list, `src/Repwise.Web/Pages/PlanEdit.razor`): container `select-none rounded-2xl bg-stone-900 px-1`; row `relative flex h-14 items-center gap-1 rounded-xl` (+ dragged-state classes as today); handle `data-testid="drag-handle"` ⠿ `size-11`; remove button ✕ `size-11 shrink-0 rounded-xl text-lg text-stone-500 active:bg-stone-800` with `aria-label="Remove"`.
- Existing test IDs stay: `plan-exercises`, `plan-exercise`, `remove-plan-exercise`, `routine-days`, `routine-day`, `day-remove`, `drag-handle`, `variation-row`, `remove-variation`, `plan-row`, `routine-row`, `family-row`, `archived-plans`.
- Switches per list: Plan exercises and Routine days = removable + reorderable; Variations = removable only; Settings plans/routines/exercises/removed exercises = neither.
- Copy: `Remove exercise`, then `Tap again to remove this exercise`; section summary `Removed exercises (N)`.
- Remove rule: a variation is "used" by `ExerciseUsage.IsUsed(id, sets, workouts, plans)` with plans loaded including archived. Used → `IsArchived = true`; not used → `DeletedAt = now`; family `DeletedAt = now` only when no variation was archived.
- Run `dotnet test Repwise.slnx` from the repo root; baseline 656 passing.

## Review Focus

1. **A list holding the same exercise twice** (a plan): removing the second copy removes that copy, not the first (test in Task 1).
2. **Removing a built-in exercise with no history, then restarting:** it stays gone, with no family or variation re-seeded (test in Task 3).
3. **Removing an exercise with history:** its logged set still resolves to the exercise by id, and the exercise is in Removed exercises (test in Task 3).
4. **Bringing a removed exercise back:** opening it from Removed exercises and adding a matching variation restores the archived id (test in Task 3).
5. **Drag on a list with reordering off:** no handle is rendered and pointer events do nothing (test in Task 1).

---

### Task 1: `ItemList<TItem>` + plan and routine lists

**Files:**
- Create: `src/Repwise.Web/Components/ItemList.razor`
- Modify: `src/Repwise.Web/Pages/PlanEdit.razor`, `src/Repwise.Web/Pages/RoutineEdit.razor`
- Test: `tests/Repwise.Tests/Web/ItemListTests.cs` *(new)*; existing `PlanEditTests`, `RoutineEditTests` must pass unchanged

**Interfaces:**
- Produces `ItemList<TItem>` (`@typeparam TItem`), parameters:
  - `IList<TItem> Items` (required; reordering and default removal mutate it)
  - `RenderFragment<ItemListRow<TItem>> ChildContent` (row content between handle and ✕)
  - `bool Removable`, `bool Reorderable`
  - `EventCallback<int> OnRemove` (index into `Items`; when not set, `Items.RemoveAt(index)`)
  - `EventCallback OnChanged` (after a remove or a reorder that changed the order)
  - `Func<TItem, string> Label` (for `aria-label`s: `Drag {label} to reorder`)
  - `string? ListTestId`, `string? RowTestId`, `string RemoveTestId = "remove-item"`
  - `Func<TItem, object>? Key` (optional `@key`)
- `public sealed record ItemListRow<TItem>(TItem Item, int Index, int Position);` where `Position` is the 1-based display position during a drag (today's `i + 1`).

- [ ] **Step 1: Failing tests** in `ItemListTests` (render the component directly with a `List<string>`):
  - `Neither_RendersNoHandleNoRemove`
  - `Removable_ShowsRemove_RemovesThatIndex` (items `["a","b","a"]`, ✕ on row 3 → `["a","b"]`)
  - `Removable_WithOnRemove_CallsItInsteadOfRemoving`
  - `Reorderable_DragRow0DownOneRow_Reorders` (pointer down ClientY 100 on row 0's handle, move to 160, up → `["b","a","c"]`; `OnChanged` fired once)
  - `NotReorderable_NoHandle_PointerEventsDoNothing`
  - `UsesGivenTestIds`
- [ ] **Step 2: Run** `dotnet test Repwise.slnx --filter FullyQualifiedName~ItemListTests` → FAIL.
- [ ] **Step 3: Implement** the component (move the markup and `DragReorder` wiring from PlanEdit into it), then switch PlanEdit's exercise list and RoutineEdit's day list to it with their existing test IDs and row content (number / "Day N", name, routine's "fix" badge).
- [ ] **Step 4: Run all tests** → pass with no change to existing PlanEdit/RoutineEdit tests.
- [ ] **Step 5: Commit** — `feat: shared list component for plans and routines`

### Task 2: Variations and Settings lists

**Files:**
- Modify: `src/Repwise.Web/Pages/FamilyEdit.razor` (variation list), `src/Repwise.Web/Pages/Settings.razor` (plans incl. archived, routines, exercises)
- Test: `tests/Repwise.Tests/Web/FamilyEditTests.cs`, `tests/Repwise.Tests/Web/SettingsTests.cs`

**Interfaces:** Consumes Task 1's `ItemList<TItem>`. Variations: `Items` = the visible (not removed) rows, `Removable`, `OnRemove` maps the index to that row and calls the existing `Remove(row)`. Settings rows keep their link (`<a>` filling the row) and their right-hand text (exercise count, routine status, custom badge + variation count).

- [ ] **Step 1: Failing tests:** `FamilyEdit_VariationRows_HaveRemoveButNoHandle`; `Settings_Lists_HaveNoHandleNoRemove` (plans, routines, families); `Settings_Lists_UseSharedLook` (each list's container has `rounded-2xl bg-stone-900` and rows have `h-14`).
- [ ] **Step 2: Run, verify they fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all tests** → pass; existing FamilyEdit and Settings tests unchanged.
- [ ] **Step 5: Commit** — `feat: variations and settings use the shared list`

### Task 3: Remove exercise

**Files:**
- Modify: `src/Repwise.Core/Storage/IExerciseFamilyRepository.cs`, `ExerciseFamilyRepository.cs`, `src/Repwise.Web/Pages/FamilyEdit.razor`, `src/Repwise.Web/Pages/Settings.razor`
- Test: `tests/Repwise.Tests/Storage/ExerciseFamilyRepositoryTests.cs`, `tests/Repwise.Tests/Storage/ExerciseCatalogTests.cs`, `tests/Repwise.Tests/Web/FamilyEditTests.cs`, `tests/Repwise.Tests/Web/SettingsTests.cs`

**Interfaces:**
- `Task RemoveAsync(Guid familyId)` on `IExerciseFamilyRepository`: reads sets, workouts and plans from the store (`StoreNames.Sets/Workouts/Plans`, plans including archived), applies the Global Constraints' remove rule to every non-deleted variation, writes the exercises, then the family when it is deleted. Takes the repository's write lock.
- FamilyEdit: button `data-testid="remove-family"` below Save, shown when `_family is not null` and it has a non-removed row; first tap sets confirm state (text changes), second tap calls `RemoveAsync` then navigates to `settings`.
- Settings: main Exercises list = families with ≥1 active variation; `<details data-testid="removed-families">` with summary `Removed exercises (N)` holding families whose non-deleted variations are all archived, as `family-row` links, using `ItemList` (neither switch).

- [ ] **Step 1: Failing tests:**
  - Repo: `RemoveAsync_UnusedVariations_DeletesThemAndTheFamily`; `RemoveAsync_UsedVariation_ArchivesIt_KeepsFamily` (set on Dumbbell Hammer Curl → it is archived, the others deleted, family not deleted); `RemoveAsync_PlanInArchivedPlan_CountsAsUsed`.
  - Catalog: `EnsureAsync_AfterRemovingSeedFamily_DoesNotReseed` (Review Focus 2: remove "Russian Twist" family, run EnsureAsync, family and its 3 variations still deleted, nothing written).
  - FamilyEdit: `RemoveFamily_NeedsTwoTaps_ThenReturnsToSettings`; `RemoveFamily_HiddenForNewExercise`.
  - Settings: `RemovedFamilies_ShownInRemovedSection_NotInMainList` (Review Focus 3: also assert the logged set's exercise still resolves by id); `RemovedFamily_AddMatchingVariation_ComesBack` (Review Focus 4: open from section, add Dumbbell → same id unarchived, family back in main list).
- [ ] **Step 2: Run, verify they fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all tests** → pass.
- [ ] **Step 5: Commit** — `feat: remove whole exercises`
