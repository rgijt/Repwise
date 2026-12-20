# Repwise — Variation adder in name order

Date: 2026-12-20. Changes the "Create / edit screen" of [exercise variations](2026-12-20-exercise-variations-design.md); everything else there still holds.

## Intent

The owner found the variation adder slow: the attachment dropdown and the single-arm checkbox appeared and disappeared next to the equipment dropdown, so the controls moved while building a variation. They asked for the same controls in a better order, not a new design.

## Design (approved by the owner)

The adder becomes a fixed, labelled stack in the order of the name pattern **[Single Arm] [Attachment] [Equipment]**, then a full-width Add button that names what it adds:

```
Attachment     [ Handle / none ▾ ]
Equipment      [ Cable ▾ ]
Single arm     [ ]                     (label "Single leg" for leg families)
[ + Add Single Arm Rope Cable Hammer Curl ]
```

- Every control is always rendered; nothing appears or disappears.
- Owner follow-up: the Single arm checkbox sits underneath the Equipment dropdown.
- Picking an attachment (not "Handle / none") sets Equipment to Cable.
- Picking any equipment other than Cable resets Attachment to "Handle / none".
- Picking equipment that can't be single arm (Barbell, EZ Bar, …) unticks Single arm. Ticking Single arm while such equipment is selected switches Equipment to Dumbbell. (Changed during the build from "disabled": the screen starts on Barbell, so a disabled checkbox blocked the first step of the top-to-bottom order.)
- The Add button text is `+ Add {generated name}`; it updates live with the family name, attachment, equipment and single arm.
- Unchanged: test IDs, naming, duplicate checks, the variation list, saving.

## Approaches

- Reorder the existing controls (chosen by the owner).
- A tick grid of equipment × both/single arm, and chip-based builders, were offered and not chosen.

## Not changing

Anything outside the adder block of `FamilyEdit.razor`.
