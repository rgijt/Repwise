# Routine Muscles View: Exercises per Muscle — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The routine's Muscles view lists, per muscle, the exercises that train it (primary counted, secondary listed as "Also"), sortable by count / A–Z / Z–A and filterable by body part.

**Architecture:** A pure Core function builds one row per muscle from the routine's cycle; `RoutineOverviewReport` carries the rows; `RoutineMusclesTab` renders them with local sort and filter state. The old planned-vs-done view and `RoutineOverviewReport.Performed` are removed.

**Tech Stack:** .NET 10, Blazor WebAssembly, xUnit, bUnit.

**Spec:** `docs/superpowers/specs/2026-12-19-routine-muscle-exercises-design.md`

## Global Constraints

- Source: one cycle of the current pattern; training days whose plan exists (archived included); each plan exercise that exists (archived included); day changes ignored.
- Primary = target factor ≥ 1.0 (counted); secondary = factor < 1.0 (listed under "Also:", not counted).
- Every occurrence counts: Bench in Chest A and Chest B = 2; a plan on two cycle days = 2. Names listed once, A–Z, "×n" when n > 1.
- Sort: Most exercises (default; count desc, ties by display name A–Z), A–Z, Z–A by `DisplayNames.Of(muscle)`. Filter: All (default) or one `BodyPart`.
- Empty copy: "Add plan days to see which exercises train which muscles."
- Test command: `dotnet test tests/Repwise.Tests` (515 passing before).

## Review Focus

1. **Exercise with two primary muscles** (e.g. a custom exercise with Chest 1.0 and Triceps 1.0): counted for both. Test in Task 1.
2. **Same exercise as primary in one plan entry and listed again in another plan**: one name with ×2, not two names. Test in Task 1.
3. **Filter to a body part, then sort Z–A**: both apply together. Test in Task 2.
4. **Deleted plan on a cycle day / missing exercise id in a plan**: ignored, no exception. Test in Task 1.
5. **Exercise names with different case** ("cable fly" vs "Bench Press"): A–Z uses a culture-aware, case-insensitive comparison. Test in Task 1.

---

### Task 1: Core — rows per muscle

**Files:**
- Modify: `src/Repwise.Core/Metrics/RoutineOverview.cs`
- Test: `tests/Repwise.Tests/Metrics/RoutineOverviewTests.cs`

**Interfaces:**
- Produces (namespace `Repwise.Core.Metrics`):
  - `public sealed record ExerciseUse(Exercise Exercise, int Times);`
  - `public sealed record MuscleExercises(Muscle Muscle, BodyPart BodyPart, int Count, IReadOnlyList<ExerciseUse> Primary, IReadOnlyList<ExerciseUse> Secondary);` — `Count == Primary.Sum(u => u.Times)`.
  - `RoutineOverviewReport` gains `IReadOnlyList<MuscleExercises> MuscleExercises` (one per `Muscle`, enum order) as its last positional parameter.

- [ ] **Step 1: Write the failing tests** (`plans` built like the existing `Planned_*` tests; seed names: Bench Press, Incline Bench Press, Dip, Skull Crusher, Deadlift, Back Extension, Squat):
  - `MuscleExercises_OneRowPerMuscle_WithBodyPart`: 18 rows; Triceps row `BodyPart == Arms`.
  - `MuscleExercises_PrimaryCounted_SecondaryListed`: Chest A = [Bench Press, Dip], Days `[chestA]` → Chest Count 2, Primary names `["Bench Press", "Dip"]`; Triceps Count 0, Secondary names `["Bench Press", "Dip"]`.
  - `MuscleExercises_SameExerciseInTwoPlans_CountsTwice_ListedOnce`: Chest A and Chest B both contain Bench Press → Chest Count 2, Primary `[("Bench Press", 2)]`.
  - `MuscleExercises_PlanOnTwoDays_CountsTwice`: Days `[chestA, null, chestA]` → Chest Count 2 for one Bench Press.
  - `MuscleExercises_TwoPrimaryMuscles_CountForBoth` (Review Focus 1): custom `Exercise` with Chest 1.0 and Triceps 1.0 → both counts 1.
  - `MuscleExercises_DeletedPlanAndMissingExercise_Ignored` (Review Focus 4).
  - `MuscleExercises_NamesSortedCaseInsensitive` (Review Focus 5): custom exercises "cable fly" and "Bench Press" (Chest 1.0) → `["Bench Press", "cable fly"]`.
  - `MuscleExercises_IgnoresDayChanges_AndDraftStillComputed`.

- [ ] **Step 2: Run** `dotnet test tests/Repwise.Tests --filter "FullyQualifiedName~RoutineOverviewTests"` — expected: build fails (`MuscleExercises` missing).

- [ ] **Step 3: Implement** a private `MuscleExercisesOf(routine, plans, exercises)` next to `PlannedOf`, reusing the same "exercises of one cycle" enumeration (extract it into one private helper used by both). Name order: `StringComparer.CurrentCultureIgnoreCase`.

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — all pass. **Commit** — `feat: exercises per muscle for a routine in Core`

---

### Task 2: Muscles view with sort and filter

**Files:**
- Modify: `src/Repwise.Web/Components/RoutineMusclesTab.razor` (rewrite), `src/Repwise.Web/Pages/RoutineOverviewPage.razor`, `src/Repwise.Core/Metrics/RoutineOverview.cs` (remove `Performed`)
- Test: `tests/Repwise.Tests/Web/RoutineOverviewPageTests.cs` (replace all `Muscles_*` tests), `tests/Repwise.Tests/Metrics/RoutineOverviewTests.cs` (drop `Performed_*` tests)

**Interfaces:**
- `RoutineMusclesTab`: `[Parameter, EditorRequired] IReadOnlyList<MuscleExercises> Rows`. Test ids: `sort-count`, `sort-az`, `sort-za` (buttons, `aria-pressed`); `filter-all`, `filter-{bodypart lowercase}` (buttons, `aria-pressed`); `muscle-row` with `data-muscle="{Muscle}"`, inside it `muscle-name`, `muscle-count`, `primary-exercise` (links), `also` (text "Also: …"); `muscles-empty`.

- [ ] **Step 1: Write the failing tests** (routine: Chest A = [Bench Press, Incline Bench Press, Dip], Back A = [Deadlift, Back Extension], Arms A = [Skull Crusher]; Days `[chestA, backA, armsA, null]`):
  - `Muscles_DefaultSort_MostExercisesFirst`: first rows Chest (3), Lower back (2); a zero row (e.g. Calves) after all non-zero rows, with class `opacity-60`.
  - `Muscles_Row_ShowsExercisesAndAlso`: Triceps row: count "1", primary link "Skull Crusher" → `exercises/{id}/log`; `also` text "Also: Bench Press, Dip, Incline Bench Press".
  - `Muscles_TimesSuffix`: Chest A on two days → Chest primary text contains "Bench Press ×2".
  - `Muscles_SortAZ_And_ZA`: after `sort-az`, first `muscle-name` is "Abs"; after `sort-za`, first is the last name A–Z (compute from `DisplayNames`).
  - `Muscles_FilterBodyPart`: `filter-arms` → rows exactly Biceps, Triceps, Forearms (in current sort).
  - `Muscles_FilterThenSortZA` (Review Focus 3): `filter-arms`, `sort-za` → names `["Triceps", "Forearms", "Biceps"]`.
  - `Muscles_EmptyDraft_ShowsHint`: draft with no days → `muscles-empty` text as in Global Constraints.

- [ ] **Step 2: Run** the `RoutineOverviewPageTests` filter — expected: new tests fail.

- [ ] **Step 3: Implement.** Rewrite the tab: sort control styled like the Exercises filter (segmented, `grid-cols-3`); body-part chips in a wrapping row (`flex flex-wrap gap-1.5`, `min-h-10`, selected chip `bg-stone-700 text-white`); one card per muscle (`rounded-2xl bg-stone-900 p-4`): name left, count right (`tabular-nums`), primary exercise links joined by " · ", "Also: …" in `text-xs text-stone-500`. Page passes `_report!.MuscleExercises`. Remove `Performed` from the report and its two Core tests.

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — all pass; `dotnet build src/Repwise.Web` — no warnings. **Commit** — `feat: routine muscles view lists exercises per muscle with sort and filter`
