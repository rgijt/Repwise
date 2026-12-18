# Focus View Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The active workout shows one exercise at a time, swiped like other phone apps, with recent sets, a total timer, a plan progress bar and an exercise list.

**Architecture:** Pure rules (recent sets, elapsed format, swipe/landing/progress) live in `Repwise.Core/Logging` and are unit-tested. A new `FocusWorkout` component replaces `WorkoutEditor` on the active `WorkoutPage` only; `WorkoutDetail` keeps `WorkoutEditor`. Swipes come from Blazor `@ontouchstart`/`@ontouchend`, no JavaScript.

**Tech Stack:** .NET 10 Blazor WASM, Tailwind v4 (`src/Repwise.Web/Styles/app.css`), xUnit, bUnit 2, FakeTimeProvider.

**Spec:** `docs/superpowers/specs/2026-12-18-focus-view-design.md`

## Global Constraints

- Swipe: finger left (dx ≤ −50 px, |dx| > |dy|) → next; finger right (dx ≥ 50 px, |dx| > |dy|) → previous; clamped, no wrap.
- Recent sets: 3 most recent working sets (no warm-ups) from non-deleted workouts started before this one, newest first; line format `12 Dec · 80 kg × 8`.
- Timer: since `StartedAt`, `m:ss` under an hour, `h:mm:ss` from an hour, ticking each second via injected `TimeProvider`.
- Progress bar only when `Workout.PlanId` is set; done = `ExerciseIds` with ≥1 set, total = `ExerciseIds.Count`; text `done / total`.
- List button label: "Plan" with a plan, "Exercises" without.
- No comments that restate code (owner preference). Run tests with `dotnet test` from the repo root.

## Review Focus

1. Reloading mid-workout lands on the most recently logged exercise, not the first.
2. Removing the last exercise in the list lands on the new last one; removing the only one shows the empty state.
3. A mostly vertical drag (scrolling) never changes exercise.
4. The timer stops ticking after the page is left (component disposed) — no exceptions from a disposed renderer.
5. A set logged on an exercise that is not in `ExerciseIds` (edge from older data) still shows and does not break progress counting.

---

### Task 1: Core rules

**Files:**
- Create: `src/Repwise.Core/Logging/RecentSets.cs`, `src/Repwise.Core/Logging/WorkoutFocus.cs`
- Modify: `src/Repwise.Core/Logging/SetFormat.cs`
- Test: `tests/Repwise.Tests/Logging/RecentSetsTests.cs`, `tests/Repwise.Tests/Logging/WorkoutFocusTests.cs`, `tests/Repwise.Tests/Logging/SetFormatTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record RecentSet(DateTimeOffset Date, WorkoutSet Set);`
  - `RecentSets.For(Guid exerciseId, Workout current, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> allSets, int count = 3) -> IReadOnlyList<RecentSet>` (Date = that workout's `StartedAt`; order: workout `StartedAt` desc, then set `Order` desc; skips deleted sets/workouts, warm-ups, the current workout and workouts starting at/after it)
  - `SetFormat.Elapsed(TimeSpan) -> string` (negative → `0:00`)
  - `SetFormat.Recent(RecentSet) -> string` → `"12 Dec · 80 kg × 8"` (date `d MMM` in current culture, local time)
  - `WorkoutFocus.Swipe(int index, int count, double dx, double dy) -> int`
  - `WorkoutFocus.StartIndex(IReadOnlyList<Guid> order, IReadOnlyList<WorkoutSet> sets) -> int` (index of the exercise of the highest-`Order` set; 0 when none or not found)
  - `WorkoutFocus.Clamp(int index, int count) -> int` (0 when count is 0)
  - `WorkoutFocus.PlanProgress(Workout workout, IReadOnlyList<WorkoutSet> sets) -> (int Done, int Total)`

- [ ] **Step 1: Write failing tests**
  - `RecentSetsTests`: `ReturnsThreeNewestWorkingSets_AcrossWorkouts` (two earlier workouts, 2 sets each → 3 sets, newest workout's last set first); `LeavesOutWarmups_CurrentAndLaterWorkouts_AndDeleted`; `NeverDone_IsEmpty`.
  - `SetFormatTests`: `Elapsed` theory: `0s→"0:00"`, `65s→"1:05"`, `59m59s→"59:59"`, `1h→"1:00:00"`, `1h2m3s→"1:02:03"`, `-5s→"0:00"`; `Recent_FormatsDateAndSet` → `"12 Dec · 80 kg × 8"` (en-US culture scope, UTC-safe date at noon).
  - `WorkoutFocusTests`: `Swipe` theory: `(0,3,-60,5)→1`, `(1,3,60,5)→0`, `(0,3,60,0)→0`, `(2,3,-60,0)→2`, `(1,3,-40,0)→1`, `(1,3,-60,80)→1`; `StartIndex_IsLastLoggedExercise`, `StartIndex_NoSets_IsZero`; `Clamp` theory `(3,3)→2`, `(0,0)→0`, `(1,3)→1`; `PlanProgress_CountsListExercisesWithSets` (list of 3, sets on 1 plus a set on an exercise outside the list → `(1,3)`).
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~RecentSets|FullyQualifiedName~WorkoutFocus|FullyQualifiedName~SetFormat"` — Expected: build fails (types missing).
- [ ] **Step 3: Implement** the interfaces above.
- [ ] **Step 4: Run** the same filter — Expected: PASS.
- [ ] **Step 5: Commit** `feat: focus view rules (recent sets, elapsed, swipe)`.

### Task 2: Workout timer component

**Files:**
- Create: `src/Repwise.Web/Components/WorkoutTimer.razor`
- Test: `tests/Repwise.Tests/Web/WorkoutTimerTests.cs`

**Interfaces:**
- Consumes: `SetFormat.Elapsed`.
- Produces: `<WorkoutTimer StartedAt="..." />` rendering `<span data-testid="workout-timer">`; implements `IDisposable`, ticks with `Time.CreateTimer(..., TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1))` and `InvokeAsync(StateHasChanged)`.

- [ ] **Step 1: Tests** — `ShowsElapsedSinceStart` (StartedAt = now − 42 min 17 s → `"42:17"`); `Ticks` (`Time.Advance(65s)` → `WaitForAssertion` text `"1:05"` from start = now); `AfterDispose_DoesNotTick` (dispose components, advance time, no exception).
- [ ] **Step 2: Run** filter `WorkoutTimer` — Expected: build fails.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — Expected: PASS.
- [ ] **Step 5: Commit** `feat: workout timer`.

### Task 3: FocusWorkout on the active workout page

**Files:**
- Create: `src/Repwise.Web/Components/FocusWorkout.razor`
- Modify: `src/Repwise.Web/Components/ExerciseCard.razor` (new `[Parameter] IReadOnlyList<RecentSet>? Recent`: when not null, render `Recent` heading + one `data-testid="recent-set"` line per item via `SetFormat.Recent`, and hide the "last time" line), `src/Repwise.Web/Pages/WorkoutPage.razor` (active branch uses `<FocusWorkout WorkoutId=... OnChanged=... />`), `src/Repwise.Web/Styles/app.css` (two keyframes + `--animate-slide-from-right` / `--animate-slide-from-left`, ~150 ms)
- Test: `tests/Repwise.Tests/Web/FocusWorkoutTests.cs`; update `WorkoutPageTests.cs`, `PlanWorkoutTests.cs`, `StartScreenTests.cs`

**Interfaces:**
- Consumes: Task 1 and Task 2; existing `WorkoutLayout.CardOrder/IsNotInPlan`, `ExerciseProgress.Build`, repository add/swap/remove/set methods.
- Produces (test ids): `focus-stage` (touch target wrapping the current card), `focus-position` (`"3 of 7"`), `exercise-list-button`, `plan-progress` + `plan-progress-text`, `exercise-list` sheet with `list-item` buttons (`aria-current="true"` on current, `data-done="true"` when it has sets), `close-list`, `add-exercise` (in the sheet and in the empty state `focus-empty`).

Behaviour (spec "Where you land"): load sets `_index = WorkoutFocus.StartIndex` on first load only; after log/edit/delete keep the current exercise id; swap keeps index; remove → `Clamp(index, newCount)`; add → index of the added exercise, list closes; list item tap → that index, list closes. Touch start stores `Touches[0].ClientX/Y`; touch end uses `ChangedTouches[0]` and `WorkoutFocus.Swipe`; when the index changes, set the slide class by direction (no class on list jumps). `OnChanged` gets the set count as `WorkoutEditor` does.

- [ ] **Step 1: Tests (FocusWorkoutTests, rendering `WorkoutPage` with an active workout)**
  - `PlanWorkout_ShowsOnlyFirstExercise` (one `exercise-card`, Incline Chest Press, `focus-position` "1 of 3").
  - `SwipeLeft_ShowsNext_SwipeRight_GoesBack` (TouchStart x=300,y=100 → TouchEnd x=200,y=110).
  - `SwipeAtEnds_DoesNothing` (right on first, left on last).
  - `VerticalDrag_DoesNotChangeExercise`.
  - `ShowsThreeRecentSets_NewestFirst` (earlier finished workout via repository, 4 working sets + warm-up) and `NeverDone_ShowsNoRecentSets`.
  - `PlanWorkout_ShowsProgress` (`"0 / 3"`, log a set → `"1 / 3"`) and `EmptyWorkout_HasNoProgressBar_AndListSaysExercises`; plan workout button says "Plan".
  - `ListTap_JumpsToExercise`; `AddFromList_JumpsToAddedExercise`.
  - `Reload_LandsOnLastLoggedExercise` (log on 2nd exercise via repo, render page → 2nd shown).
  - `RemoveLast_ShowsNewLast`; `RemoveOnly_ShowsEmptyState`; `Swap_KeepsPosition`.
  - `ShowsWorkoutTimer`.
- [ ] **Step 2: Run** filter `FocusWorkout` — Expected: build fails.
- [ ] **Step 3: Implement** ExerciseCard `Recent`, `FocusWorkout`, page switch, CSS.
- [ ] **Step 4: Update existing tests** that assumed every card is on screen: add a `GoTo(cut, name)` helper (open list, tap item) and read the active order from `list-item` names; `WorkoutPageTests.AddExercise` opens the list when the visible screen has no `add-exercise`; `NewExercise_PrefillsFromLastSession` asserts on `recent-set` instead of "last time". `WorkoutDetail` tests stay unchanged.
- [ ] **Step 5: Run** `dotnet test` — Expected: all pass.
- [ ] **Step 6: Commit** `feat: one exercise at a time during a workout`.

### Task 4: Browser check

- [ ] Publish locally and drive with Playwright (Chromium at `~/.cache/ms-playwright/chromium-1243/chrome-linux64/chrome`, touch-enabled mobile viewport): start a plan, swipe next/back via dispatched touch events, log a set, check progress text, open list and jump, reload and land on the logged exercise, timer advances. Expected: all observed, no console errors. Scratch files in the session scratchpad, deleted afterwards.
