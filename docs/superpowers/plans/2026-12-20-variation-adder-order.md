# Variation Adder Order Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Show the variation adder as a fixed stack in name order (Single arm, Attachment, Equipment, Add) with no controls appearing or disappearing.

**Architecture:** Markup and two small event handlers in `FamilyEdit.razor`; no Core changes.

**Tech Stack:** Blazor WASM, Tailwind, bUnit.

**Spec:** `docs/superpowers/specs/2026-12-20-variation-adder-order-design.md`

## Global Constraints

- Test IDs stay: `var-single`, `var-attachment`, `var-equipment`, `add-variation`.
- Add button text: `+ Add {VariationName.For(...)}` for the current selection.
- Picking a non-null attachment sets equipment to Cable; picking non-Cable equipment resets attachment to null; single arm is disabled and unticked when `!EquipmentInfo.AllowsSingleArm(equipment)`.

## Review Focus

1. Ticking single arm, then picking Barbell: checkbox unticked and disabled; Add adds "Barbell …" not "Single Arm Barbell …".
2. Picking Rope while equipment is Dumbbell: equipment shows Cable, Add says "Rope Cable …".

---

### Task 1: Reordered adder

**Files:**
- Modify: `src/Repwise.Web/Pages/FamilyEdit.razor` (adder block and `EquipmentChanged`; add `AttachmentChanged`)
- Test: `tests/Repwise.Tests/Web/FamilyEditTests.cs`

- [ ] **Step 1: Update/add failing tests**
  - `Adder_ControlsAlwaysShown_InNameOrder`: `var-single`, `var-attachment`, `var-equipment`, `add-variation` all present for Barbell; their document order is single → attachment → equipment → add.
  - Replace `AttachmentPicker_OnlyForCable` with `PickingAttachment_SwitchesEquipmentToCable` (Dumbbell → pick Rope → `var-equipment` value "Cable") and `PickingNonCableEquipment_ResetsAttachment` (Rope → pick Dumbbell → attachment value "").
  - Replace `SingleArmBox_HiddenForBarbell` with `SingleArmBox_DisabledAndUntickedForBarbell` (tick on Dumbbell, pick Barbell → `disabled` attribute present, not checked).
  - `AddButton_NamesTheVariation`: name "Hammer Curl", single ticked, Rope → button text "+ Add Single Arm Rope Cable Hammer Curl".
- [ ] **Step 2: Run `dotnet test Repwise.slnx --filter FullyQualifiedName~FamilyEditTests`** → new tests FAIL.
- [ ] **Step 3: Implement** the stack per the spec sketch (each control on its own labelled line, full-width Add button).
- [ ] **Step 4: Run the full suite** `dotnet test Repwise.slnx` → all pass.
- [ ] **Step 5: Commit** — `feat: variation adder in name order`
