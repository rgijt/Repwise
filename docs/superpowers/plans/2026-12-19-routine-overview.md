# Routine Overview Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One overview page per routine with History, Upcoming, Exercises and Muscles tabs.

**Architecture:** One pure calculation in Core (`RoutineOverview.Build`) produces everything the page shows, reusing `MuscleVolume`, `RoutineSchedule` and a best-set rule extracted from `ExerciseProgress`. The Blazor page `/routine/{id}` hosts four tab components; the current Upcoming page's content moves into one of them unchanged. No storage, schema or backup change.

**Tech Stack:** .NET 10, Blazor WebAssembly, Tailwind, xUnit, bUnit.

**Spec:** `docs/superpowers/specs/2026-12-19-routine-overview-design.md`

## Global Constraints

- No new stored data; no IndexedDB, `IRecordStore` or backup change.
- "In the routine" = not deleted and `Periods.LocalDate(StartedAt, tz)` inside the elapsed range `StartDate .. min(today, EndDate ?? today)`. Draft or not-yet-started: no range.
- Exactly one PR per exercise: the best working set within the range; ties go to the earliest set (workout `StartedAt`, then set `Order`). Never compare with sets outside the range. Do not build any `PrKind`-based "beats everything before" flag.
- PR marker in workouts, exercise pages and Progress tab keep their current all-time rules.
- Planned spread: one cycle of the current pattern, sum of exercise target factors (1.0 / 0.5); repeated plans count again; rest, deleted plans and missing exercises add nothing; archived plans and exercises count; day changes ignored; per body part, each exercise counts once with its largest factor there.
- Existing Upcoming behavior (14 days, skip / replace / undo, `?change=`) unchanged; all existing `data-testid`s on it stay.
- Ember theme: `accent-*` colors, `stone-*` greys, touch targets ≥ `min-h-11`.
- Commit after each task. Test command: `dotnet test tests/Repwise.Tests` (399 passing before this work).

## Review Focus

1. **Unknown or deleted routine id** at `/routine/{id}`: shows "Routine not found." and a link to Settings, no exception. Test in Task 4.
2. **Workout late in the evening on the end date** (local date inside, UTC date after): included. Test in Task 1.
3. **Draft with no days / no planned exercises:** Muscles tab renders with zero totals; share bars are 0 %, no division by zero. Test in Task 6.
4. **Sets of an exercise that no longer exists:** left out of Exercises and Muscles without exceptions. Test in Task 2.
5. **`?change=` on an ended routine:** lands on the Upcoming tab showing "This routine ended on …", no menu, no exception. Test in Task 4.

---

## File map

| File | Responsibility |
|---|---|
| `src/Repwise.Core/Metrics/BestSet.cs` (new) | The best-set ordering per progression type, shared with `ExerciseProgress`. |
| `src/Repwise.Core/Metrics/RoutineOverview.cs` (new) | Result records and `Build`: range, workouts, exercises with PR, planned spread, performed. |
| `src/Repwise.Web/Pages/RoutineOverviewPage.razor` (new) | Routes `/routine` and `/routine/{Id:guid}`, loads data, header, summary, tab row. |
| `src/Repwise.Web/Components/RoutineUpcomingList.razor` (new) | The current Upcoming content, for one routine. |
| `src/Repwise.Web/Components/RoutineHistoryTab.razor` (new) | History tab. |
| `src/Repwise.Web/Components/RoutineExercisesTab.razor` (new) | Exercises tab with PR filter. |
| `src/Repwise.Web/Components/RoutineMusclesTab.razor` (new) | Planned vs done per body part / muscle. |
| `src/Repwise.Web/Pages/RoutineUpcoming.razor` | Deleted (content moved). |
| `src/Repwise.Web/Pages/Settings.razor` | Routine rows link to the overview. |
| `src/Repwise.Web/Pages/RoutineEdit.razor` | `?from=overview`: back link and save return to the overview. |
| `tests/Repwise.Tests/Metrics/BestSetTests.cs`, `RoutineOverviewTests.cs` (new) | Core tests. |
| `tests/Repwise.Tests/Web/RoutineOverviewPageTests.cs` (new), `RoutineUpcomingTests.cs` (modified) | Page tests. |

---

### Task 1: Core — range and workouts

**Files:**
- Create: `src/Repwise.Core/Metrics/RoutineOverview.cs`
- Test: `tests/Repwise.Tests/Metrics/RoutineOverviewTests.cs`

**Interfaces:**
- Produces (all in namespace `Repwise.Core.Metrics`):

```csharp
public sealed record RoutineWorkout(Workout Workout, int WorkingSets, IReadOnlyList<string> ExerciseNames, RoutineDay? Day, bool IsOffPlan);
public sealed record RoutineSet(WorkoutSet Set, DateOnly Date, bool IsPr);
public sealed record RoutineExercise(Exercise Exercise, IReadOnlyList<RoutineSet> Sets)
{
    public RoutineSet Pr => Sets.Single(s => s.IsPr);
}
public sealed record PlannedSpread(IReadOnlyDictionary<Muscle, decimal> PerMuscle, IReadOnlyDictionary<BodyPart, decimal> PerBodyPart);
public sealed record RoutineOverviewReport(
    Period? Range,
    IReadOnlyList<RoutineWorkout> Workouts,
    IReadOnlyList<RoutineExercise> Exercises,
    MuscleReport? Performed,
    PlannedSpread Planned);

public static class RoutineOverview
{
    public static Period? ElapsedRange(Routine routine, DateOnly today);
    public static RoutineOverviewReport Build(Routine routine, IReadOnlyDictionary<Guid, WorkoutPlan> plans,
        IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets,
        IReadOnlyDictionary<Guid, Exercise> exercises, DateOnly today, TimeZoneInfo timeZone);
}
```

In this task `Exercises` is `[]`, `Performed` is `null` and `Planned` has all-zero dictionaries (every `Muscle` / `BodyPart` key present); Tasks 2–3 fill them.

- [ ] **Step 1: Write the failing tests** in `RoutineOverviewTests` (helpers like `MuscleVolumeTests`: `Amsterdam` time zone, `SeedExercises`, `Sets.W`/`Sets.S`; today = 2026-12-18; routine "PPL" Days `[chestA, legsA, null]` starting 2026-12-14):
  - `ElapsedRange_Draft_IsNull` (no StartDate), `ElapsedRange_StartsTomorrow_IsNull`, `ElapsedRange_Active_IsStartToToday` → `new Period(D(12,14), D(12,18))`, `ElapsedRange_Ended_IsStartToEnd` (End 12-16 → `(12-14, 12-16)`).
  - `Workouts_InsideRange_NewestFirst`: workouts on 12-13, 12-14, 12-16, 12-19(future-dated) → only 12-16, 12-14, in that order.
  - `Workouts_LateEveningOnEndDate_Included`: End 12-16; workout at `2026-12-16T23:30+01:00` (22:30 UTC) → included; workout at `2026-12-17T00:30+01:00` → excluded.
  - `Workouts_DeletedExcluded`, `Workouts_InProgressIncluded` (`EndedAt = null`).
  - `Workouts_CountWorkingSetsAndNamesInOrder`: 2 warmups + 3 working Bench, 2 Squat → `WorkingSets == 5`, `ExerciseNames == ["Bench Press", "Squat"]`.
  - `Workouts_DayAndOffPlan`: on 12-14 (Day 1, chestA) a chestA workout → `Day.DayNumber == 1`, `IsOffPlan == false`; a legsA workout same date → `IsOffPlan == true`; a no-plan workout on 12-15 (legsA day) → `true`; any workout on 12-16 (rest) → `true`; on a skipped date (add `RoutineDayChange(D(12,15), Skip)`) → `true`.

- [ ] **Step 2: Run** `dotnet test tests/Repwise.Tests --filter FullyQualifiedName~RoutineOverviewTests` — expected: build fails (`RoutineOverview` not defined).

- [ ] **Step 3: Implement** the records and `ElapsedRange` / `Build` in `RoutineOverview.cs`. `IsOffPlan` = `Day is null || Day.Kind != RoutineDayKind.Train || Day.PlanId != workout.PlanId`. Exercise names: distinct exercise ids of the workout's non-deleted sets by `Order`, only those present in `exercises` (as `History.razor` does).

- [ ] **Step 4: Run** the same filter — expected: PASS.

- [ ] **Step 5: Commit** — `git commit -m "feat: routine overview range and workouts in Core"`

---

### Task 2: Core — exercises with one PR each

**Files:**
- Create: `src/Repwise.Core/Metrics/BestSet.cs`
- Modify: `src/Repwise.Core/Metrics/ExerciseProgress.cs` (use `BestSet.Pick` in `Summarize`)
- Modify: `src/Repwise.Core/Metrics/RoutineOverview.cs`
- Test: `tests/Repwise.Tests/Metrics/BestSetTests.cs`, `RoutineOverviewTests.cs`

**Interfaces:**
- Produces: `public static class BestSet { public static WorkoutSet Pick(ProgressionType type, IReadOnlyList<WorkoutSet> workingSets); }` — non-empty input; the first set in input order wins ties.
  - Weighted: highest `SetScore.Calculate(WeightKg, Reps)`.
  - Assisted: lowest `WeightKg`, then most `Reps`.
  - Bodyweight: if any set has `WeightKg == 0`, the one with most reps among those; else highest `SetScore`.
- `RoutineOverview.Build` now fills `Exercises`.

- [ ] **Step 1: Write the failing tests.**
  - `BestSetTests`: `Weighted_HighestScore` (`[80×8, 100×3, 90×6]` → the one with highest `SetScore`; assert against `SetScore` computed in the test), `Weighted_Tie_FirstWins` (two identical `80×8` → first instance), `Assisted_LeastAssistanceThenReps` (`[30×10, 20×6, 20×8]` → `20×8`), `Bodyweight_PrefersUnloadedMaxReps` (`[0×12, 10×8, 0×15]` → `0×15`), `Bodyweight_AllLoaded_HighestScore`.
  - `RoutineOverviewTests`:
    - `Exercises_OnePrEach_BestWithinRange`: Bench `100×5` on 12-10 (before start), `80×8` on 12-14, `85×8` on 12-16 → one entry, sets newest first `[85×8 (IsPr), 80×8]`; the 12-10 set absent.
    - `Exercises_FirstTimeInRoutine_StillGetsPr`: single Squat set → `IsPr`.
    - `Exercises_Tie_EarliestKeepsPr`: `80×8` on 12-14 and on 12-16 → the 12-14 set `IsPr`.
    - `Exercises_WarmupsAndDeletedSetsExcluded`.
    - `Exercises_MissingExerciseIgnored`: set whose `ExerciseId` isn't in `exercises` → no entry, no exception.
    - `Exercises_OrderedByLastDone`: Squat last on 12-15, Bench last on 12-17 → `[Bench, Squat]`.
    - `Exercises_DatesAreLocal`: `RoutineSet.Date` uses `Periods.LocalDate` (late-evening case from Task 1).
  - Existing `ExerciseProgressTests` must keep passing (refactor guard).

- [ ] **Step 2: Run** `dotnet test tests/Repwise.Tests --filter "FullyQualifiedName~BestSetTests|FullyQualifiedName~RoutineOverviewTests"` — expected: build fails.

- [ ] **Step 3: Implement** `BestSet.Pick`; replace the best-set selection in `ExerciseProgress.Summarize` with it (keep its `PrimaryMetric` choice as is). In `Build`: working sets of in-routine workouts, ordered by workout `StartedAt` then `Order`, grouped by exercise; `Pick` over each group in that order marks the PR; then sort for display.

- [ ] **Step 4: Run** the full suite `dotnet test tests/Repwise.Tests` — expected: all pass.

- [ ] **Step 5: Commit** — `git commit -m "feat: routine exercises with best set as PR"`

---

### Task 3: Core — planned spread and performed sets

**Files:**
- Modify: `src/Repwise.Core/Metrics/RoutineOverview.cs`
- Test: `tests/Repwise.Tests/Metrics/RoutineOverviewTests.cs`

**Interfaces:**
- `Build` now fills `Planned` and `Performed` (`MuscleVolume.Compute(range, …)` when a range exists, else `null`).

- [ ] **Step 1: Write the failing tests.**
  - `Planned_CountsFactorsPerCycle`: plan "Chest A" = [Bench Press]; Days `[chestA, null]` → `PerMuscle[Chest] == 1`, `PerMuscle[Triceps] == 0.5`, `PerBodyPart[Chest] == 1`, `PerBodyPart[Arms] == 0.5`.
  - `Planned_RepeatedPlanCountsTwice`: Days `[chestA, chestA]` → `PerMuscle[Chest] == 2`.
  - `Planned_DeletedPlanAndMissingExerciseAddNothing`: a day whose plan id isn't in `plans`; a plan exercise id not in `exercises`.
  - `Planned_ArchivedPlanCounts`, `Planned_IgnoresDayChanges` (a Replace change to rest doesn't lower counts).
  - `Planned_BodyPartCountsExerciseOnceWithLargestFactor`: one exercise with two Legs targets (e.g. Squat) → `PerBodyPart[Legs] == 1`.
  - `Planned_DraftWithoutStart_StillComputed`; `Planned_NoDays_AllZero`.
  - `Performed_EqualsMuscleVolumeForRange`: compare `SetsPerMuscle` with `MuscleVolume.Compute(new Period(D(12,14), D(12,18)), …)`.
  - `Performed_NullWithoutRange`.

- [ ] **Step 2: Run** the `RoutineOverviewTests` filter — expected: new tests fail.

- [ ] **Step 3: Implement.** Per-body-part rule mirrors `MuscleVolume`'s ("largest factor of the exercise's targets in that part").

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — expected: all pass.

- [ ] **Step 5: Commit** — `git commit -m "feat: planned spread and performed sets for routines"`

---

### Task 4: Overview page shell and the Upcoming tab

**Files:**
- Create: `src/Repwise.Web/Pages/RoutineOverviewPage.razor`, `src/Repwise.Web/Components/RoutineUpcomingList.razor`
- Delete: `src/Repwise.Web/Pages/RoutineUpcoming.razor`
- Modify: `tests/Repwise.Tests/Web/RoutineUpcomingTests.cs` (render `RoutineOverviewPage` instead of `RoutineUpcoming`; otherwise unchanged)
- Test: `tests/Repwise.Tests/Web/RoutineOverviewPageTests.cs`

**Interfaces:**
- Consumes: `RoutineOverview.Build`, `RoutineOverviewReport`, `RoutineSchedule.Current/Status/Resolve`.
- Produces:
  - Page routes `/routine` and `/routine/{Id:guid}`; `[SupplyParameterFromQuery(Name = "tab")] string? Tab` with values `history`, `upcoming`, `exercises`, `muscles`; `[SupplyParameterFromQuery(Name = "change")] string? ChangeQuery`.
  - `RoutineUpcomingList` parameters: `[Parameter, EditorRequired] Routine Routine`, `[Parameter] IReadOnlyDictionary<Guid, WorkoutPlan> Plans`, `[Parameter] DateOnly Today`, `[Parameter] DateOnly? OpenMenuFor`, `[Parameter] EventCallback<Routine> OnChanged` (raised after skip / replace / undo with the saved routine).
  - The page keeps the loaded workouts / sets / exercises / plans and recomputes the report on `OnChanged`.

- [ ] **Step 1: Write the failing tests** in `RoutineOverviewPageTests` (use `AppTestContext`; navigate with `NavigationManager.NavigateTo` before `Render<RoutineOverviewPage>`, passing `Id` as a parameter where needed):
  - `Header_ShowsNameStatusAndEditLink`: active routine started 12-17 with 3 days → text "Active · Day 2 of 3"; `[data-testid=routine-edit]` href `settings/routines/{id}?from=overview`.
  - `Header_StatusTexts`: upcoming "Starts 20 Dec 2026", ended "Ended 16 Dec 2026", draft "Not scheduled" (en-GB `CultureScope`).
  - `Summary_CountsWorkoutsSetsExercises`: `[data-testid=routine-summary]` text "2 workouts · 5 sets · 2 exercises".
  - `DefaultTab_PerStatus`: active → upcoming; upcoming → upcoming; ended → history; draft → muscles. Assert via `[data-testid=tab-{name}][aria-current=page]`.
  - `TabQuery_SelectsTab`: `?tab=exercises` → exercises tab current.
  - `TabLinks_KeepRoutineId`: `[data-testid=tab-history]` href `routine/{id}?tab=history`.
  - `BareRoute_ShowsCurrentRoutine`; `BareRoute_NoRoutine_ShowsNoRoutine` (`[data-testid=no-routine]`, existing message).
  - `UnknownId_ShowsNotFound`: `[data-testid=routine-not-found]` "Routine not found." with link to `settings` (Review Focus 1). Same for a soft-deleted routine.
  - `Upcoming_EndedRoutine_ShowsEndedMessage` with `?change=2026-12-18` → `[data-testid=upcoming-ended]` "This routine ended on 16 Dec 2026.", no `[data-testid=day-menu]` (Review Focus 5).
  - `Upcoming_Draft_ShowsScheduleHint`: "Set a start date to schedule this routine."
  - `Upcoming_UsesRoutineFromRoute`: two upcoming routines; `/routine/{second}` shows the second's days and Skip works on it.
  - `RoutineUpcomingTests`: all existing tests pass against `RoutineOverviewPage` at `/routine` (default tab for the active routine is Upcoming; `?change=` forces Upcoming).

- [ ] **Step 2: Run** `dotnet test tests/Repwise.Tests --filter "FullyQualifiedName~RoutineOverviewPageTests|FullyQualifiedName~RoutineUpcomingTests"` — expected: build fails.

- [ ] **Step 3: Implement.** Move `RoutineUpcoming.razor`'s markup and logic into `RoutineUpcomingList` (it no longer loads or picks the routine; the page passes it). Page: load once per `Id`; tab row is four `<a>` links styled like the Muscles period picker (`grid grid-cols-4 … rounded-xl bg-stone-900 p-1`), the current one with `aria-current="page"`. `?change=` selects Upcoming and passes `OpenMenuFor` (only when that date is in the list and unchanged, as today). Leave the other three tab bodies as empty placeholders for Tasks 5–7. `PageTitle` "{routine name} · Repwise". Back link "‹ Workout" to `""` as today.

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — expected: all pass.

- [ ] **Step 5: Commit** — `git commit -m "feat: routine overview page with tabs; upcoming as a tab"`

---

### Task 5: History tab and Exercises tab

**Files:**
- Create: `src/Repwise.Web/Components/RoutineHistoryTab.razor`, `src/Repwise.Web/Components/RoutineExercisesTab.razor`
- Modify: `src/Repwise.Web/Pages/RoutineOverviewPage.razor`
- Test: `tests/Repwise.Tests/Web/RoutineOverviewPageTests.cs`

**Interfaces:**
- `RoutineHistoryTab`: `[Parameter] IReadOnlyList<RoutineWorkout> Workouts`, `[Parameter] IReadOnlyDictionary<Guid, WorkoutPlan> Plans`, `[Parameter] Routine Routine`, `[Parameter] DateOnly Today`.
- `RoutineExercisesTab`: `[Parameter] IReadOnlyList<RoutineExercise> Exercises`. Filter state is local (not in URL).

- [ ] **Step 1: Write the failing tests.**
  - `History_RowsLinkToWorkout`: `[data-testid=routine-workout]` href `history/{id}`, newest first; text contains date (`dddd d MMMM yyyy`), plan name, "3 sets".
  - `History_ShowsRoutineDayAndOffPlan`: on-plan row has `[data-testid=routine-day]` "Day 1 · Chest A" and no `[data-testid=off-plan]`; a swapped workout row has `[data-testid=off-plan]` "off plan"; a rest-day workout shows "Day 3 · Rest".
  - `History_InProgress_Marked` ("in progress").
  - `History_Empty`: "No workouts yet in this routine."; for an upcoming routine "Starts 20 Dec 2026."
  - `Exercises_ListsSetsNewestFirst_WithOnePrBadge`: `[data-testid=routine-exercise]` per exercise; header shows name and "3 sets"; `[data-testid=routine-set]` texts like "Wed 16 Dec · 85 kg × 8" (date `ddd d MMM`, weight via `SetFormat.Entry`); exactly one `[data-testid=pr-badge]` per exercise, on the best set.
  - `Exercises_PrsOnlyFilter`: click `[data-testid=filter-prs]` → one `routine-set` per exercise, each with the badge; click `[data-testid=filter-all]` → all again.
  - `Exercises_NameLinksToLog`: href `exercises/{exerciseId}/log`.
  - `Exercises_Empty`: "No exercises yet in this routine."

- [ ] **Step 2: Run** the `RoutineOverviewPageTests` filter — expected: new tests fail.

- [ ] **Step 3: Implement** both components and render them for `tab=history` / `tab=exercises`. Day label: `Day {n} · {plan name | "Rest" | "Skipped · {plan}" | "Plan removed"}` (same names as the Upcoming list). History row styling as in `History.razor`. PR badge: small accent pill "PR".

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — expected: all pass.

- [ ] **Step 5: Commit** — `git commit -m "feat: routine history and exercises tabs"`

---

### Task 6: Muscles tab

**Files:**
- Create: `src/Repwise.Web/Components/RoutineMusclesTab.razor`
- Modify: `src/Repwise.Web/Pages/RoutineOverviewPage.razor`
- Test: `tests/Repwise.Tests/Web/RoutineOverviewPageTests.cs`

**Interfaces:**
- `RoutineMusclesTab`: `[Parameter] PlannedSpread Planned`, `[Parameter] MuscleReport? Performed`.

- [ ] **Step 1: Write the failing tests.**
  - `Muscles_BodyPartCards_ShowPlannedAndDone`: routine with Chest A = [Bench Press] on Days `[chestA, null]`, started 12-14, 3 Bench sets on 12-14 → Chest card `[data-testid=planned]` "1 per cycle", `[data-testid=done]` "3 sets"; Arms card "0.5 per cycle", "1.5 sets".
  - `Muscles_Expand_ShowsMuscleRows`: clicking a body part shows `[data-testid=muscle-row]` with planned and done per muscle; "· {n}/wk" appears only when the range is longer than 7 days.
  - `Muscles_ShareBars`: `[data-testid=planned-bar]` widths are shares of the planned total (Chest 1 / total), `[data-testid=done-bar]` shares of the done total.
  - `Muscles_NotInRoutineWarning`: `[data-testid=not-planned]` lists body parts (and muscles of otherwise planned body parts) with zero planned, prefixed "Not in this routine:".
  - `Muscles_BeforeStart_DoneDashAndNoDoneBars`: upcoming routine → done "–", no `done-bar`.
  - `Muscles_EmptyDraft_ZeroTotals_NoCrash`: draft with no days → renders, all planned "0 per cycle", bars at `width:0%` (Review Focus 3).

- [ ] **Step 2: Run** the filter — expected: new tests fail.

- [ ] **Step 3: Implement.** Same card / expand structure and number format (`0.#`) as `Muscles.razor`; body parts with zero planned dimmed (`opacity-60`). Bar width = `total == 0 ? 0 : round(value / total * 100)`. Planned bar in `bg-accent-400`, done bar in `bg-stone-400`, with a small legend "Planned · Done". *(Colors: builder may adjust within the theme.)*

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — expected: all pass.

- [ ] **Step 5: Commit** — `git commit -m "feat: routine muscles tab with planned vs done"`

---

### Task 7: Entry points — Settings and routine edit page

**Files:**
- Modify: `src/Repwise.Web/Pages/Settings.razor` (routine row href), `src/Repwise.Web/Pages/RoutineEdit.razor`
- Test: `tests/Repwise.Tests/Web/SettingsTests.cs`, `RoutineEditTests.cs`

**Interfaces:**
- `RoutineEdit`: `[SupplyParameterFromQuery(Name = "from")] string? From`; `From == "overview"` and an existing routine → back link "‹ {routine name}" to `routine/{id}`; save navigates to `routine/{id}`; delete still to `settings`. Otherwise unchanged.

- [ ] **Step 1: Write the failing tests.**
  - `SettingsTests.RoutineRow_LinksToOverview`: `[data-testid=routine-row]` href `routine/{id}`.
  - `RoutineEditTests.FromOverview_BackLinkAndSaveReturnToOverview`: navigate to `settings/routines/{id}?from=overview`; back link href `routine/{id}`; after save `NavigationManager.Uri` ends with `routine/{id}`.
  - `RoutineEditTests.FromOverview_DeleteGoesToSettings`.
  - `RoutineEditTests.NewRoutine_SaveStillGoesToSettings` (existing behavior, keep or add).

- [ ] **Step 2: Run** `dotnet test tests/Repwise.Tests --filter "FullyQualifiedName~SettingsTests|FullyQualifiedName~RoutineEditTests"` — expected: new tests fail.

- [ ] **Step 3: Implement** the two changes.

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — expected: all pass. Then `dotnet build src/Repwise.Web` with no new warnings, and run the app (the `run` skill) to check `/routine` on a phone-width viewport: tabs, an active routine's four tabs, an ended routine, a draft.

- [ ] **Step 5: Commit** — `git commit -m "feat: open routine overview from Settings; edit returns to it"`
