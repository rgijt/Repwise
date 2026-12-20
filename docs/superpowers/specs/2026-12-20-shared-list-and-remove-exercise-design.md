# Repwise — One list style, and removing exercises

Date: 2026-12-20. Extends [exercise variations](2026-12-20-exercise-variations-design.md) and [exercises without variations](2026-12-20-single-exercise-design.md).

## Intent

1. **Lists look different everywhere.** The owner wants every editable or navigable list to look like the plan's exercise list: compact rows with a drag handle (⠿) and an ✕. Each list turns removing and reordering on or off as it needs.
2. **Exercises can't be removed.** The variations screen only removes variations one by one, and Save refuses an exercise with none left. The old screen had an Archive button for the whole exercise.

## Goals

- One shared list component in the plan list's look (`h-14` rows, `rounded-2xl bg-stone-900` container, ⠿ handle on the left, ✕ on the right), with two switches: **Removable** and **Reorderable**.
- Used by (owner-approved table):

| List | Removable | Reorderable |
|---|---|---|
| Plan → exercises | on | on |
| Routine → days | on | on |
| Exercise → variations | on | off |
| Settings → plans (and the archived plans inside "Archived") | off | off |
| Settings → routines | off | off |
| Settings → exercises (and the new "Removed exercises") | off | off |
| Workout → exercises panel (opened from the plan name) | on, except finished exercises | on, only exercises in the workout (owner, added 2026-12-20) |

- **Remove exercise** at the bottom of an existing exercise's screen, as a tap-again confirmation, the pattern the plan screen's "Delete plan" already uses: `Remove exercise` → `Tap again to remove this exercise`.
  - Each variation that has history (logged sets, or listed in a workout or any plan, archived plans included) is **archived**: its history stays in History and Progress.
  - Each variation without history is **deleted**.
  - If nothing was archived, the family itself is deleted too; otherwise it stays as a removed exercise.
  - Afterwards the app returns to Settings.
- Settings → Exercises lists only exercises with at least one active variation. Exercises whose variations are all archived go into a collapsed **Removed exercises (N)** section underneath, in the same style as the plans' "Archived" section. Opening one shows its screen with an empty variation list. Adding a variation whose parts match an archived one brings that one back (behaviour that already exists), and the exercise returns to the main list.
- The Remove exercise button is shown only for an existing exercise that still has active variations.
- Built-in exercises removed this way stay removed: the start-up catalog step never re-adds a stored (even deleted) seed family or seed variation.

## Non-goals

- Exercise → muscles list: unchanged (owner).
- Display-only lists (History, Progress, exercise log, workout summary, routine overview tabs, the picker): unchanged.
- Reordering variations: their names are generated, so their order carries no meaning.

## Constraints

- Existing test IDs stay (`plan-exercise`, `remove-plan-exercise`, `routine-day`, `day-remove`, `drag-handle`, `variation-row`, `remove-variation`, `plan-row`, `routine-row`, `family-row`), so the existing behaviour tests keep proving the migration changed nothing.
- Drag works by position, so lists may hold the same item twice (plans can).
- Settings rows remain links. Rows are fixed height (`h-14`), so the drag maths of `DragReorder` holds.

## Approaches

- **Shared generic component (chosen):** one `ItemList<TItem>` with a row template and the two switches. Every list gets the same look and behaviour from one place.
- Copy the plan list's classes into each list: no new component, but the lists would drift apart again.

## Left to the builder

The exact component split and parameter names (the plan fixes them), and where Settings' removed-exercise count comes from.
