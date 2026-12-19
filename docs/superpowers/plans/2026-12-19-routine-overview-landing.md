# Routine Overview Landing Page Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make a routine open on an overview (next 5 days, workouts and PR counts, anatomical body figure, links), and switch routine PRs to "beat your best from before the routine".

**Architecture:** The PR rule changes inside `RoutineOverview.Build` (Core). The body figure is MIT artwork copied once into a C# data file and drawn by a Blazor component; region values and colors come from a small pure class next to it. `RoutineOverviewPage` gains an Overview view that is the default; detail views keep the tab row.

**Tech Stack:** .NET 10, Blazor WebAssembly, Tailwind, xUnit, bUnit.

**Spec:** `docs/superpowers/specs/2026-12-19-routine-overview-landing-design.md` (extends `2026-12-19-routine-overview-design.md`).

## Global Constraints

- Work continues on branch `feature/routine-overview` (not merged yet).
- PR rule: per exercise, PR only when `BestSet.Pick(type, [earlierBest, routineBest])` returns the routine best; earlier = working sets of non-deleted workouts with local date before `StartDate`; no earlier best → no PR; at most one PR per exercise.
- All-time PR logic elsewhere (`PersonalRecords`, `ExerciseProgress`, workout markers) unchanged.
- Figure: male front/back from react-native-body-highlighter 3.2.0 (MIT, © 2022 ELABBASSI Hicham); MIT notice at the top of the copied data file; Settings credit "Body figure: react-native-body-highlighter by ELABBASSI Hicham (MIT License)". No package code runs or ships.
- Figure colors: unmapped regions `#292524`; mapped value 0 `#3a3533`; share of max ≤25 % `accent-200` `#ffd4b3`, ≤50 % `accent-300` `#ffb07a`, ≤75 % `accent-400` `#ff8a3d`, else `accent-500` `#f2711f`; outline stroke `#57534e`, width 2, non-scaling; each SVG 120 px wide, 14 px gap.
- `?change=` still opens Upcoming with that day's menu; `from=settings` is kept on every routine link.
- Test command: `dotnet test tests/Repwise.Tests` (477 passing before).

## Review Focus

1. **An exercise whose only earlier sets are warmups or deleted:** no earlier best → no PR, no exception. Test in Task 1.
2. **Earlier set on the start date itself late in the evening (local) vs. just before midnight the day before:** only the day before counts as earlier. Test in Task 1.
3. **Routine whose only planned muscles map to no artwork region (e.g. side delts only):** figure still shows the deltoids colored; no "all zero" message. Test in Task 2.
4. **Bare `/routine` with `?tab=` links:** links carry the resolved routine id. Test in Task 3.
5. **Next 5 days near the end date:** fewer than 5 tiles, no exception; routine starting in the future shows its first 5 days. Test in Task 3.

---

### Task 1: New PR rule in Core and the Exercises tab

**Files:**
- Modify: `src/Repwise.Core/Metrics/RoutineOverview.cs`, `src/Repwise.Web/Components/RoutineExercisesTab.razor`, `src/Repwise.Web/Pages/RoutineOverviewPage.razor` (pass `PrsOnly`)
- Test: `tests/Repwise.Tests/Metrics/RoutineOverviewTests.cs`, `tests/Repwise.Tests/Web/RoutineOverviewPageTests.cs`

**Interfaces:**
- Produces: `RoutineExercise.Pr` becomes `public RoutineSet? Pr => Sets.SingleOrDefault(s => s.IsPr);`. `RoutineOverviewReport` gains nothing; the PR count is `Exercises.Count(e => e.Pr is not null)`.
- `RoutineExercisesTab`: new `[Parameter] public bool PrsOnly { get; set; }` (initial filter); page passes `PrsOnly` from query `prs=1`.

- [ ] **Step 1: Write the failing tests.** In `RoutineOverviewTests` (routine starts 12-14), replace the old PR tests' expectations and add:
  - `Pr_RoutineBestBeatsEarlierBest`: 80×8 on 12-01; 80×10 on 12-15 and 80×12 on 12-16 → only the 80×12 set `IsPr`; `Pr` is that set.
  - `Pr_EqualOrWorse_NoPr`: 80×8 on 12-01; 80×8 and 75×8 in range → `Pr` null, no `IsPr`.
  - `Pr_FirstTimeInRoutine_NoPr`: Squat only in range → `Pr` null (replaces `Exercises_FirstTimeInRoutine_StillGetsPr`).
  - `Pr_EarlierOnlyWarmupsOrDeleted_NoPr` (Review Focus 1).
  - `Pr_EarlierMeansBeforeStartDateLocal`: earlier set `2026-12-13T23:30+01:00` (80×8) counts as earlier; a set at `2026-12-14T00:30+01:00` (80×8) is in range; in-range 80×9 → PR. And a variant where the only "earlier" set is at `12-14T00:30+01:00` → no PR (Review Focus 2).
  - `Pr_Assisted_LessAssistanceBeatsEarlier`: earlier 30×8, in range 20×8 → PR.
  - `Pr_Bodyweight_UnloadedEarlier_LoadedCannotBeat`: earlier `BW × 15` (0 kg), in range `+10 kg × 10` → no PR (the spec's noted nuance). Use a seed bodyweight exercise, e.g. "Pull-Up" — check `SeedExercises` for an `Equipment.Bodyweight` name.
  - Keep and adjust: `Exercises_OnePrEach_BestWithinRange` → rename `Exercises_ListsAllSetsNewestFirst` (no PR assertion), tie test → `Pr_Tie_EarliestRoutineSetIsCandidate` (earlier 70×8; in-range 80×8 on 12-14 and 12-16 → the 12-14 set is the PR).
  - Page: `Exercises_ListsSetsNewestFirst_WithOnePrBadge` gets an earlier 12-10 Bench 80×8 so the 85×8 set is a PR; new `Exercises_NoEarlierBest_NoBadge`; `Exercises_PrsOnlyFilter` shows only exercises that have a PR; `Exercises_PrsOnly_Empty` → "No PRs yet in this routine." (`[data-testid=exercises-empty]`); `Exercises_PrsQuery_PreselectsFilter` (`?tab=exercises&prs=1` → `filter-prs` has `aria-pressed=true`).

- [ ] **Step 2: Run** `dotnet test tests/Repwise.Tests --filter "FullyQualifiedName~RoutineOverview"` — expected: the new and changed tests fail.

- [ ] **Step 3: Implement.** In `ExercisesOf`, take all non-deleted workouts (not only in-range) plus the range start; earlier best = `BestSet.Pick` over that exercise's working sets with local date `< Range.Start` (only exercises present in `exercises`). Tab: badge on `IsPr`; PRs only lists `Exercises.Where(e => e.Pr is not null)` with just `Pr`; empty text as above. Page: `[SupplyParameterFromQuery(Name = "prs")] string? PrsQuery`, `PrsOnly="@(PrsQuery == "1")"`.

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — expected: all pass.

- [ ] **Step 5: Commit** — `feat: routine PRs beat your best from before the routine`

---

### Task 2: Body figure data, mapping and component

**Files:**
- Create: `src/Repwise.Web/Components/BodyFigureArtwork.cs` (generated data + MIT notice), `src/Repwise.Web/Components/BodyMap.cs`, `src/Repwise.Web/Components/BodyFigure.razor`
- Test: `tests/Repwise.Tests/Web/BodyFigureTests.cs`

**Interfaces:**
- `BodyFigureArtwork` (static): `public sealed record Region(string Slug, IReadOnlyList<string> Paths);` `public static IReadOnlyList<Region> Front`, `Back`; `public const string FrontOutline`, `BackOutline`; `public const string FrontViewBox = "0 0 724 1448"`, `BackViewBox = "724 0 724 1448"`.
- `BodyMap` (static):
  - `public static IReadOnlyList<Muscle> MusclesOf(string side, string slug)` — the spec's table (`side` is `"front"` / `"back"`); empty for unmapped slugs.
  - `public static decimal? Value(string side, string slug, PlannedSpread planned)` — sum of `planned.PerMuscle` over `MusclesOf`; `null` for unmapped.
  - `public static string Fill(decimal? value, decimal max)` — the Global Constraints colors (`null` → `#292524`; `0` or `max == 0` → `#3a3533`).
  - `public static decimal Max(PlannedSpread planned)` — largest region value over both sides.
- `BodyFigure.razor`: `[Parameter, EditorRequired] PlannedSpread Planned`. Renders `<div role="img" aria-label="Planned per cycle: …">` with two `<svg>`s (`data-side="front|back"`, `width:120px`), one `<path data-slug=… fill=…>` per artwork path, the outline path last, the legend, and `[data-testid=figure-empty]` "Add plan days to see which muscles this routine trains." when `Max == 0`. Label order: mapped regions by value, descending, value > 0, names "Chest", "Shoulders", "Traps", "Lats and upper back", "Lower back", "Biceps", "Triceps", "Forearms", "Abs", "Obliques", "Quads", "Hamstrings", "Glutes", "Calves", "Adductors" (deltoids front and back both "Shoulders", listed once; same for regions present on both sides).

- [ ] **Step 1: Generate the data file.** From the unpacked package (`/tmp/claude-1000/s/411450423689/scratchpad/rnbh/pkg/package/dist`), extract with a Python regex script (no JS execution): for each `slug` in `assets/bodyFront.js` / `bodyBack.js`, all `"M…"` path strings (left, right and common); and the two outline `d` strings from `components/SvgMaleWrapper.js` (`side === "front"` / `"back"`). Write them as C# raw string literals into `BodyFigureArtwork.cs`, headed by: source (`react-native-body-highlighter 3.2.0, dist/assets/bodyFront.js, bodyBack.js, components/SvgMaleWrapper.js`), the full MIT license text with its copyright line. The script is not committed.

- [ ] **Step 2: Write the failing tests** in `BodyFigureTests` (`AppTestContext` not needed for pure ones; use bUnit `BunitContext` for the component):
  - `Artwork_HasExpectedRegions`: front slugs include `chest, deltoids, biceps, abs, obliques, quadriceps`; back include `upper-back, lower-back, gluteal, hamstring, deltoids`.
  - `Value_SumsMappedMuscles`: `PerMuscle` Lats 2, UpperBack 1 → `Value("back","upper-back") == 3`; FrontDelts 1, SideDelts 0.5 → front deltoids 1.5; RearDelts 1, SideDelts 0.5 → back deltoids 1.5; `Value("front","head")` is null.
  - `Fill_Buckets`: with max 4: null → `#292524`; 0 → `#3a3533`; 1 → `#ffd4b3`; 2 → `#ffb07a`; 3 → `#ff8a3d`; 4 → `#f2711f`; any value with max 0 → `#3a3533`.
  - `Component_RendersBothSidesAndFills`: Chest 4, Triceps 2 → two `svg`s; every `path[data-slug=chest]` fill `#f2711f`; `path[data-slug=triceps]` fill `#ffb07a` on both sides; `path[data-slug=head]` `#292524`; `aria-label` starts with "Planned per cycle: Chest, Triceps".
  - `Component_OnlySideDelts_ColorsShoulders` (Review Focus 3): SideDelts 1 only → deltoids `#f2711f` on both sides; no `figure-empty`.
  - `Component_AllZero_ShowsEmptyText`.

- [ ] **Step 3: Run** `dotnet test tests/Repwise.Tests --filter "FullyQualifiedName~BodyFigureTests"` — expected: build fails / tests fail.

- [ ] **Step 4: Implement** `BodyMap` and `BodyFigure.razor`. Legend: "none", five 16×8 swatches (`#3a3533` then the four accent colors), "most".

- [ ] **Step 5: Run** `dotnet test tests/Repwise.Tests` — expected: all pass. **Commit** — `feat: anatomical body figure colored by planned exercises`

---

### Task 3: Overview as the routine's front page

**Files:**
- Create: `src/Repwise.Web/Components/RoutineOverviewHome.razor`
- Modify: `src/Repwise.Web/Pages/RoutineOverviewPage.razor`
- Test: `tests/Repwise.Tests/Web/RoutineOverviewPageTests.cs`, `tests/Repwise.Tests/Web/RoutineUpcomingTests.cs`

**Interfaces:**
- `RoutineOverviewHome` parameters: `Routine Routine`, `IReadOnlyDictionary<Guid, WorkoutPlan> Plans`, `DateOnly Today`, `RoutineOverviewReport Report`, `Func<string, string> TabHref` (tab name → href, keeps `from`).
- Page: `enum Tab { Overview, History, Upcoming, Exercises, Muscles }`; default `Overview`; `?tab=` selects detail views; `?change=` → Upcoming.

- [ ] **Step 1: Write the failing tests** (replace `DefaultTab_*` and `Summary_*`; update `RoutineUpcomingTests` to open `/routine?tab=upcoming` — keep its 14 tests otherwise unchanged):
  - `Default_IsOverview_ForEveryStatus` (active, upcoming, ended, draft) → `[data-testid=routine-home]` present, no tab row (`[data-testid=tab-history]` absent).
  - `DetailView_HasTabRowAndOverviewBackLink`: `?tab=history` → tab row present; `[data-testid=overview-back]` text "‹ Overview", href `routine/{id}`; with `&from=settings` → href `routine/{id}?from=settings`.
  - `Overview_BackLink_WorkoutOrSettings` (as today's tests, on the home view).
  - `Overview_NoSummaryLine`: `[data-testid=routine-summary]` absent.
  - `NextDays_FiveTilesFromToday`: start 12-17, Days `[chest, legs, null]` → 5 `[data-testid=next-day]`; first label "Today" with what "Legs A"; then "Sat" "Rest", "Sun" "Chest A", "Mon" "Legs A", "Tue" "Rest" (en-GB).
  - `NextDays_CutAtEnd`: end 12-20 → 3 tiles. `NextDays_FutureStart`: start 2027-01-04 → first tile label "Mon". `NextDays_Ended` → `[data-testid=next-days-ended]` "Ended 16 Dec 2026."; `NextDays_Draft` → "Not scheduled." (Review Focus 5)
  - `NextDays_ChangedDayHasDot`: skip 12-19 → that tile has `[data-testid=next-day-changed]` and what "Skipped".
  - `Counts_WorkoutsAndPrs`: 2 workouts in range, one with a PR over an earlier best → `[data-testid=count-workouts]` "2", `[data-testid=count-prs]` "1"; links `routine/{id}?tab=history` and `routine/{id}?tab=exercises&prs=1`.
  - `Figure_Shown_AndLinksToMuscles`: home contains `[role=img]` from `BodyFigure`, wrapped in a link to `?tab=muscles`.
  - `BottomLinks`: `[data-testid=home-link]` hrefs for history, upcoming, exercises, muscles in that order; with `from=settings` each ends `&from=settings`.
  - `BareRoute_LinksUseResolvedId` (Review Focus 4): bare `/routine` → `count-workouts` href contains the current routine's id.
  - `ChangeQuery_StillOpensUpcoming` (existing behavior, keep).

- [ ] **Step 2: Run** the `RoutineOverviewPageTests|RoutineUpcomingTests` filter — expected: new tests fail.

- [ ] **Step 3: Implement.** Page: back link — Overview view: "‹ Workout"/"‹ Settings" (as now); detail views: "‹ Overview" (`data-testid=overview-back` on both). Tab row only on detail views. Remove the summary line. `TabHref` generalised to `routine/{id}` for Overview and `routine/{id}?tab=x` (+`&from=settings`) for others; `prs=1` appended by the home for the PR count. Home: cards in the spec's order with the mockup values in the spec's "Left to the builder"; next days via `RoutineSchedule.Resolve` over 5 dates from `max(today, start)`, stopping at the end; tile label "Today" or `ddd`; what: plan name / "Rest" / "Skipped" / "Plan removed".

- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — expected: all pass. **Commit** — `feat: routine opens on an overview with next days, counts and body figure`

---

### Task 4: Settings credit line

**Files:** Modify `src/Repwise.Web/Pages/Settings.razor`; Test `tests/Repwise.Tests/Web/SettingsTests.cs`

- [ ] **Step 1: Test** `Settings_ShowsBodyFigureCredit`: `[data-testid=credits]` text contains "Body figure: react-native-body-highlighter by ELABBASSI Hicham (MIT License)".
- [ ] **Step 2: Run** the `SettingsTests` filter — expected: FAIL.
- [ ] **Step 3: Implement** a small "Credits" section at the bottom of Settings (`text-sm text-stone-500`).
- [ ] **Step 4: Run** `dotnet test tests/Repwise.Tests` — all pass; `dotnet build src/Repwise.Web` — no warnings. **Commit** — `feat: credit the body figure artwork in Settings`
