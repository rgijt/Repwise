# Repwise — Routine Overview Landing Page

Date: 2026-12-19. Extends [the routine overview design](2026-12-19-routine-overview-design.md) (the four tabs, built on branch `feature/routine-overview`). Everything there still holds unless this document changes it. This document **changes the PR rule** and **the routine's default view**.

## Intent

The owner wants a **fast insight into a routine**: one screen that shows, at a glance, what's coming, how much has been done, whether they're getting stronger, and which muscles the routine is built to train. The four detail tabs stay for digging in.

## Goals

- A landing page for each routine at `/routine/{id}` showing, top to bottom:
  1. Name, status and Edit link (as today).
  2. **Next 5 days.**
  3. **Workouts done** (count) → opens the History tab.
  4. **PRs set** (count) → opens the Exercises tab.
  5. **Body figure**, front and back, muscles colored by exercises planned per cycle.
  6. **Links** to History, Upcoming, Exercises and Muscles.
- **New PR rule** (below), used by the PRs count and the Exercises tab.

## Non-goals

- A female figure, or choosing between figures.
- Coloring the figure by performed sets (it shows the plan; the Muscles tab has performed).
- Changing all-time PRs anywhere else (workout PR marker, exercise pages, Progress tab).

## Anti-goals

- A figure that looks amateurish (the owner rejected a hand-drawn one).
- Losing the "Change today" shortcut: `?change=` still lands on Upcoming with that day's menu open.
- Using artwork without a license that allows it, or without its notice.

## Approaches considered

1. **The overview is the routine's front page (chosen).** `/routine/{id}` opens on it for every status; the detail views keep a tab row and an "Overview" back link. Fast insight first, which is the page's purpose.
2. **A fifth tab.** Five tabs are cramped on a phone, and the bottom links would repeat the tab row. Rejected.
3. **A separate summary page** beside today's tabbed page: two pages both claiming to be "the routine". Rejected.

**Figure source:** the owner chose an anatomical ("organic") figure and asked for existing artwork rather than a drawn one. Chosen: the male front and back artwork from **react-native-body-highlighter 3.2.0** by ELABBASSI Hicham, **MIT License**. Its paths are copied once into the app as data and drawn by a Blazor component (no React, no runtime JavaScript). Rejected: loading the package or an .svg at runtime and recoloring with JavaScript (more moving parts, same result).

## PR rule (replaces the earlier one)

Per exercise, during a routine's elapsed range:

- **Routine best:** the best working set within the range, by `BestSet.Pick` (ties: the earliest).
- **Earlier best:** the best working set of that exercise from workouts whose local date is **before the routine's start date** (non-deleted workouts and sets, warmups excluded).
- **The exercise has a PR this routine** when an earlier best exists and the routine best is **strictly better**: `BestSet.Pick(type, [earlierBest, routineBest])` returns the routine best (an equal set goes to the earlier one, so no PR).
- At most **one PR per exercise per routine**, on the routine-best set.
- **First time an exercise is done** (no earlier best): **no PR**, matching the workout's PR marker.
- Example (owner's): earlier best 80 kg × 8 (1 Jul). Routine 1 Nov – 1 Jan. 80 kg × 12 on 1 Dec → one PR. Never better than 80 × 8 → no PR.
- Known nuance *(my call, from `BestSet.Pick`)*: for a bodyweight exercise with earlier sets without added weight, only sets without added weight can beat them.

**Effects on the built Exercises tab:** it still lists every exercise done in the range with all its sets; the **PR badge** shows only on a real PR set; **PRs only** shows only exercises with a PR, each with just that set; its empty state is "No PRs yet in this routine." `RoutineExercise.Pr` becomes nullable.

**PRs set** count = number of exercises with a PR this routine.

## The landing page

**Route and default view.** `/routine/{id}` (and bare `/routine`, which shows `RoutineSchedule.Current`) opens the **overview** for every status. `?tab=history|upcoming|exercises|muscles` opens a detail view; `?change={date}` opens Upcoming with that day's menu, as today. This replaces the per-status default tabs.

**Header** (overview and detail views): back link, name, status line, Edit link, as today. The summary line ("2 workouts · 5 sets · 2 exercises") is removed: the counts replace it. *(My call.)*

**Back links.** On the overview: "‹ Workout" (or "‹ Settings" with `from=settings`), as today. On a detail view: "‹ Overview" to the overview, keeping `from`. The tab row stays on detail views only.

**Next 5 days** (card)
- Five tiles in a row: the label ("Today" for today, otherwise short weekday) and what's on it (plan name, "Rest", "Skipped", "Plan removed"), as in the Upcoming list. Today's tile is outlined in the accent color. Changed days show a small dot. *(My call.)*
- From today, or from the start date if later; cut at the end date (fewer tiles near the end).
- Ended: "Ended {d MMM yyyy}." in place of the tiles. Draft: "Not scheduled." *(My calls.)*
- The card itself is not a link; Upcoming is reached from the links at the bottom. *(My call.)*

**Counts** (two cards side by side)
- **Workouts done:** number of workouts in the routine (as the History tab lists them, in-progress included). Tap → `?tab=history`.
- **PRs set:** as above. Tap → `?tab=exercises&prs=1`, which opens Exercises with **PRs only** selected. *(My call: you tapped PRs, so you see PRs.)*
- Before the start or for a draft both show 0 and stay tappable.

**Body figure** (card, titled "Planned per cycle")
- Front and back side by side, the artwork's own proportions (viewBox `0 0 724 1448` front, `724 0 724 1448` back), with the body outline.
- **Region values** come from the existing `PlannedSpread.PerMuscle` (exercises per cycle, factor-weighted). Region → muscles:

| Artwork region | Side | App muscles (values added) |
|---|---|---|
| chest | front | Chest |
| deltoids | front | FrontDelts, SideDelts |
| deltoids | back | RearDelts, SideDelts |
| trapezius | front, back | Traps |
| upper-back | back | Lats, UpperBack |
| lower-back | back | LowerBack |
| biceps | front | Biceps |
| triceps | front, back | Triceps |
| forearm | front, back | Forearms |
| abs | front | Abs |
| obliques | front | Obliques |
| quadriceps | front | Quads |
| hamstring | back | Hamstrings |
| gluteal | back | Glutes |
| calves | front, back | Calves |
| adductors | front, back | Adductors |

  Other regions (head, hair, neck, hands, knees, ankles, feet, tibialis) are drawn in the neutral body color `#292524` (stone-800), not as "untrained".
- **Outline:** each side's body outline path on top, no fill, stroke `#57534e` (stone-600), width 2, `vector-effect: non-scaling-stroke`.
- **Size:** each SVG 120 px wide (height follows the 1:2 viewBox), the two side by side with a 14 px gap, centered in the card.
- **Colors:** value 0 → `#3a3533`; otherwise by share of the largest region value: ≤ 25 % `accent-200`, ≤ 50 % `accent-300`, ≤ 75 % `accent-400`, above `accent-500`. Legend under the figure: "none", the five swatches, "most".
- All zero (draft without days, or plans without exercises): all regions `#3a3533` and the text "Add plan days to see which muscles this routine trains." *(My call.)*
- The figure is an `img` for assistive tech, labelled with the planned muscles in order, e.g. "Planned per cycle: Chest, Triceps, Lats and upper back, …". Tapping it opens the Muscles tab. *(My calls.)*

**Links** (bottom): History, Upcoming, Exercises, Muscles, each a full-width row with "›", to `?tab=…` (keeping `from`).

## Artwork and license

- The male front and back paths and both outlines are copied from the package's `dist/assets/bodyFront.js`, `bodyBack.js` and `components/SvgMaleWrapper.js` into a C# data file in the web project, with the MIT notice (copyright line and permission text) at the top of that file. A generator script is not kept; the file states its source and version. *(My call.)*
- Settings gets a short "Credits" line: "Body figure: react-native-body-highlighter by ELABBASSI Hicham (MIT License)". *(My call.)*
- Only path data is copied; none of the package's code runs.

## Testing

- Core: the new PR rule — PR when the routine best beats the earlier best; none when equal or worse; none for a first-time exercise; earlier sets only count before the start date (late-evening local-date case); one PR per exercise even with several improving sets; assisted and bodyweight cases; warmups and deleted sets ignored. Update the earlier tests that expected a PR for every exercise.
- Region values from `PlannedSpread` with the mapping above (pure function, unit tested), and the color buckets.
- bUnit: overview is the default for every status; `?tab=` and `?change=` still work; next-5-days tiles (today, cut at end, ended, draft); counts and their links (`prs=1` preselects PRs only); figure renders 2 SVGs with region fills matching values, legend, empty-state text; bottom links; "‹ Overview" on detail views keeps `from`; Settings credit line.

## Left to the builder

- Exact styling within the ember theme and the approved mockup (owner: "This looks right"). Its values are written into this document: card layout and order as in "The landing page"; next-5-days tiles in a 5-column grid, 6 px gap, `stone-800` tiles with `rounded-xl`, the label on one line and the plan name truncated with an ellipsis; the two count cards in a 2-column grid with the number at about 30 px bold and an accent "History ›" / "Exercises ›" line; figure colors and size as in "Body figure". The mockup itself is a local, unversioned scratch file and not part of the repo.
- The shape of the C# figure data and component names.
- Whether the region→muscle mapping lives in Core (with `PlannedSpread`) or in the web project.
