# Repwise — Exercise Variations

Date: 2026-12-20. Extends [the Repwise design](2026-12-18-repwise-design.md) and everything built on it. All of that still holds unless this document changes it.

## Intent

One movement, such as a Hammer Curl, is done in many ways: Dumbbell Hammer Curl, Single Arm Dumbbell Hammer Curl, Rope Cable Hammer Curl, Single Arm Cable Hammer Curl, Single Arm Rope Cable Hammer Curl, Multi-Grip Bar Hammer Curl. Today the owner has to create each of these as a separate exercise, one at a time, and set the same muscles again every time.

The owner wants to:

- **Create a movement once with all the variations they use, in one go.** Variation names follow the pattern **[Single Arm] [Attachment] [Equipment] [Exercise]**. Only Cable equipment takes an attachment.
- **Keep tracking progress per variation.** 20 kg on a dumbbell isn't 20 kg on a cable rope, so each variation stays its own exercise with its own history, PRs and suggested weights. (Owner's decision.)
- **Find the variations under their movement.** When building a plan, searching "Hammer Curl" should show which Hammer Curl variations exist.

## Goals

- A new stored record, **exercise family** (the movement: "Hammer Curl"), which holds the name and the muscles trained.
- An **exercise** becomes a variation of a family: family + equipment + optional cable attachment + single-arm flag. Its name is built from those parts.
- One screen to create a family and pick its variations, all saved at once. The same screen edits a family: rename it, change its muscles, add variations, archive variations.
- The exercise picker (plans, workouts, focus view) shows variations grouped under their family, and search matches family names as well as variation names.
- The built-in library is rebuilt as families (list below). All existing exercise IDs are kept, so logged history, plans and routines stay intact.
- A migration moves existing data, built-in and custom, into families automatically on app start, and also after an older backup is restored.

## Non-goals

- Combined progress across a family (one Hammer Curl progress line). Progress stays per variation.
- Muscles that differ per variation. A family has one set of muscles and all its variations share it.
- Owner-defined equipment or attachment types. Both are fixed lists in code (see Decisions).
- Free-form variation names. Names are always generated from the parts. Migrated custom exercises are the one exception (see Migration).
- Changes to logging, metrics, PRs, plans, routines or the Progress tab beyond showing the new names.
- Grip, stance, incline angle or tempo as variation parts.

## Anti-goals

- Losing or splitting any logged set, plan entry or routine because of the migration.
- A variation's name changing silently while the owner is mid-workout. Renames happen at migration or when the owner saves the family.
- The picker taking more taps for exercises the owner uses often (Recent stays first, and shows full variation names).
- Two exercises with the same name.

## Constraints found in the code

- Every set (`WorkoutSet.ExerciseId`), plan (`WorkoutPlan.ExerciseIds`), workout (`Workout.ExerciseIds`, `PlannedExerciseIds`) and metric is keyed by exercise ID. Variations therefore **are** exercises, and their IDs must never change.
- Seed IDs are fixed forever, and `EnsureSeededAsync` never overwrites stored records. Renaming or regrouping built-in exercises on devices that already have the app needs an explicit migration step.
- IndexedDB records are serialized by Blazor JS interop with default System.Text.Json, so **enums are stored as numbers**. New `Equipment` values must be appended at the end of the enum, and existing values must never be reordered. (Backups use string enums, so they are unaffected.)
- Adding a store needs `DB_VERSION` 4 in `wwwroot/js/db.js`, the store in `STORES`, and a new parameter in `replaceAll` / `IRecordStore.ReplaceAllAsync`.
- Backups are schema 3 today. Older files must keep restoring.
- `Exercise.ProgressionType` depends on `Equipment` and `LowerIsBetter`.

## Approaches

1. **New family record (chosen).** A stored `ExerciseFamily` with the name and muscles. Each exercise gets a `FamilyId` and its parts. Variations keep a synced copy of the family's muscles, so every metric keeps reading `Exercise.Targets` unchanged. You rename or change muscles in one place, and groups can't drift. Costs a new store and a backup schema bump.
2. **No new record, group by a shared base-name string on each exercise.** Cheaper, with no store or schema change. But no single place to rename the family or change its muscles, and a typo quietly splits a group.
3. **Parent exercise with child exercises (self-reference).** Rejected: every part of the app assumes an exercise can be logged, and the parent couldn't be.

The owner picked 1.

## Design

### Data

```
ExerciseFamily : Entity           // new store "families"
  Name            string          // "Hammer Curl"
  Targets         MuscleTarget[]  // the muscles, shared by all variations
  IsCustom        bool

Exercise : Entity                 // existing store "exercises"; a variation
  FamilyId        Guid?           // null only before migration
  Equipment       Equipment
  Attachment      Attachment?     // only when Equipment == Cable
  SingleArm       bool
  Name            string          // stored; generated from the parts (see Naming)
  Targets         MuscleTarget[]  // copy of the family's, rewritten whenever the family is saved
  LowerIsBetter   bool            // kept for compatibility; true exactly when Equipment == AssistedMachine
  IsCustom, IsArchived            // unchanged
```

`ProgressionType`: `AssistedMachine` (or `LowerIsBetter`) → Assisted, `Bodyweight` → Bodyweight, everything else → Weighted.

Within a family, the combination (Equipment, Attachment, SingleArm) is unique. Family names are unique (case-insensitive), and so are exercise names across the whole library.

### Equipment (fixed enum; append new values, never reorder)

| Enum value | Shown as | Word in the name | Single arm allowed | Status |
|---|---|---|---|---|
| Barbell | Barbell | Barbell | no | existing |
| Dumbbell | Dumbbell | Dumbbell | yes | existing |
| Machine | Machine | Machine | yes | existing |
| Cable | Cable | Cable | yes | existing |
| Bodyweight | Bodyweight | *(left out)* | yes | existing |
| Other | Other | *(left out)* | yes | existing |
| EzBar | EZ Bar | EZ Bar | no | new |
| MultiGripBar | Multi-Grip Bar | Multi-Grip Bar | no | new |
| TrapBar | Trap Bar | Trap Bar | no | new |
| SmithMachine | Smith Machine | Smith Machine | no | new |
| Kettlebell | Kettlebell | Kettlebell | yes | new |
| ResistanceBand | Resistance Band | Resistance Band | yes | new |
| AssistedMachine | Assisted Machine | Assisted | no | new; replaces the "lower is better" checkbox |

UI order: Barbell, EZ Bar, Multi-Grip Bar, Trap Bar, Smith Machine, Dumbbell, Kettlebell, Cable, Machine, Assisted Machine, Resistance Band, Bodyweight, Other.

### Cable attachments (fixed enum, Cable only)

| Enum value | Shown as / word in the name |
|---|---|
| *(none)* | "Handle / none". Left out of the name, as in "Single Arm Cable Hammer Curl" |
| Rope | Rope |
| StraightBar | Straight Bar |
| EzBar | EZ Bar |
| VBar | V-Bar |
| LatBar | Lat Bar |
| Cuff | Cuff |
| Other | Other. Left out of the name, like Other equipment |

### Naming

`[Single Arm | Single Leg] [Attachment] [Equipment word] [Family name]`, skipping empty parts and joining them with single spaces.

- "Single Leg" is used when the family's first primary muscle belongs to the Legs body part (`MuscleGroups.BodyPartOf`). Otherwise "Single Arm".
- Examples: Dumbbell Hammer Curl · Single Arm Rope Cable Hammer Curl · Multi-Grip Bar Hammer Curl · Pull-Up (bodyweight) · Assisted Pull-Up · Single Leg Machine Leg Press.
- A pure function in Core (`VariationName.For(family, equipment, attachment, singleArm)`) so it is unit-tested and shared by the edit screen, the seeds and the migration.
- Because "Other" (equipment or attachment) is left out of the name, it can produce the same name as another variation in the family; the duplicate-name check refuses it.
- Names are stored. Saving a family regenerates the names of all its variations. A rename is blocked when a regenerated name would collide with another exercise.

### Create / edit screen

Routes: `/settings/families/new` and `/settings/families/{id}`. The old `/settings/exercises/{id}` route redirects to the variation's family.

```
‹ Settings
New exercise
Name            [ Hammer Curl                 ]
Muscles trained  Biceps    Primary   ✕
                 Forearms  Secondary ✕
                 + Add muscle

Variations
  Equipment   [Cable ▾]  Attachment [Rope ▾]   [ ] Single arm   [+ Add]
  ─────────────────────────────────────────────
  Dumbbell Hammer Curl                    ✕
  Single Arm Dumbbell Hammer Curl         ✕
  Rope Cable Hammer Curl                  ✕
  Single Arm Cable Hammer Curl            ✕
  Single Arm Rope Cable Hammer Curl       ✕
  Multi-Grip Bar Hammer Curl              ✕

[ Save ]
```

- The adder row: pick the equipment. The attachment picker appears only for Cable. The single-arm checkbox appears only where it's allowed. "+ Add" adds the generated name to the list, and duplicates are refused with a message. Names in the list update live while the family name is typed.
- At least one variation and at least one primary muscle are required. Save writes the family and every variation together (`PutMany`).
- Every variation has one **Remove** button; there is no Archive button (owner's decision, 2026-12-20). On Save, a removed variation with logged sets or plan references (or one that was already archived) is archived, so its history stays visible; one with no history is deleted (soft delete); an unsaved new row is just dropped. Archived variations are not listed on the edit screen. Adding a variation whose parts match a removed one brings that one back (same id, history linked) instead of creating a new one.
- An existing variation's parts can't be changed after creation (it would silently rewrite what past sets meant). The owner adds a new variation instead.
- Settings → Exercises lists families (with a variation count). "+ New exercise" opens the new-family screen.

### Picker

- **Search:** a family matches when its name or any of its variation names contains the query. A matched family shows as a header with its variations underneath: all of them when the family name matched, otherwise only the variations that matched.
- **Browse (empty search):** Recent first (full variation names, unchanged). Then families grouped by body part. A family with one active variation shows as a single row that picks it directly. A family with more is collapsed and expands on tap to list its variations.
- Archived variations are hidden. A family with no active variations is hidden.
- "+ Add custom exercise" opens the new-family screen, as today.

### Migration (runs on every start, idempotent)

`EnsureSeededAsync` becomes `EnsureCatalogAsync`:

1. Add seed families that aren't stored yet.
2. For each stored exercise with `FamilyId == null`:
   - **Built-in (ID in the seed list):** set FamilyId, Equipment, Attachment, SingleArm and Name from the new seed entry. Keep IsArchived and DeletedAt. LowerIsBetter follows Equipment.
   - **Custom:** create a custom family named after the exercise, with the exercise's muscles. The exercise joins it with its Equipment (or `AssistedMachine` when LowerIsBetter was set), no attachment and SingleArm false. **It keeps its current name** until the owner saves its family. If the name equals a seed family or seed variation name, " (custom)" is appended to both the family and the exercise name.
3. **Family muscles for seeded families:** use the seed definition, unless a stored built-in exercise of that family has muscles that differ from its old seed definition (the owner edited them). In that case use the first such exercise's muscles, by seed order. Then write the family's muscles to every variation.
4. Add seed variations that aren't stored yet (new IDs).
5. Write families first, then exercises. If the app stops halfway, the next start finishes the job, because every step skips what is already done.

`BackupService.ImportAsync` runs the same catalog step after restoring a schema 1–3 file.

### Storage and backup

- `StoreNames.Families = "families"`, `db.js` `DB_VERSION = 4` and the store added to `STORES` and `replaceAll`.
- `IExerciseFamilyRepository` (GetAll / Get / Save, plus a save that writes a family together with its variations).
- Backup schema 4 adds `Families`. Files of version 1–3 still restore (families come from the migration). The schema-4 validator requires `Families`.

## Seed library

Built-in exercises stay as they are, with their IDs, and get new names; ← marks the old name. Everything else is new and gets a new fixed GUID. Muscles: **P** = primary (1.0), s = secondary (0.5).

### Chest

| Family | Muscles | Variations |
|---|---|---|
| Bench Press | **Chest**, s Triceps, s Front delts | Barbell Bench Press ← Bench Press · Dumbbell Bench Press · Smith Machine Bench Press *(new)* |
| Incline Bench Press | **Chest**, s Front delts, s Triceps | Barbell Incline Bench Press ← Incline Bench Press · Dumbbell Incline Bench Press ← Incline Dumbbell Press · Smith Machine Incline Bench Press *(new)* |
| Chest Press | **Chest**, s Triceps, s Front delts | Machine Chest Press ← Chest Press Machine · Cable Chest Press · Single Arm Cable Chest Press *(new)* |
| Incline Chest Press | **Chest**, s Front delts, s Triceps | Machine Incline Chest Press ← Incline Chest Press |
| Fly | **Chest** | Dumbbell Fly · Cable Fly ← Cable Crossover · Single Arm Cable Fly *(new)* · Machine Fly *(new)* |
| Push-Up | **Chest**, s Triceps, s Front delts | Push-Up |
| Dip | **Chest**, s Triceps, s Front delts | Dip · Assisted Dip *(was Machine + lower is better)* |

### Back

| Family | Muscles | Variations |
|---|---|---|
| Pull-Up | **Lats**, s Biceps, s Upper back | Pull-Up · Assisted Pull-Up |
| Chin-Up | **Lats**, s Biceps | Chin-Up · Assisted Chin-Up *(new)* |
| Lat Pulldown | **Lats**, s Biceps, s Upper back | Cable Lat Pulldown ← Lat Pulldown · V-Bar Cable Lat Pulldown *(new)* · Single Arm Cable Lat Pulldown *(new)* · Machine Lat Pulldown *(new)* |
| Row | **Upper back**, **Lats**, s Biceps, s Rear delts | Barbell Row · Dumbbell Row · Single Arm Dumbbell Row *(new)* |
| Seated Row | **Upper back**, s Lats, s Biceps | Cable Seated Row ← Seated Cable Row · V-Bar Cable Seated Row *(new)* · Single Arm Cable Seated Row *(new)* · Machine Seated Row *(new)* |
| Face Pull | **Rear delts**, s Upper back | Rope Cable Face Pull ← Face Pull |
| Shrug | **Traps**, s Forearms | Dumbbell Shrug ← Shrug · Barbell Shrug *(new)* · Trap Bar Shrug *(new)* · Smith Machine Shrug *(new)* |
| Deadlift | **Lower back**, s Glutes, s Hamstrings, s Traps, s Forearms | Barbell Deadlift ← Deadlift · Trap Bar Deadlift *(new)* |
| Back Extension | **Lower back**, s Glutes, s Hamstrings | Back Extension |

### Shoulders

| Family | Muscles | Variations |
|---|---|---|
| Shoulder Press | **Front delts**, s Triceps, s Side delts | Barbell Shoulder Press ← Overhead Press · Dumbbell Shoulder Press · Machine Shoulder Press ← Shoulder Press Machine · Smith Machine Shoulder Press *(new)* · Single Arm Dumbbell Shoulder Press *(new)* |
| Lateral Raise | **Side delts** | Dumbbell Lateral Raise ← Lateral Raise · Single Arm Dumbbell Lateral Raise *(new)* · Cable Lateral Raise *(new)* · Single Arm Cable Lateral Raise *(new)* · Machine Lateral Raise *(new)* |
| Rear Delt Fly | **Rear delts**, s Upper back | Dumbbell Rear Delt Fly ← Rear Delt Fly · Cable Rear Delt Fly *(new)* · Machine Rear Delt Fly *(new)* |
| Upright Row | **Side delts**, s Traps, s Front delts | Barbell Upright Row · EZ Bar Upright Row *(new)* · Straight Bar Cable Upright Row *(new)* |

### Arms

| Family | Muscles | Variations |
|---|---|---|
| Biceps Curl | **Biceps**, s Forearms | Dumbbell Biceps Curl ← Biceps Curl · Barbell Biceps Curl ← Barbell Curl · EZ Bar Biceps Curl *(new)* · Single Arm Dumbbell Biceps Curl *(new)* · Straight Bar Cable Biceps Curl *(new)* · EZ Bar Cable Biceps Curl *(new)* · Single Arm Cable Biceps Curl *(new)* · Machine Biceps Curl *(new)* |
| Hammer Curl | **Biceps**, s Forearms | Dumbbell Hammer Curl ← Hammer Curl · Single Arm Dumbbell Hammer Curl *(new)* · Rope Cable Hammer Curl ← Cable Hammer Curl · Single Arm Cable Hammer Curl *(new)* · Single Arm Rope Cable Hammer Curl *(new)* · Multi-Grip Bar Hammer Curl *(new)* |
| Bayesian Curl | **Biceps** | Cable Bayesian Curl ← Bayesian Curl |
| Preacher Curl *(new)* | **Biceps** | EZ Bar Preacher Curl · Dumbbell Preacher Curl · Single Arm Dumbbell Preacher Curl · Machine Preacher Curl |
| Triceps Pushdown | **Triceps** | Cable Triceps Pushdown ← Triceps Pushdown · Rope Cable Triceps Pushdown *(new)* · Straight Bar Cable Triceps Pushdown *(new)* · V-Bar Cable Triceps Pushdown *(new)* · Single Arm Cable Triceps Pushdown *(new)* |
| Overhead Triceps Extension | **Triceps** | Dumbbell Overhead Triceps Extension ← Overhead Triceps Extension · Cable Overhead Triceps Extension ← Overhead Cable Triceps Extension · Rope Cable Overhead Triceps Extension *(new)* · Single Arm Dumbbell Overhead Triceps Extension *(new)* · EZ Bar Overhead Triceps Extension *(new)* |
| Skull Crusher | **Triceps** | Barbell Skull Crusher ← Skull Crusher · EZ Bar Skull Crusher *(new)* · Dumbbell Skull Crusher *(new)* |
| Wrist Curl | **Forearms** | Dumbbell Wrist Curl ← Wrist Curl · Cable Wrist Curl · Barbell Wrist Curl *(new)* |

### Legs

| Family | Muscles | Variations |
|---|---|---|
| Squat | **Quads**, s Glutes, s Adductors, s Lower back | Barbell Squat ← Squat · Smith Machine Squat *(new)* |
| Front Squat | **Quads**, s Glutes, s Abs | Barbell Front Squat ← Front Squat |
| Goblet Squat *(new)* | **Quads**, s Glutes | Dumbbell Goblet Squat · Kettlebell Goblet Squat |
| Leg Press | **Quads**, s Glutes, s Adductors | Machine Leg Press ← Leg Press · Single Leg Machine Leg Press *(new)* |
| Bulgarian Split Squat | **Quads**, s Glutes | Dumbbell Bulgarian Split Squat ← Bulgarian Split Squat · Bulgarian Split Squat *(bodyweight, new)* · Smith Machine Bulgarian Split Squat *(new)* |
| Leg Extension | **Quads** | Machine Leg Extension ← Leg Extension · Single Leg Machine Leg Extension *(new)* |
| Romanian Deadlift | **Hamstrings**, s Glutes, s Lower back | Barbell Romanian Deadlift ← Romanian Deadlift · Dumbbell Romanian Deadlift *(new)* |
| Leg Curl | **Hamstrings** | Machine Leg Curl ← Leg Curl · Single Leg Machine Leg Curl *(new)* |
| Hip Thrust | **Glutes**, s Hamstrings | Barbell Hip Thrust ← Hip Thrust · Machine Hip Thrust *(new)* · Smith Machine Hip Thrust *(new)* |
| Hip Adduction | **Adductors** | Machine Hip Adduction ← Adductor Machine · Cuff Cable Hip Adduction *(new)* |
| Calf Raise | **Calves** | Machine Calf Raise ← Calf Raise · Smith Machine Calf Raise *(new)* · Single Leg Dumbbell Calf Raise *(new)* |

### Core

| Family | Muscles | Variations |
|---|---|---|
| Plank | **Abs**, s Obliques | Plank |
| Hanging Leg Raise | **Abs**, s Obliques | Hanging Leg Raise |
| Crunch | **Abs** | Rope Cable Crunch ← Cable Crunch · Crunch *(bodyweight, new)* · Machine Crunch *(new)* |
| Russian Twist | **Obliques**, s Abs | Russian Twist · Dumbbell Russian Twist *(new)* · Kettlebell Russian Twist *(new)* |

Totals: 43 families (2 of them new), 54 existing variations (all kept by ID) and 69 new ones.

## Decisions made without the owner (check these)

1. **Equipment and attachments are fixed lists in code**, not owner-editable. They drive naming and progression rules, and the lists above cover the owner's examples.
2. **"Assisted Machine" becomes equipment** and replaces the "lower is better" checkbox. This lets Dip and Assisted Dip share a family.
3. **"Single Leg" instead of "Single Arm"** for leg families.
4. **No attachment means a single handle**, and it's left out of the name (matching "Single Arm Cable Hammer Curl").
5. **Existing cable seeds keep no attachment**, except where the exercise implies one: Face Pull → Rope, Cable Hammer Curl → Rope (matching the owner's list), Cable Crunch → Rope.
6. **Row merges Barbell Row and Dumbbell Row** with Upper back *and* Lats as primary. Dumbbell Row's muscles change slightly (Upper back becomes primary, Rear delts secondary is added), which changes past muscle-volume numbers for it a little.
7. **Renames of built-in exercises**, for example Overhead Press → Barbell Shoulder Press and Cable Crossover → Cable Fly. History is unaffected; only the label changes.
8. **A variation's parts are fixed after creation.** To change one, add a new variation and archive the old one.

## Left to the builder

- New GUIDs for the new seed families and variations (literal, fixed forever).
- Exact component split of the family edit screen and the picker's expand/collapse.
- Test coverage: naming function, migration (built-in, custom, name collision, edited muscles, half-finished run), backup v3 → v4 restore, picker search and grouping, family save syncing names and muscles.
