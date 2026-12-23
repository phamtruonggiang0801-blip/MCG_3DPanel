# Detail Annotation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Dimensions and part notes drawn automatically on Detail Plan / View / Section and kept by Update Details.

**Architecture:** Pure rules (`Services/Detail`) turn the typed cut result into a list of dimensions and notes with stable
keys; `Commands/Detail/DetailAnnotator.cs` draws them and reconciles them on Update.

**Tech Stack:** .NET 8, AutoCAD 2026 API, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-22-detail-annotation-design.md`

## Global Constraints

- Pure files use no `Autodesk.*`. UTF-8, CRLF. No commits unless the user asks.
- Style `AM_ISO`, layer `Mechanical-AM_5`, DIMSCALE 10, note text h 30 colour 2.

## Review Focus

- Region cuts a plate: the cut end at the view border must not be dimensioned as a plate end.
- User erased / dragged a dimension, then Update: stays erased / stays where it is.
- View drawn before this feature, or a copied view: Update adds nothing.
- Skewed plates: no horizontal/vertical dimension pretending to be the distance.
- Drawing without style `AM_ISO`: current style is used, no failure.

### Task 1: Typed input
`AnnInput` / `AnnPart` in `Services/Detail/AnnInput.cs`; `SectionResult.Parts` (Handle, Type, Code, Length, Width,
Height); `SolidItem.Code`. Check on real panels through a temporary JSON dump.

### Task 2: Dimension rules
`DetailDimRules.Section(AnnInput)` / `.Plan(AnnInput)` -> `List<AnnDim>` (`Key, A, B, Vertical, LineAt, Reference`).
Tests in `DetailDimRulesTests.cs`. Values tuned against the hand drawings offline.

### Task 3: Note rules
`DetailNoteRules.Notes(AnnInput)` -> `List<AnnNote>` (`Key, Text, Head, Elbow, Left`). Tests in `DetailNoteRulesTests.cs`.

### Task 4: Draw
`DetailAnnotator.Draw(tr, br, input, rec)` called after `Place` in Create and CreateSection.

### Task 5: Update
`AnnUpdateRules.Plan(known, live, wanted)` -> keep / move / add / erase per key, tests in `AnnUpdateRulesTests.cs`;
`DetailAnnotator.Update` called after each rebuild.

### Task 6: Verify
Full suite, build, redraw the 5 panels, compare with the hand drawings, Update with dragged + erased items.
