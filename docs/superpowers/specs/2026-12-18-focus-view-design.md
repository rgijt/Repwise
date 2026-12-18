# Repwise — One Exercise at a Time (Focus View)

Date: 2026-12-18. Extends [the v1 design](2026-12-18-repwise-design.md) and [the plans design](2026-12-18-workout-plans-design.md); everything there still holds unless this document changes it.

## Intent

During a workout the owner wants to look at **one exercise at a time**, not a long scroll of cards. Between sets they want to see what they did recently on that exercise, how far through the plan they are, and how long they have been training. Moving on is a swipe.

## Goals

- The active workout shows one exercise per screen.
- **Swipe like other phone apps:** finger moves left → next exercise; finger moves right → previous exercise. Nothing happens when swiping back on the first exercise or forward on the last.
- Each exercise screen shows the **last three sets** of that exercise from earlier workouts.
- A **total workout timer** at the top, counting since the workout started.
- A **progress bar** at the top when the workout was started from a plan. No progress bar for an empty workout.
- A button at the top opens the **whole list** of this workout's exercises.

## Non-goals

- A rest timer.
- The exercise following the finger while swiping (could come later on top of this).
- Changing how a finished workout is edited from History: that keeps the current list of cards.

## Anti-goals

- A vertical scroll or a tap in an input being taken for a swipe.
- Losing your place: after a reload, logging a set, or swapping, the screen must not jump to another exercise.
- Logging a set taking more taps than today.

## Approaches considered

- **A. Native scroll-snap carousel.** Best feel, but all exercises render at once and keeping the current exercise, progress, jumping and add/swap in sync with the scroll position needs JavaScript helpers. Rejected as the fiddliest.
- **B. Swipe detected in C# (chosen by the owner).** Blazor touch start/end events on the exercise screen; a mostly sideways swipe changes the current index, with a short slide-in animation. No JavaScript, fully testable with bUnit.
- **C. Same as B with detection in JavaScript.** No gain over B, harder to test. Dropped.

## Design

### Screen (active workout only)

```
┌──────────────────────────────────┐
│ 0:42:17                 [☰ Plan] │  timer · list button
│ ███████████░░░░░░░░░  3 / 7      │  plan workouts only
├──────────────────────────────────┤
│ Incline Chest Press      3 of 7  │
│ Recent                           │
│   12 Dec · 80 kg × 8             │
│   12 Dec · 80 kg × 7             │
│    9 Dec · 77.5 kg × 9           │
│ (today's sets, logger, swap…)    │
├──────────────────────────────────┤
│        Finish workout            │
└──────────────────────────────────┘
```

- `WorkoutPage` swaps `WorkoutEditor` for a new focus component while a workout is active. `WorkoutDetail` (History) keeps `WorkoutEditor` unchanged.
- The exercise screen reuses `ExerciseCard` (sets, PR badges, logger, swap/remove, "not in plan"). In the focus view the "last time" line is replaced by the recent-sets list.

### Swipe

- Recorded on touch start and touch end over the exercise screen. A swipe counts when the horizontal distance is at least **50 px** and larger than the vertical distance. Anything else is ignored (scrolling, taps).
- Finger left → index + 1, finger right → index − 1, clamped to the list: at either end nothing happens.
- A short CSS slide-in in the direction of travel (no animation on jumps from the list).

### Recent sets

- The **three most recent sets**, warm-ups included (marked W), of that exercise from workouts that started before this one, newest first, across workouts. *(Owner correction: every set counts, e.g. a bodyweight warm-up plus two weighted sets of dips is three entries.)*
- Each line: short date and the set, e.g. `12 Dec · 80 kg × 8`; bodyweight exercises read `BW × 10` or `BW + 10 kg × 8`.
- An **All logs ›** link opens `/exercises/{id}/log?from=workout`: every set of the exercise, grouped per workout, newest first. Its **‹ Back to workout** button returns to `/?exercise={id}`, which opens the workout on that same exercise.
- Never done: nothing shown (as today).

### Timer

- Elapsed time since the workout's `StartedAt`, ticking each second, from the injected `TimeProvider`.
- Format `m:ss` under an hour, `h:mm:ss` from an hour.

### Progress bar (plan workouts only)

- Shown when the workout has a `PlanId`.
- Done = exercises in this workout's list (`ExerciseIds`) with at least one logged set; total = exercises in that list. So swaps and additions count as they are, and the bar always reaches full when everything on the screen list is done.
- Bar plus `done / total` text.

### Exercise list ("Plan" button; "Exercises" for an empty workout)

- A sheet listing the workout's exercises in order, marking the current one and those with sets.
- Tapping one jumps to it and closes the sheet.
- "+ Add exercise" lives at the bottom of the sheet. After adding, the view jumps to the new exercise.

### Where you land

- New workout: the first exercise.
- Reopening the app mid-workout: the exercise of the most recently logged set; the first exercise if nothing is logged.
- After logging, editing or deleting a set: stays on the same exercise.
- After a swap: stays on the same position (now the new exercise).
- After removing an exercise: the one that took its place, or the previous one if it was the last.
- Empty workout with no exercises: a short empty message and an "+ Add exercise" button instead of an exercise screen.

## Calls I made (owner may correct)

- Recent sets may span several workouts. (Warm-ups were left out at first; the owner asked for them back.)
- Progress counts the workout's current list, not the original plan, so a swapped exercise counts once done.
- A small "3 of 7" position on the exercise screen, also in empty workouts.
- The list button is labelled "Plan" in plan workouts and "Exercises" otherwise; add lives in that list.
- Reopening mid-workout lands on the most recently logged exercise.

## Left to the builder

- Exact styling and animation timing (match the existing dark/lime style, large touch targets).
- Component names and file split.
