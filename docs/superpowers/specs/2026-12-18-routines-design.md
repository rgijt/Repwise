# Repwise — Routines Design

Date: 2026-12-18. Extends [the v1 design](2026-12-18-repwise-design.md) and [the workout plans design](2026-12-18-workout-plans-design.md); everything there still holds unless this document changes it. This replaces the plans design's non-goal "Weekdays, schedules or a suggested plan".

## Intent

The owner trains from plans in a fixed repeating pattern, for example:

- Chest A, Back A, Legs A, rest, Chest B, Back B, Legs B, rest (an 8-day cycle).
- Chest A, Back A, rest, Legs A, Chest B, rest, Back B, Legs B, rest (a 9-day cycle).

Cycles do not line up with weeks, so a **routine** is an ordered list of days (each a plan or rest) that repeats from a start date. Its purpose, for now, is to **show the owner what training is expected today**. It is a guide, not a tracker.

Life gets in the way: the owner may know in advance that Thursday's leg day can't happen. They can change a single date (skip it, replace it with another plan or rest, or trade it with another day) without touching the routine's pattern.

## Goals

- Create, edit and delete routines: a name, an optional start date, an optional end date, and an ordered list of days, each a plan or rest. A plan may appear more than once.
- At most one routine is active on any date.
- On the Start screen, show today's expected training from the active routine, startable in one tap; on a rest day, say so.
- See the upcoming 14 days and change any of them from today onward: skip, replace with a plan or rest, or trade with another day. Each change can be undone.

## Non-goals

- Tracking whether a day was done, streaks, or catching up on missed days. The schedule follows the calendar only.
- Reminders or notifications.
- Weekday-based schedules ("every Monday").
- More than one active routine at a time.
- Changing the past.
- Sync (still later). New data stays sync-ready (an `Entity`, soft delete).

## Anti-goals

- A day change silently altering the routine's pattern, or any other date than the ones the owner touched.
- Starting a workout taking more taps than today. The plan buttons remain; the routine only adds a card.
- Being blocked from training on a rest day or a skipped day.
- Old backups or existing data breaking.

## Approaches considered

1. **One routine record that holds its day changes (chosen).** `Routine` stores the pattern, dates and a list of date changes. One pure function in Core resolves "what's on date X". One new store, backup version 3. Deleting a routine takes its changes with it. The change list grows slowly (dozens a year), which doesn't matter.
2. **Routine and day changes as separate records.** Same logic, but a second store and repository, and cleanup on routine delete. Only worthwhile if changes needed their own life (for example in History), which nothing asks for. Rejected.
3. **Generate a row per calendar date and edit rows.** Impossible without an end date, and every pattern edit means regenerating. Rejected.

The owner chose 1.

## Data model

**Routine** (new `Entity`, new IndexedDB store `routines`)
- `Name`: required, trimmed, not empty.
- `StartDate`: `DateOnly?`. Without it the routine is a **draft**: saved, editable, never active.
- `EndDate`: `DateOnly?`, inclusive. Without it the routine runs indefinitely. When both are set, `EndDate >= StartDate`.
- `Days`: ordered list of `Guid?`. A plan id is a training day, `null` is a rest day. Must contain at least one day to have a start date (a draft may be empty while editing). *(My call.)*
- `Changes`: list of `RoutineDayChange`, at most one per date.
- Delete is a soft delete.

**RoutineDayChange**
- `Date`: `DateOnly`.
- `Kind`: `Skip`, `Replace` or `Trade`.
- `PlanId`: `Guid?`, for `Replace` only. `null` means "replace with rest".
- `OtherDate`: `DateOnly?`, for `Trade` only.
- A trade is stored as **two entries**, one on each date, each pointing to the other. Undo on either removes both.

## Resolving a date

A pure function in Core, for example `RoutineSchedule.Resolve(routine, date)`, returns what's on a date. It is the only place this logic lives, and the Start screen and the upcoming list both use it.

1. If the routine has no start date, or `date` is before the start or after the end, the routine says nothing about that date.
2. **Base day:** `Days[(date − StartDate).Days mod Days.Count]`, using local calendar dates on the device.
3. **Apply the change** for that date, if there is one:
   - `Skip`: skipped. The result remembers the base day so it can show "Skipped · Legs A".
   - `Replace`: the given plan, or rest.
   - `Trade`: the **base day of `OtherDate`**. It uses the base day and not the resolved day, so trades never chain.
4. The result carries: the routine, the day number in the cycle (1-based, from the base position), what to train (plan id, rest or skipped), and whether it was changed.

Changes are pinned to dates and evaluated against the **current** pattern. If the owner edits the pattern later, a trade on Thursday still trades whatever Thursday and Saturday now are. Changes on dates outside the routine's current date range are kept but ignored.

## Behavior

**Active routine:** the routine whose `StartDate <= today <= EndDate` (or no end date). The repository refuses to save a routine whose range overlaps another non-deleted, scheduled routine's range. The error names the other routine. An open-ended routine overlaps everything after its start. Drafts never overlap.

**Start screen** (Workout tab, no active workout)
- With an active routine, a card sits above the plan buttons:
  - Training day: "Today · {routine} · Day {n}", the plan name and exercise count, styled like the plan buttons. Tapping it starts that plan, exactly as its plan button does. That plan is not repeated in the list below. *(My call.)*
  - Rest day: "Rest day · Day {n} of {routine}". Skipped day: "Skipped · {plan}". Neither is a button. All plans stay available below.
  - A changed day shows a small "changed" marker.
  - Card actions: **Change** (today) and **Upcoming** (opens the upcoming list).
- Without an active routine the Start screen is unchanged.

**Upcoming list** (new page, for example `/routine`)
- The active routine's next 14 days, starting today: date, weekday, and what's on it. Rest and skipped days are shown plainly. Changed days have a marker and **Undo**. Days past the end date are not shown.
- With no active routine but a scheduled one in the future, it shows that one from its start date. *(My call.)* Otherwise it says there is no routine and links to Settings.
- **Change** on an unchanged day (today or later) offers:
  - **Skip this day**.
  - **Replace with…**: Rest, or any non-archived plan.
  - **Trade with…**: any other unchanged day in the visible 14 days that is today or later, inside the routine's range, and different from this day. Each option shows what that day currently holds.
- A changed day offers only **Undo**. To change it differently, undo first. *(My call: this keeps trades simple to reason about.)*
- Days before today cannot be changed. Undoing a trade whose other date has since passed is still allowed, and it removes both entries. *(My call: past days aren't shown or tracked, so nothing visible changes.)*
- A trade whose other date falls outside the routine's range after a date edit is ignored, the same as any change outside the range.
- "Today" is the device's local date when the page renders. It doesn't refresh on its own at midnight; the next navigation or reload picks up the new date. *(My call.)*

**Routines in Settings** (new "Routines" section next to Plans)
- A list showing each routine's name and its status: "Active", "Starts {date}", "Ended {date}" or "Not scheduled". A "New routine" button.
- Routine page: name; start date and end date (each clearable); the day list with move up, move down and remove per row; **Add day** offers Rest or any non-archived plan; Delete with the same double-tap confirm used elsewhere. Saving shows the overlap error inline when there is one.
- Editing the pattern of an active routine takes effect immediately, including for today. *(My call.)*

**Plans that change underneath a routine** *(my calls)*
- Archived plan: its days still show and can be started from the Today card.
- Deleted plan: its days show "Plan removed" and act like rest. The routine page marks those rows so they can be fixed.
- A plan with no exercises: shown, but not startable (as the Start screen already hides empty plans).

## Storage and backup

- IndexedDB `DB_VERSION` 3 adds the `routines` store. The existing upgrade loop creates missing stores, so existing data is kept.
- `IRecordStore.ReplaceAllAsync` and the JS `replaceAll` include routines, still in one transaction.
- Backup `schemaVersion` 3 adds `routines`. Import accepts 1, 2 and 3. Older files clear routines, because import replaces everything. Newer versions are refused with the existing message.
- Import restores routines as they are and does not re-check overlaps, because a backup comes from a state that was valid. *(My call.)*
- `DateOnly` serializes as `"yyyy-MM-dd"` (System.Text.Json default).

## Left to the builder

- Exact layout, wording and styling, within the existing visual style (lime primary, neutral dark cards, large touch targets).
- Whether Change opens a sheet, a menu or an inline panel.
- Repository shape (an `IRoutineRepository` beside `IPlanRepository` is expected), including where overlap validation and the "one change per date" rule live, as long as both are enforced on save.
- Route names.
