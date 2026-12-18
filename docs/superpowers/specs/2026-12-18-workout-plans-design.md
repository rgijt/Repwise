# Repwise — Workout Plans Design

Date: 2026-12-18. Extends [the v1 design](2026-12-18-repwise-design.md); everything there still holds unless this document changes it.

## Intent

The owner trains fixed routines, for example:

- **Chest day:** Incline Chest Press, Dumbbell Flies, Shoulder Press, Cable Chest Press, Bayesian Curl, Cable Hammer Curl, Wrist Cable Curl.
- **Back:** Barbell Upright Row, Barbell Row, Lat Pulldown, Face Pull, Cable Rope Tricep Pushdown, Overhead Extension, Cable Wrist Curl.

Today every workout starts empty and each exercise is found in the picker, mid-workout. The owner wants to save these routines as **plans**, pick one when starting, and have all its exercises ready, each showing what was done last time.

In the gym, plans bend: a machine is taken so a different exercise is done instead, or the order changes. Those changes belong to **that workout only**; the plan stays as it is. Afterwards the workout must show what was actually done, including where it left the plan.

## Goals

- Create, edit, archive and delete plans: a name plus an ordered list of exercises.
- Start a workout from a plan in one tap, or start an empty workout as today.
- During a plan workout: every planned exercise has a card in plan order, with "last time" (empty if never done, as cards already behave).
- Swap an unlogged exercise for another, log in any order, add extra exercises. None of this changes the plan.
- Afterwards (History → workout): the plan's name, exercises in the order they were actually done, exercises that were not in the plan marked, and planned exercises that were not done listed as skipped.
- Add the owner's missing exercises to the built-in library.

## Non-goals

- Targets in a plan (sets, reps, weights). A plan is only a starting list.
- Weekdays, schedules or a suggested plan. The owner picks every time.
- "Update the plan from this workout." Plans change only in the plan editor.
- Sync (still Option B, later). The new data stays sync-ready.

## Anti-goals

- A change during a workout silently altering the plan.
- An exercise card disappearing mid-workout (on reload, or after swapping).
- Starting a workout taking more taps than today.
- Old backups or existing workouts breaking.

## Approaches considered

1. **Plans as their own records, copied into the workout at start (chosen).** The workout keeps its own exercise list, so changes stay local to it, the plan can be edited or deleted without touching history, and manually added exercises survive a reload too. Costs a database upgrade and backup format version 2.
2. **"Repeat a past workout", no plans.** Less to build, but no names, no tidy list, and changing a routine means doing a workout differently first. Fails "just select the plan and start" once the routine changes. Rejected.

The owner chose 1.

## Data model

**WorkoutPlan** (new `Entity`, new IndexedDB store `plans`)
- `Name` (required, trimmed, not empty)
- `ExerciseIds`: ordered `IReadOnlyList<Guid>`. Duplicates not allowed. May be empty while editing.
- `IsArchived`: archived plans are hidden from the Start screen, shown under "Archived" in Settings, and can be restored.
- Delete is a soft delete, as for every entity.

**Workout** (new fields, all optional so existing records still load)
- `PlanId?`, `PlanName?`: set when started from a plan. `PlanName` is a copy, so History keeps the name even if the plan is renamed or deleted.
- `PlannedExerciseIds`: the plan's list as it was at start. Empty for an empty workout. Never changes after start. Used to work out "not in plan" and "skipped".
- `ExerciseIds`: the workout's own card list. Starts as a copy of `PlannedExerciseIds`; swaps replace an entry in place, added exercises are appended. Used for every workout, plan or not; this replaces today's in-memory `_added` list in `WorkoutEditor`, so added cards survive a reload.

Workouts saved before this change have empty lists; their cards come from their sets, as today.

## Behavior

**Start screen** (Workout tab, no active workout)
- One large button per active (non-archived) plan with at least one exercise, in the order the plans were created, showing the name and the exercise count. Tapping it starts the workout immediately.
- An "Empty workout" button below them.
- With no active plans: today's single "Start workout" button plus a line pointing to Settings → Plans.
- The existing last-workout summary stays.

**During a workout**
- Cards appear in `ExerciseIds` order, followed by any exercise that has sets but is not in the list (a defensive case; for example an older workout).
- An unlogged card has **Swap** and **Remove**. Swap opens the picker; the picked exercise takes the card's place in `ExerciseIds`. Remove takes it out of `ExerciseIds`. Neither is shown once the card has a set (deleting its sets brings them back).
- No duplicates: adding an exercise that already has a card does nothing; swapping to one that already has a card just removes the swapped card. *(My call.)*
- "Add exercise" appends to `ExerciseIds`, as today.
- Logging works as today. Order is free: logging on any card is allowed.
- The Finish/Cancel rule stays: zero sets → "Cancel workout" deletes the workout.

**Afterwards** (workout detail page and History list)
- History list: the plan name is shown as the workout's title, when there is one.
- Detail page: exercises in the order their first working-or-warm-up set was logged (lowest `Order`).
- An exercise with sets that is not in `PlannedExerciseIds` gets a "not in plan" mark (only for plan workouts).
- Planned exercises with no sets are listed once: "Skipped: Incline Chest Press, …".
- A swap therefore reads as the original being skipped and the replacement marked "not in plan".

**Plans in Settings** (new "Plans" section, page per plan)
- List of active plans, then "Archived". "New plan".
- Plan page: name field; exercise list with move up / move down / remove per row; "Add exercise" opens the existing picker (archived exercises stay hidden there, as now); Archive/Restore; Delete with the same double-tap confirm as deleting a workout.
- Saved changes affect future workouts only.
- An exercise later archived stays in plans that already have it and still gets a card.

**Built-in exercises added** (new fixed GUIDs, added by the existing "missing seeds only" rule)

| Name | Equipment | Targets |
|---|---|---|
| Incline Chest Press | Machine | Chest 1.0, Front delts 0.5, Triceps 0.5 |
| Cable Chest Press | Cable | Chest 1.0, Triceps 0.5, Front delts 0.5 |
| Shoulder Press Machine | Machine | Front delts 1.0, Triceps 0.5, Side delts 0.5 |
| Bayesian Curl | Cable | Biceps 1.0 |
| Cable Hammer Curl | Cable | Biceps 1.0, Forearms 0.5 |
| Cable Wrist Curl | Cable | Forearms 1.0 |
| Barbell Upright Row | Barbell | Side delts 1.0, Traps 0.5, Front delts 0.5 |
| Overhead Cable Triceps Extension | Cable | Triceps 1.0 |

*(My call: cable and machine versions get their own entry because their weights are not comparable with the dumbbell or barbell version, so mixing them would make progression meaningless. "Cable Rope Tricep Pushdown" maps to the existing Triceps Pushdown, which is already a cable exercise. "Wrist Cable Curl" and "Cable Wrist Curl" are the same exercise. For "Shoulder Press" the owner picks the right version when building the plan.)*

## Storage and backup

- IndexedDB version 2 adds the `plans` store; the existing upgrade loop creates missing stores, so existing data is kept.
- `IRecordStore.ReplaceAllAsync` and the JS `replaceAll` include plans, still in one transaction.
- Backup `schemaVersion` 2: `{ schemaVersion, exportedAt, exercises, workouts, sets, plans }`. Import accepts version 1 (no plans: plans are cleared, as import replaces all data) and version 2. Newer versions are refused with the existing message.

## Left to the builder

- Exact layout and wording of buttons, within the existing visual style.
- Whether Swap/Remove sit in a small menu or as buttons on the card.
- Repository shape (a `IPlanRepository` beside the existing ones is expected) and which workout fields are updated through which method, as long as writes stay serialized like `StartAsync`/`AddSetAsync`.
