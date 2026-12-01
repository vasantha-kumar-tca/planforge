---
name: craft-visual-design
description: Craft and verify visual design for HTML previews and visual directions (tokens, hierarchy, restraint, quality bar, screenshots). Use for any layout or visual work.
context: fork
agent: ux-designer
---

Adapted from https://github.com/anthropics/skills@e4bb5d960d87126ff3b3a8af1a104b7db67560ba (skills/frontend-design/SKILL.md), Apache-2.0. Changed by ReqMapper: trimmed and restated for an enterprise Angular tool.

# Craft visual design

## Task

$ARGUMENTS

## Steps

1. **Tokens first**: 4-6 named colours, type roles, spacing scale, one layout idea. Check the
   plan against the brief; revise generic defaults.
2. **Build the preview**: one self-contained HTML file (inline CSS, no network, light and dark
   via `prefers-color-scheme`, responsive) in `docs/ux/visual-directions/`, linked from the spec.
3. **Verify**: run `node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/<name>.html`,
   Read every printed PNG, fix what you see, repeat. Report BLOCKED if the tool is not installed.
4. **Critique**: read `.claude/skills/ux-review/reference/web-interface-rules.md`, apply the
   quality bar below, and state what you saw in the shots before reporting DONE.

## Quality bar

- **Restraint**: spend boldness in one place, one focal point; quiet and consistent elsewhere.
  Cut decoration that carries no information: card grids, gradient washes, one radius and
  shadow everywhere, all-caps eyebrows, numbering that is not a sequence.
- **Type**: one or two families; at most 4 sizes and 2 weights on a clear scale; lines under 80
  characters; one spacing scale.
- **Layout**: one scroll area per view, marked `data-scroll-root` in previews. Check 390, 1280, 1920 and 2560 px; use wide screens
  (columns, side panel, denser tables), not a fixed narrow column. Primary action sticky.
- **Information architecture**: no accordion or card stacks. Overview rows or table, one details
  side panel (bottom sheet on small screens), tabs for major sections, summary first. Status,
  gaps, primary action and progress always visible.
- **Clear, not clumsy**: no cards in cards; group by whitespace, not borders. One emphasis per
  row. Row actions on hover, focus and selection plus an overflow menu. Clickable things look
  clickable; "Evidence (3)" is a button or tab.
- **Alignment**: items in a row share a centre line and baseline; consistent row heights;
  controls padded with labels centred; text left, numbers right.
- **Sticky surfaces** (sidebar, tab bar, action bar, table header): fully opaque including
  outlines, focus rings and borders, with a divider. Check mid-scroll, not only at the top.
- **Links**: no default underline; distinct colour, medium weight; underline or arrow on hover
  and focus; not colour alone (1.4.1); AA contrast. Internal navigation is a clickable row.
- **Icons**: one set, one size; icon buttons for row actions with tooltip and accessible name;
  status and navigation icons only where they add meaning.
- **Accessibility**: visible focus, AA contrast, reduced motion, 24 px targets.
- **3-second test**: per screen, state what matters and what the eye sees first.
