# Repwise — Routine Muscles View: Exercises per Muscle

Date: 2026-12-19. Small change. Replaces the "Muscles tab" section of [the routine overview design](2026-12-19-routine-overview-design.md); everything else there and in [the landing page design](2026-12-19-routine-overview-landing-design.md) still holds.

## Intent

The routine's Muscles view should give a **clear view of which exercises train which muscle**, so the owner can see whether the routine is built for its goal (for example more arm work). Sortable by how many exercises a muscle gets and by name, filterable by body part.

## Approaches

One sensible way: a pure Core calculation turns the routine's plans into one row per muscle; the view renders the rows and keeps sort and filter as on-screen state. Counting inside the component would be untestable in isolation; storing anything new is unnecessary because plans and exercises already hold it.

Counting choices the owner made: **primary exercises are counted, secondary ones listed apart** (over "primary only" and "primary and secondary counted equally"); and **every occurrence counts** (over "distinct exercises").

## Design

- **Source:** the routine's current pattern, one full cycle: every training day whose plan exists (archived included), each of that plan's exercises that exists (archived included). Day changes are ignored. Same source as `PlannedSpread`.
- **Rows:** one per `Muscle` (all 18), with its body part.
  - **Count:** number of occurrences of exercises with this muscle as a **primary** target (factor 1.0) across the cycle. Bench Press in Chest A and Chest B counts 2; a plan on two days of the cycle counts twice.
  - **Primary exercises:** each exercise once, sorted A–Z, with its occurrence count; shown as "Bench Press ×2" when above 1.
  - **Also:** exercises with this muscle as a **secondary** target (factor below 1.0), same format, smaller grey text, prefixed "Also:". Not counted.
  - A muscle with no primary and no secondary exercises is shown dimmed with count 0.
- **Sort** (segmented control): **Most exercises** (default; count descending, ties by muscle name A–Z), **A–Z**, **Z–A** (by display name).
- **Filter** (chips): **All** (default), Chest, Back, Shoulders, Arms, Legs, Core. One at a time.
- Exercise names link to the exercise's log page (`exercises/{id}/log`).
- All counts zero and no "Also" entries (no plan days or empty plans): "Add plan days to see which exercises train which muscles."
- Sort and filter are not kept in the URL and reset when leaving the view. *(My call.)*
- **Removed from this view:** planned per cycle vs sets done, share bars, and the "Not in this routine" warning. `RoutineOverviewReport.Performed` stays (unused by this view) unless nothing else needs it; the body figure keeps using `Planned`. *(Builder may remove `Performed` if unused.)*
- Unchanged: the app's own Muscles tab (bottom bar).
