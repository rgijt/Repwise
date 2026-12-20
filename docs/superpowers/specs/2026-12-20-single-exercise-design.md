# Repwise — Exercises without variations

Date: 2026-12-20. Changes the "Create / edit screen" of [exercise variations](2026-12-20-exercise-variations-design.md).

## Intent

Some exercises are just one thing (Hanging Leg Raises): no equipment, no variations. Saving a new exercise required at least one variation, and the only way around it (Equipment = Bodyweight, then Add) was hidden.

## Design (approved by the owner)

- Creating a **new** exercise with an empty variation list saves it as one variation named exactly like the exercise, with Equipment = Bodyweight (reps-based progress, optional added weight). Owner: "for now keep it with body weight".
- While the list is empty on a new exercise, a hint under it says: `No variations: saves as just “{name}” (bodyweight).`
- Editing an **existing** exercise is unchanged: removing every variation still gives "Add at least one variation." (my call: silently adding a bodyweight variation to an existing family would be surprising).

## Approaches

- Auto-create a Bodyweight variation on save (chosen).
- Weight-tracked ("Other") single exercise: offered, owner chose bodyweight for now.
