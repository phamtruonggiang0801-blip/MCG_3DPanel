# Detail annotation: automatic dimensions and part notes

Approved by the engineer 2026-12-22 (chat). Supersedes the "dimensions, notes" non-goal of
`2026-11-16-detail-drawing-design.md` for the items below only.

## Intent

Dimensions and part notes are what a drafter still adds by hand after the tool has drawn a Detail Plan / Detail View /
Section. Measured on 5 finished hand drawings (1392 dimensions on the detail sheets): 380 on plans/views (median 14 per
view), 249 on sections (median 3 per section), 624 on loose fabrication parts, 139 unassigned.

## Goals

- **Section:** one horizontal chain above the view: Top Plate edge (the side with the HP), HP / first web that is cut, then
  the ends of the plates seen behind. Brackets, flat bars and closing plates in between are skipped, as on the hand
  drawings. A text that does not fit goes to the next row.
- **Detail Plan / View:** Top Plate edge to the nearest parallel HP / FB / bracket (within 100 mm) and closing plate
  (within 200 mm). The HP is measured to its flat back.
- A value already given on the plan is shown in brackets in the section, e.g. `(60)`.
- **Notes**, each one AutoCAD Mechanical Leader Note (AMNOTE, `AMDTNOTE`, made through COM, scale 10) as in the hand
  drawings, not Leader + MText; Update Details replaces the old two-piece notes in place. Once per kind of plate per view: `BKT. 'OB1'`, `FB 80x6`, `FACE PLATE`,
  `CLOSING PLATE` + newline + `457x374x10.0`. Text comes from the 3D data. Sections get only bracket notes: the
  hand drawings note the FB on 5 of the 45 sections that show one.
- Style as the hand drawings: dimension style `AM_ISO`, layer `Mechanical-AM_5`, DIMSCALE 10, note text h 30 colour 2.
- Drawn in Model Space, outside the block, when the view is placed, so the user can drag or erase them.
- **Update Details** touches only what the tool made: keeps a position the user dragged, does not redraw what the user
  erased, never touches what the user drew.

## Non-goals

Loose fabrication parts (own stage, later); fittings, bolts and radii; `SEE GE1`, `H-D35-...` notes; `thk_sym`.

## Approaches

1. **By plate type from the 3D data (chosen):** knows which line is the deck edge and which is a web.
2. Every line on the view: easier, but far too many useless values.
3. The user picks the plates: accurate, but no longer automatic.

## Changed after approval, on evidence

The approved text also asked for Flange / Face Plate edge to web, web to deck edge, and plate to the nearest parallel web on
plans. Tried on the 5 panels: about 150 such dimensions, none of them on the hand drawings. They are left out.

## Added 2026-12-23 (open items of the test report)

- Section: a plate near the deck edge that is seen but not cut is measured too (HP to its back, closing plate to its far
  face, FB end), within the same limits as on the plan. If only a closing plate is seen first, one dimension goes to the
  farthest web end.
- Section whose two ends are both break lines: HP, cut or seen, to the nearest cut web. Before, it had no dimension.
- Section: edge of a deck opening to the FB end (e.g. 73).
- Detail Plan: HP end past the back of the crossing HP, 10-30 mm (the hand "15" / "21").
- Section marks of nearly coincident cuts: the second mark moves outward in 20 mm steps until its box is clear.

## Calls made by the builder

- Only plates parallel or square to the view are dimensioned; a skewed plate is not.
- A Top Plate edge that lies on the border of the view is not a real edge and is not dimensioned: the frame has to be drawn a
  little outside the deck.
- A bracket note needs the bracket code in the 3D file, stored since 2026-12-22. Older 3D files must be built again first.
- Notes on a plan stand outside the band used by the section marks (360 mm beside the view).

- Details drawn before this feature have no list of generated annotation, so Update adds nothing to them (they may
  already carry hand dimensions).
- A view moved on its own, without its annotation: Update brings the annotation back beside the view.
- A copied view is not annotated by Update: its annotation belongs to the original reference.
- Detail View at scale s: DIMLFAC = 1/s, so the value is the real length.
- Annotation carries its own XData app `MCG3D_ANN` (not `MCG3D_DETAIL`, whose texts are taken as DET labels).
- If annotation fails, the view is still drawn and the status says so.

## Acceptance

Share of the hand dimensions the tool also gives, and number of tool dimensions with no hand counterpart, measured on
the 5 panels and reported as is.
