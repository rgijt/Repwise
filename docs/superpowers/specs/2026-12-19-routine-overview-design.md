# Repwise — Routine Overview

Date: 2026-12-19. Extends [the routines design](2026-12-18-routines-design.md) and everything it extends; all of that still holds unless this document changes it. This relaxes the routines design's position that a routine is "a guide, not a tracker": a routine still doesn't track whether a day was done, but it now has a place to look back at what happened while it ran.

## Intent

A routine is built with a goal, for example "grow arms". The owner wants one place per routine that answers **"is this routine doing what I built it for?"**, both while it runs ("how is it going") and after it ends ("how did it go"):

- **Is the load spread the way I meant?** A routine combines several plans; the owner wants to see whether the mix leans on, say, chest more than intended. That should be visible **before** training it (from the plans) and **while/after** training it (from what was actually done).
- **What did I actually do?** Every workout during the routine's dates, including ones that weren't planned, a different plan than scheduled, or an extra session.
- **What's next?** The upcoming days, as today.
- **Did I get stronger?** Every exercise done during the routine, with its sets, and the personal best set of each exercise **within the routine's dates**. (Overall, all-time bests stay where they are today: the exercise pages and Progress tab. They are not shown or changed here.)

The routine only gives structure. Workouts stay unlinked to routines: "during the routine" means "on a date the routine covers".

## Goals

- One overview page per routine with four tabs: **History**, **Upcoming**, **Exercises**, **Muscles**.
- **History:** every non-deleted workout whose local start date is in the routine's elapsed range, newest first.
- **Upcoming:** today's Upcoming page, unchanged in behavior, as a tab.
- **Exercises:** every exercise performed in the elapsed range with its working sets, each dated; exactly one set per exercise flagged as the routine PR; a "PRs only" filter.
- **Muscles:** per body part and muscle, the **planned** spread (exercises per cycle, from the plans) next to the **performed** sets in the elapsed range.
- Works for active, ended, upcoming and draft routines.

## Non-goals

- Linking workouts to routines, or storing anything new. No storage, schema or backup change.
- Set targets on plans. The planned spread counts exercises, not sets (owner's choice, see Approaches).
- Comparing two routines with each other.
- Goals or targets per muscle ("arms should get 30% of the volume") and warnings against them.
- Charts over time inside the routine (the Progress tab still has those).

## Anti-goals

- Leaving out a workout because it wasn't the scheduled plan or was an extra session.
- Numbers on the overview disagreeing with the Muscles tab for the same dates.
- Changing how PRs work anywhere else: the PR marker in a workout, the exercise pages and the Progress tab keep their all-time rules.
- The Upcoming list losing any of its current behavior (skip, replace, undo, `?change=` from the Start screen).
- Starting a workout taking more taps than today.

## Approaches considered

1. **One overview page per routine with tabs (chosen).** A tab row like the Muscles period picker switches between History, Upcoming, Exercises and Muscles. The current Upcoming page becomes a tab. One pure calculation in Core produces everything the tabs show, reusing `MuscleVolume` and `SetScore`. One home for the routine, active or ended, and room to put planned next to performed.
2. **One long scrolling page.** Everything stacked under a summary. Simple, but the muscles section alone is six or more body parts, so the exercises end up far down on a phone. Rejected.
3. **Filters on the existing pages.** A "this routine" range on History and Muscles plus a new exercises page. Least new UI, but nothing shows the routine as a whole and planned vs performed has no place. Rejected.

For the planned spread the owner chose **counting exercises per cycle** over adding set counts to plans (more accurate, but changes what plans are) and over showing performed sets only (nothing to see before training).

## Definitions

**Elapsed range** of a routine, given today's local date:
- Draft (no start date), or start date after today: **none**. History, Exercises and performed sets are empty.
- Otherwise `StartDate` .. `min(today, EndDate ?? today)`, inclusive.

A workout is **in the routine** when it is not deleted and `Periods.LocalDate(StartedAt, local time zone)` is in the elapsed range. That includes an in-progress workout today. This uses the same date rule as `MuscleVolume`, so the Muscles tab with the same custom range gives the same numbers.

## Calculation (Core)

A pure function, for example `RoutineOverview.Build(routine, plans, workouts, sets, exercises, today, timeZone)`, in `Repwise.Core/Metrics`, returns everything the page shows. It has no UI or storage dependencies and is unit tested like `MuscleVolume`. Inputs are what the repositories already return (`IWorkoutRepository.GetAllAsync`/`GetAllSetsAsync`, plans including archived, exercises including archived).

It returns:

1. **Range:** the elapsed range, or none.
2. **Workouts:** the workouts in the routine, newest first. For each: the workout, its working-set count, the names of its exercises in order (as the History tab shows), and the routine's resolved day for that date (`RoutineSchedule.Resolve`) so the row can say what was scheduled.
3. **Exercises:** one entry per exercise with at least one working set (not warmup, not deleted) in a workout in the routine. Each entry holds those sets, each with its workout's local date, weight, reps and an `IsPr` flag.
   - **Exactly one set per exercise has `IsPr`:** the best set within the routine. Sets before the start or after the end are never looked at. An exercise first done during the routine still gets a PR.
   - **"Best" uses the same ordering as the best set on the Progress tab (`ExerciseProgress`):** weighted exercises, highest `SetScore`; assisted, least assistance, then most reps; bodyweight, most reps among sets without added weight when there are any, otherwise highest `SetScore` among loaded sets.
   - **Ties:** the earliest set (by workout start, then set order) keeps the flag, because that is when it was reached.
   - Exercises are ordered by the date they were last done in the routine, newest first; sets within an exercise newest first (workout start, then set order, descending). Archived exercises are included; sets of exercises that no longer exist are left out.
   - The previous idea of flagging sets that beat everything before the routine (`PrKind`) is dropped and must not be built.
4. **Performed:** `MuscleVolume.Compute` over the elapsed range (an empty report when there is no range).
5. **Planned:** for one full cycle of the **current** pattern, per muscle, the sum over training days of each plan exercise's target factor (primary 1.0, secondary 0.5): the same weighting `MuscleVolume` applies to a set, applied to an exercise instead. A plan appearing twice in the cycle counts twice. Rest days add nothing. Days whose plan was deleted add nothing. Archived plans and archived exercises count. Plan exercises that no longer exist are ignored. Day changes (skip/replace) are **not** applied: this is the routine's design, not a forecast of particular dates. Per body part the same "count once per body part with its largest factor" rule `MuscleVolume` uses.

## The page

**Route:** `/routine/{id}`, with the tab in the query (for example `?tab=exercises`) so a tab survives reload and can be linked. `/routine` with no id keeps working: it shows the overview of `RoutineSchedule.Current` (active, else next upcoming), and the "no routine" message otherwise. `?change={date}` still opens that day's menu and selects the Upcoming tab.

**Header:** routine name, status line ("Active · Day {n} of {cycle length}", "Starts {date}", "Ended {date}", "Not scheduled"), and an **Edit** link to the existing routine edit page. Below, a short summary for the elapsed range: "{workouts} workouts · {sets} sets · {exercises} exercises". *(My call.)*

**Tab row:** History · Upcoming · Exercises · Muscles. Default tab *(my calls)*: Upcoming for an active or upcoming routine, History for an ended one, Muscles for a draft (the planned spread is the useful part while designing a routine).

**History tab**
- One row per workout in the routine, styled like the History tab rows and linking to `history/{id}`: date, plan name, set count and exercise names, "in progress" when active.
- Each row also shows the routine's day for that date in small text, for example "Day 3 · Legs A". When the workout's plan differs from the scheduled plan, or the day was rest or skipped, the row gets a small "off plan" marker. Two workouts on one date both show. *(My call: it makes extra and swapped sessions visible without judging them.)* A workout without a plan on a training day counts as off plan; a second session of the scheduled plan on the same day does not.
- Empty: "No workouts yet in this routine." (or "Starts {date}." before the start).

**Upcoming tab**
- The current `RoutineUpcoming` content, unchanged: 14 days from today (or from the start if later), skip / replace / undo, the same rules.
- It shows the routine from the route, not `RoutineSchedule.Current`, so an upcoming routine that isn't the next one can also be changed. *(My call.)*
- For an ended routine: "This routine ended on {date}." For a draft: "Set a start date to schedule this routine." with the Edit link.

**Exercises tab**
- A two-way filter at the top: **All sets** (default) and **PRs only**. *(My call: the filter is not kept in the URL.)*
- One card per exercise: name and set count ("6 sets"), then its sets newest first, each "{date} · {weight × reps, formatted as elsewhere}". The PR set has a "PR" badge in the accent color.
- **PRs only** shows each exercise with just its PR set: one line per exercise.
- Tapping the exercise name opens its existing exercise log page. *(My call.)*
- Empty: "No exercises yet in this routine."

```
[ All sets | PRs only ]

Bench Press                        6 sets
  Thu 17 Dec   80 kg × 6   ★ PR
  Mon 14 Dec   77.5 kg × 6
  …
```

**Muscles tab**
- Same structure as the Muscles tab: one card per body part, expandable to its muscles, in the same order, using `DisplayNames`.
- Each body part row and muscle row shows two values:
  - **Planned:** exercises per cycle, for example "4 per cycle" (halves shown, e.g. "2.5").
  - **Done:** sets in the elapsed range, plus "· {n}/wk" when the range is longer than a week, as on the Muscles tab.
- Two thin bars per row, each the row's **share of its own total** (planned share of all planned, done share of all done), so the owner can compare the shape of the plan with the shape of what was trained even though the units differ. *(My call.)*
- Body parts and muscles with zero planned are dimmed. The "Not trained" warning from the Muscles tab is shown for the planned spread ("Not in this routine: …") so a gap in the design is obvious. *(My call.)*
- Before the routine starts, Done shows "–" and only planned bars are drawn.

**Entry points**
- Start screen routine card: "See all" and "See upcoming days" go to `/routine` (as today), which now lands on the overview's Upcoming tab. The ⋯ "Change today" link is unchanged.
- Settings → Routines: tapping a routine row opens its **overview** instead of the edit page; the overview's Edit link opens the edit page. *(My call: past routines become reachable for looking back, and drafts get the planned spread while being designed.)* The routine edit page gets a back link to the overview when opened from there. From the overview, saving returns to the overview and deleting goes to Settings; a new routine still lands on Settings after saving. *(My call.)*

## Data, storage and performance

- No new data, no storage or backup change.
- The page loads all workouts, all sets, plans (with archived) and exercises (with archived) once, as History and Muscles already do, and runs the Core calculation. Upcoming-tab changes reload only the routine, as today.
- "Today" is the device's local date when the page renders, as on the Upcoming page.

## Testing

- Core unit tests for `RoutineOverview.Build`: elapsed range for each status; workouts on the boundary dates and outside; off-plan and extra workouts included; exactly one PR per exercise; sets before the start or after the end ignored; an exercise first done in the routine gets a PR; tie goes to the earliest set; best-set ordering per progression type (weighted, assisted, bodyweight with and without added weight); warmups and deleted sets ignored; exercise and set ordering; planned counts with repeated plans, rest days, deleted plans, secondary factors; performed equals `MuscleVolume.Compute` for the same range.
- bUnit tests: tab switching and default tab per status; `?tab=` and `?change=` honored; PRs-only filter; `/routine` without id; existing `RoutineUpcomingTests` keep passing against the Upcoming tab (adjust only how the page is rendered); Settings row links to the overview.

## Left to the builder

- Exact layout, wording and styling, within the ember theme (orange accent, warm greys, large touch targets).
- Whether the Upcoming tab is the existing page component reused, or its content extracted into a component the overview hosts.
- The shape of the Core result types and their names.
- Query parameter names.
