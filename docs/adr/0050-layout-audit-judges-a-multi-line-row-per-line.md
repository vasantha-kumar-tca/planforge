# 0050. The layout audit judges a multi-line row per line, and skips rows nobody can see

- **Status**: Accepted
- **Date**: 2026-12-08
- **Extends**: [ADR 0036](0036-layout-audit-of-built-screens-in-a-real-browser.md) (check C4,
  "one centre line per row")

## Context

Check C4 of the browser layout audit takes every visible direct child of a `tr`, `[role="row"]`
or `[data-row]` and fails when their vertical centres differ by more than 1 px. That is right for
a table row, which is one line.

Below 600 px (the plan tree below 1024 px) the data tables reflow on purpose: each row becomes a
CSS grid of two lines, for example the project name over its facts with the actions centred on
the right ([project-table.component.scss](../../src/web/src/app/features/projects/components/project-table/project-table.component.scss)).
The spec asks for exactly that. C4 then compares the first line with the second and fails by
about 12 to 24 px on every row, so the audit can never pass at 390 px. Two smaller gaps:

- The header row of those tables is visually hidden (`clip-path: inset(50%)`, 1 × 1 px), but
  `getBoundingClientRect` ignores the clip, so C4 still measures a row nobody sees.
- A cell with `display: contents` (the Blueprint "Technology" cell) has no box, so the link and
  chip it lays out are not measured at all.

The check must stay strict: a cell that is 2 px off on its line must still fail.

## Decision

We change what C4 measures, in `.claude/tools/preview-shots/` only:

1. **Rows nobody sees are skipped.** A row is not measured when it, or an ancestor, is visually
   hidden: a box of at most 1 × 1 px whose `clip-path` is not `none` or whose `overflow` is
   `hidden`.
2. **Cells are the boxes the row lays out.** The cells of a row are its visible direct children;
   a child with `display: contents` is replaced by its own children (recursively), and a child of
   at most 1 × 1 px is not a cell.
3. **A one-line row is judged as today:** all cell centres within 1 px of each other.
4. **A multi-line row is judged per line.** A row is multi-line when its computed `display` is
   `grid` or `inline-grid` and its computed `grid-template-rows` resolves to two or more tracks.
   The snapshot turns the tracks into bands (content-box top, track sizes, `row-gap`, and the
   `align-content` offset: `normal`, `start`, `stretch` = 0; `center` = half the free space;
   `end` = all of it; any other value makes the row count as one-line, the strict reading).
   Each cell's band is the run of tracks its box overlaps by more than 1 px. A cell fails when
   its centre is more than 1 px from the centre of its band, or when it overlaps no track.

The pure logic (bands, grouping, verdict) lives in `audit-checks.mjs` and is unit tested with
`node --test`; `audit-app.mjs` only reads the numbers in the page.

## Alternatives considered

- **Skip C4 below 600 px.** Simple, but real misalignment in the phone layout would never be
  caught, and the phone layout is what the demo shows on a narrow window.
- **Markup opt-in** (`data-row-line="1"` on each cell). Precise, but it puts audit-only
  attributes on every reflowing table and breaks silently when a template forgets them.
- **Compare only cells whose boxes overlap vertically.** A cell spanning both lines overlaps
  both, so the false failures stay.

## Consequences

- Positive: the audit can pass at 390 px without hiding a real defect; a lone cell (a spanning
  checkbox, a chip) is now checked against its band, which the old pairwise rule never did;
  `display: contents` cells are measured.
- Negative: the check reads more computed style (`grid-template-rows`, `row-gap`,
  `align-content`, padding, border). A grid row that uses an unusual `align-content` is judged
  as one line and may fail; the fix is to use `center` or `start`.
- Enforcement: `node --test` cases for each rule above in the preview-shots folder, and both
  audit passes (Pass A and `AUDIT_RUNNING=1`) in the `Checks:` of any UI change.
