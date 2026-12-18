# Repwise — Workout Logger Design

**Date:** 2026-12-18
**Status:** Approved (2026-12-18)

## Intent

A personal workout logger, used on the phone **during** a workout, that answers three questions:

1. **Am I getting stronger?** Progression per exercise over time.
2. **Am I missing body parts?** For a chosen period, which exercises I did per body part, with untrained body parts/muscles clearly flagged.
3. **How much am I targeting each muscle?** Training volume (sets) per muscle per week.

Example of (2): "Chest, last week: bench press, incline bench press, dumbbell flies."

Single user (the owner). Built in .NET with Tailwind CSS. Installed as a PWA on Android and iPhone.

## Goals

- Logging a set mid-workout is fast and one-handed: a few taps, big targets, sensible prefilled values.
- Works fully offline. A gym with no signal must never block logging.
- A workout in progress is never lost (app closed, phone locked, page reload).
- The three views above (progression, body-part coverage, muscle volume) are first-class screens.
- Built so that a server with sync (see "Future: Option B") can be added later without rewriting the app.

## Non-goals (v1)

- Accounts, login, multiple users, social/sharing.
- Server, cloud sync, multi-device access (planned later, see Future).
- Cardio / time / distance tracking.
- Workout routines/templates, programs, rest timer, plate calculator.
- Nutrition, body weight tracking, integration with Healthi.
- Unit switching. **v1 is kg only** (owner is in the Netherlands). *My call.*

## Anti-goals (would make it a failure even if it "works")

- Logging needs signal, or is slow/fiddly with sweaty hands between sets.
- A crash/reload loses the current workout.
- History silently disappears (browser storage eviction) with no way to recover.
- Compound lifts don't count toward the secondary muscles, making arms/shoulders look undertrained when they aren't.

## Constraints

- .NET 10 (installed SDK 10.0.116), Tailwind CSS. Node 24 is available for the Tailwind build.
- Must run as an installable PWA on Android Chrome and iOS Safari.
- No backend in v1. Static hosting only.

## Approaches considered

| Approach | Trade-off | Verdict |
|---|---|---|
| **A. Blazor WebAssembly PWA, data on device** | Offline, free static hosting, no auth. Data lives on one phone only; needs backup export. | **Chosen** |
| B. Blazor WASM PWA + ASP.NET Core API + DB, offline queue with sync | Data safe and on all devices; much more work (sync, auth, paid hosting). | **Planned as a later phase** |
| Blazor Server | Needs a constant connection. Fails when gym signal drops. | Rejected |

The owner chose **A, with the explicit intent to add B later.** Every v1 decision below that affects sync is marked *(sync-ready)*.

## Architecture

```
Repwise/
├── src/
│   ├── Repwise.Core/     # Domain models, metrics (set score, volume, coverage), seed exercise library,
│   │                     # repository interfaces. Pure C#, no browser dependencies.
│   └── Repwise.Web/      # Blazor WebAssembly standalone PWA, Tailwind, IndexedDB storage implementation
└── tests/
    └── Repwise.Tests/    # xUnit tests for Repwise.Core
```

- `Repwise.Core` holds all logic worth testing: metric calculations, period/week grouping, coverage detection, backup (de)serialization. UI pages call into it.
- **Storage goes through interfaces in Core** (e.g. `IExerciseRepository`, `IWorkoutRepository`). v1 implements them with IndexedDB in `Repwise.Web` via a small JS interop module. *(sync-ready: B adds a syncing implementation without changing pages.)*
- On first launch the app calls `navigator.storage.persist()` to ask the browser not to evict data.
- Later, `Repwise.Api` (ASP.NET Core) and a shared contracts project get added next to these.

## Data model

All entities *(sync-ready)*:
- `Id`: `Guid`, generated on the client.
- `CreatedAt`, `UpdatedAt`: UTC timestamps, set on every write.
- `DeletedAt`: soft delete (nullable). Records are never hard-deleted, so a future sync can propagate deletions. Queries hide soft-deleted records.

**Muscle** (fixed enum) grouped into **BodyPart** (fixed enum):

| Body part | Muscles |
|---|---|
| Chest | Chest |
| Back | Lats, Upper back, Lower back, Traps |
| Shoulders | Front delts, Side delts, Rear delts |
| Arms | Biceps, Triceps, Forearms |
| Legs | Quads, Hamstrings, Glutes, Calves, Adductors |
| Core | Abs, Obliques |

**Exercise**
- `Name`, `Equipment` (barbell, dumbbell, machine, cable, bodyweight, other)
- `Targets`: list of `{ Muscle, Factor }`. Factor `1.0` = primary, `0.5` = secondary. Example: bench press = Chest 1.0, Triceps 0.5, Front delts 0.5.
- `LowerIsBetter` (bool): set for assisted machines, where the logged weight is assistance. Seed assisted exercises have it set, and the user can set it on custom exercises.
- `IsCustom`, `IsArchived` (archived exercises are hidden from the picker but kept in history).
- Ships with a seed library of about 40 common exercises with mappings. The user can add exercises and edit any exercise's mappings.
- Seed exercises use **fixed, hard-coded GUIDs** so the same exercise has the same ID on every device. *(sync-ready)*
- When an app update changes the seed library, only **missing seeds are added**. Existing exercises, including seeds the user edited, are never overwritten. *(My call.)*

**Workout**
- `StartedAt`, `EndedAt?`, `Notes?`
- At most one workout is "active" (no `EndedAt`) at a time.

**WorkoutSet**
- `WorkoutId`, `ExerciseId`, `Order`, `WeightKg` (decimal, 0.25 kg steps allowed), `Reps`, `IsWarmup`, `CompletedAt`
- Bodyweight exercises: `WeightKg` is the *added* weight (0 = just bodyweight). Body weight itself is not tracked.
- Assisted exercises: `WeightKg` is the assistance (always ≥ 0, no negative weights).

## Metrics (in Repwise.Core)

- **Working sets** = sets with `IsWarmup == false`. All metrics use working sets only.
- **Set score**: one number in kg that combines weight and reps, so sets with different weights and reps can be compared. This is the owner's requirement. Owner's examples: 80 kg × 12 beats 90 kg × 1, and 85 kg × 6 beats 80 kg × 8.
  - Formula, the Epley equation: `score = weight × (1 + reps / 30)`, and for 1 rep `score = weight`. **No rep cap**, so every working set gets a score. The owner's examples give 112 > 90 and 102.0 > 101.3, both in the right order. Brzycki gets the second example wrong (98.7 < 99.3), so it is rejected. Lombardi (`weight × reps^0.10`) also orders both examples correctly; it is the documented alternative.
  - The formula lives in **one function** in Core, so it can be swapped later.
  - In the UI it is called **"score"**, not "1RM". It is a way to compare sets, not a prediction of a max lift.
- **More reps is progression.** This is the owner's requirement: doing 4 pull-ups after 2 last week means getting stronger, and so does 80 kg × 8 after 80 kg × 6. Every exercise type below counts extra reps as progress.
- **Per-exercise progression**, computed per workout. It depends on the exercise's **progression type**:
  - **Weighted** (the default): best set score, heaviest weight, total volume (`Σ weight × reps`). Because the score includes reps, more reps at the same weight raises it. The best set is the one with the highest score.
  - **Bodyweight** (`Equipment = bodyweight`). If a set has added weight of 0, its progress is measured in **reps**. The chart shows the most reps in one working set per workout, and total reps is available as a toggle. Sets with added weight > 0 use the weighted metrics, based on added weight. The chart shows both lines when both kinds of set exist.
  - **Assisted, lower is better** (exercises flagged `LowerIsBetter`, e.g. assisted pull-up/dip machines). `WeightKg` is the assistance. Progress means less assistance for the same reps, or more reps with the same assistance. The chart shows the lowest assistance used for a working set per workout, labeled with its reps, with an inverted axis so "up" still means stronger. Its best set is the one with the lowest assistance, and ties go to more reps. Set score and volume are not computed.
- **Personal records:** a working set is a PR for its exercise if any of these hold:
  - **Weighted:** higher set score than ever, more weight than ever at that rep count, or more reps than ever at that weight.
  - **Bodyweight with no added weight:** more reps in one set than ever.
  - **Assisted:** less assistance than ever at that rep count, or more reps than ever at that assistance.
- **Muscle volume:** weighted set count per muscle = `Σ Factor` over working sets in the period. Example: 3 sets of bench press → Chest 3, Triceps 1.5, Front delts 1.5.
- **Body-part volume:** each working set counts once per body part, with the largest factor among its targets in that body part. For example, 4 squat sets = 4 leg sets, not 8, although squats hit quads, glutes and adductors. Bench press adds 0.5 to Arms. *(Corrected during the build, because summing the muscles double-counted compound lifts. Approved by the owner on 2026-12-18.)*
- **Coverage:** a muscle or body part with 0 weighted sets in the period is flagged "not trained."
- **Weeks start on Monday** (ISO 8601, local time zone).

## Screens

Mobile-first, bottom tab bar, dark theme by default. *(My call: dark suits gyms and saves battery on OLED phones. Easy to change.)*

1. **Workout (home tab)**
   - No active workout: a big "Start workout" button, plus a summary of the last workout.
   - Active workout: the list of exercises done in this session, each showing its sets. "Add exercise" opens the picker.
   - Each exercise card shows "last time: 80 kg × 8, 8, 7" for reference.
   - Logging a set: the **weight is typed in by hand**, in a plain number field with a decimal keyboard and no +/− buttons. This is the owner's requirement. Reps use a number field with +/− buttons. Both are prefilled from the previous set in this session or else the last session's first working set. A big "✓ Log set" button. Toggle for warm-up.
   - Edit or delete a logged set by tapping it.
   - Every logged set is saved to IndexedDB immediately. Reopening the app resumes the active workout.
   - "Finish workout" sets `EndedAt` and shows a short summary: sets per body part, any PRs.
2. **Exercise picker:** search box, "recent" at top, then grouped by body part. Add a custom exercise from here.
3. **History:** workouts list, newest first. Tap to view or edit a past workout (including adding a workout after the fact with a chosen date).
4. **Progress**: pick an exercise to see its **progression over time**, not only its personal best. This is the owner's requirement.
   - A line chart with **one point per workout** where the exercise was done, plotting that session's best set score. Toggles show heaviest weight and total volume instead. PRs are marked on the line but are not the only thing shown.
   - Trend summary: the change versus the previous session and versus 4 and 12 weeks ago (e.g. "+4.5 kg score vs 4 weeks ago").
   - A list of every session, newest first, showing all working sets (e.g. "80×8, 80×8, 82.5×6"), the best set's score, and the change versus the previous session.
   - During logging, each exercise card also shows "last time" and whether today's best set is up, the same, or down. *(My call.)*
5. **Muscles:** period selector (this week, last week, last 4 weeks, custom range).
   - Per body part: weighted sets, the exercises done (e.g. "Chest — 9 sets: bench press, incline bench press, dumbbell flies"), expandable to per-muscle sets.
   - Untrained body parts and muscles are highlighted at the top ("Not trained this week: Calves, Rear delts").
   - For "last 4 weeks": show the average sets per week per muscle.
6. **Settings:** export backup (JSON file download), import backup, manage exercises (edit mappings, archive).

## Backup

- Export: a single JSON file `{ schemaVersion, exportedAt, exercises, workouts, sets }`, including soft-deleted records.
- Import v1: **replace all data**, after a confirmation dialog. *(My call; merge comes with sync.)*

## PWA

- Created from the Blazor WASM PWA template (service worker caches the app shell for offline use).
- Manifest with name "Repwise", icons, `display: standalone`, portrait orientation.
- Inside the app, short instructions on how to "Add to Home Screen," especially for iOS, where it's needed to keep data from being evicted.
- An update prompt when a new service worker version is available.

## Future: Option B (not in v1)

- ASP.NET Core API + database, with a login.
- The client keeps IndexedDB as its local store and syncs changes using `UpdatedAt` / `DeletedAt` (last write wins per record is likely enough for a single user).
- v1 prepares for this by using client GUIDs, timestamps, soft deletes, stable seed IDs, and repository interfaces.

## Left to the builder

- Tailwind integration approach (npm CLI vs. standalone binary, wired into the MSBuild build).
- IndexedDB access: hand-written JS module or a small library (e.g. Dexie). Keep it behind the Core interfaces.
- Chart rendering: lightweight JS library via interop, or hand-rolled SVG.
- Exact seed exercise list and mappings (about 40 common gym exercises across all body parts).
- Hosting target for static deployment, and the icon artwork.
- Component structure and styling details within the screens above.
