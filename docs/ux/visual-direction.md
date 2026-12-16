# Visual direction: Drafting Table (chosen)

- **Superseded (2026-12-01)**: the user chose redesign direction D, Meridian Violet, to replace this one; see [redesign.md §9.1](redesign.md#91-chosen-d--meridian-violet) and the [preview](visual-directions/redesign-d-meridian-violet.html). The proposed token values are in [design-system.md](design-system.md) under "Proposed for redesign (approved direction D)"; the current values there stay until the redesign is built.
- **Status**: **Decided (2026-11-30).** The user chose Direction C, Drafting Table, with the
  refinements in §4, and approved the refined preview. **The source of truth for token values,
  patterns and fonts is now [design-system.md](design-system.md)**; this file keeps the
  reasoning, the decision record and the preview. If the two differ, the design system wins.
  The specs are updated: [resource-pool.md](resource-pool.md) §5.1 and
  [projects.md](projects.md) §5.2. Later decisions: fonts are Inter 400/500/600 and Source
  Serif 4 600 only (no 700), self-hosted with static `@fontsource` packages (ADR 0028, so the
  family names are `Inter` and `Source Serif 4`, not the `Variable` names); the project detail
  page puts the documents list first, with Add requirements in a right side column on wide
  screens and below the list on medium and narrow screens (this replaces "above" in §3.1 and
  §6.10). Implementation by frontend-dev follows the design system.
- **Branch**: `feat/visual-refresh`.
- **Scope**: the visual layer only: token values, a few new tokens, and how the shared
  components look. Behaviour, copy, ARIA, keyboard rules and screen states stay as written in
  the feature specs, except the behaviour changes in §3.1, which the user approved.
- **Preview**: [c-drafting-table.html](visual-directions/c-drafting-table.html) shows the refined
  direction. The main preview follows the OS light or dark setting. A "Both modes" section at
  the end always shows light and dark side by side, so nobody has to change OS settings. The
  file uses inline CSS only, no scripts and no external requests. It is a design artefact, not
  app code. The alternatives stay as recorded previews:
  [a-ledger.html](visual-directions/a-ledger.html) and
  [b-control-room.html](visual-directions/b-control-room.html). Sample data is the seeded demo
  team and a "Billing portal" project. The heatmap values are made up: the allocation contract
  does not exist yet.

## 1. The problem and the goal

The design system was written for clarity and accessibility. It has no visual identity:
neutral palette, white cards with shadows, 40 px controls, 16 px body text. On a planning tool
whose later screens are grids of people × weeks, that looks like a SaaS template. It also shows
too little: about 5 team members fit on a laptop screen.

The goal is a **calm, information-first** look, without losing any accessibility rule:

- tables with hairline dividers in soft-cornered panels, instead of stacks of cards;
- rows of 44 px instead of about 72 px, so all 10 team members fit on one 1080p screen, with
  enough air between rows, fields and panels that the screen never feels cramped;
- numbers that scan: tabular figures, right-aligned, units in the column header;
- colour used on purpose, for status and utilisation only, always paired with text or an icon;
- keyboard-friendly by design, with focus that stays visible on every surface, in both modes.

## 2. Rules that hold in every mode

1. **Contrast (WCAG 2.2 AA)**: text 4.5:1, large text and UI parts 3:1, in light and in dark.
   Every ratio below is calculated with the WCAG 2.x relative-luminance formula and **rounded
   down** to one decimal place, like the existing design system.
2. **Focus**: the existing 2 px `outline` rule stays (`--size-focus-ring`, `--size-focus-offset`),
   so the ring also survives forced-colours mode. Inside a grid or table cell where the outer ring
   would be clipped or overlap a neighbour, the ring is drawn inside the cell with the new token
   `--size-focus-offset-inset` (`-2px`); its contrast against every cell fill is stated in §6.
   A rounded element gets a rounded ring for free, because `outline` follows `border-radius`.
3. **Targets**: nothing interactive is smaller than `--size-target-min` (24 × 24 CSS px).
4. **Row heights are minimums**: `--size-row-height*` are minimums, never fixed heights, so text
   still fits when a user overrides text spacing (WCAG 1.4.12) or zooms. On a `<tr>`, CSS
   `height` already acts as a minimum (the table layout grows the row to fit its content); on
   every other element use `min-height`.
5. **Tabular figures**: every number in a table, heatmap, count or progress label uses the new
   token `--font-numeric` (`font-variant-numeric: tabular-nums`) and is right-aligned in its
   column. Inter has tabular digits.
6. **Input text size**: inputs use the new token `--font-size-input`: `1rem` (16 px) below
   600 px, so iOS does not zoom on focus; `--font-size-md` (14 px) from 600 px. The token is
   redefined in a media query on `:root`; only the query itself cannot use a custom property.
7. **Colour is never the only signal**: overloaded, gap, failed and running keep their text label
   and icon. In the heatmap every cell shows its number, and an overloaded cell also shows a
   warning glyph and has "overloaded" in its accessible name.
8. **The API decides**: which band a heatmap cell or utilisation bar is in comes from an API
   field. The UI maps a band value to a token. It never compares a percentage with a threshold.
9. **Reduced motion and forced colours**: durations go to `0ms` under
   `prefers-reduced-motion: reduce`, spinners stop and keep their label; borders that carry
   meaning use system colours under `forced-colors: active`. Shadows disappear in forced-colours
   mode, so every surface keeps its 1 px border as well as its shadow.
10. **One name per concept, both modes**: dark mode redefines the same colour tokens inside
    `@media (prefers-color-scheme: dark) { :root { ... } }`. Components never reference a
    mode, never use a `.dark` class, and never change token references per mode.

## 3. Structural changes

### 3.1 Behaviour changes (approved by the user on 2026-11-30)

| Change | Today | Approved | Specs to update after preview approval |
|---|---|---|---|
| Team members on medium and wide screens | *Record list*: one card-like row per member with an `h3` per name | **Data table** pattern (new): a native `<table>` with a `<caption>`, `<th scope="col">` column headers and `<th scope="row">` for the name. Narrow screens (< 600 px) keep the stacked list: a table does not reflow at 320 px | design-system.md (new *Data table* pattern; *Record list* on narrow only), resource-pool.md §5.1 |
| Documents on project detail | compact *Record list* | the same *Data table*, columns Name, Size, Stage, Actions; the stage detail (chunks, failure reason, upload bar) sits on a second line under the stage | projects.md §5.2 |
| Add requirements on project detail | two panels above the documents | a side column to the right of the documents table on wide (≥ 1024 px); above it on medium and narrow | projects.md §5.2 |
| Page header | `h1`, count and intro on separate lines | `h1` and actions on one line, the count beside the `h1`; the intro text sits under it in `--font-size-sm` | resource-pool.md, projects.md |

Screen-reader navigation changes with the table: users move by table cells and row headers
instead of headings. The member name is a row header (`<th scope="row">`), so a cell such as
"40" is read as "Rahul Mehta, Hours per week, 40". The table has no sorting or row selection:
those would be new features.

### 3.2 New pattern: Utilisation heatmap (outline, for the allocation dashboard)

Named now so the preview can show it; detailed when the allocation dashboard is designed.
Band names and colours are **proposals** until that feature (decision 7).

- **Anatomy**: a `<table>` with one row per person (row header: name; next column: weekly
  capacity) and one column per plan week (column header "W1" … with the week's start date as a
  visually hidden addition). Each cell shows the utilisation number from the API (placeholder
  name `utilisationPercent`) as text with tabular figures. The cell fill comes from the API's
  band field (placeholder name `utilisationBand`: none, available, at capacity, overloaded).
  Overloaded cells also show a warning glyph (decorative) and a 2 px inset border in
  `--color-status-overloaded`. A legend above the grid explains each band in words and glyphs.
- **Keyboard**: one tab stop for the grid. Arrow keys move the focused cell (roving
  `tabindex`), Home and End go to the first and last week, Enter opens what the cell links to
  (decided with the dashboard). The cell's accessible name is "Rahul Mehta, week 3, 115 %,
  overloaded".
- **Contract gap**: no allocation contract exists. Field names are placeholders; the dashboard's
  plan defines them.

### 3.3 New tokens

| Token | Use |
|---|---|
| `--color-text-subtle` | column headers, units, tertiary labels; only on `--color-surface` and `--color-surface-muted`. In C it has the same value as `--color-text-muted` |
| `--color-row-hover` | table row hover fill (decorative: hover carries no information) |
| `--color-heat-available`, `--color-heat-at-capacity`, `--color-heat-overloaded` | heatmap cell and utilisation bar fills; `--color-text` on each meets 4.5:1. "None" uses `--color-surface` (proposals, decision 7) |
| `--color-status-available`, `--color-status-at-capacity`, `--color-status-overloaded`, `--color-status-warning` | the reserved names from design-system.md now get values: glyphs, legend icons, the overloaded inset border, text such as "Overloaded" |
| `--space-half` | `0.125rem` (2 px): gap between an icon and its label, chip vertical padding |
| `--space-8` | `4rem` (64 px): bottom padding of the page, gap before a new page section on wide |
| `--size-row-height`, `--size-row-height-compact` | minimum height of table rows (rows with buttons, and rows without) |
| `--size-header-height` | the app bar |
| `--size-heat-cell` | minimum width of a heatmap cell |
| `--size-focus-offset-inset` | `-2px`, the focus ring inside a cell |
| `--radius-xs` | `6px`: small inner shapes (heatmap cells, legend swatches, nav link and quiet-button hover fills) |
| `--font-family-mono` | file sizes or IDs where a monospace look is wanted (rarely used; numbers stay in Inter) |
| `--font-family-display` | headings `h1` and `h2`, dialog titles, the wordmark |
| `--font-size-xs` | 12 px: column headers, hints, chips, legend (the smallest text, decision 5) |
| `--font-size-input` | inputs (rule 6) |
| `--font-weight-medium` | `500`: row names, nav links, buttons, labels |
| `--font-numeric` | `tabular-nums`, the `font-variant-numeric` of every number |

The radius scale deliberately stops at `--radius-md` (§6.6). `--size-nav-rail-width` from the earlier proposal is dropped: it belonged to Direction B.

### 3.4 Shared component changes

| Component (`shared/ui/`) | Change |
|---|---|
| `button` | Standard height `--size-control-height` (40 px), padding `0 --space-4`; compact height `--size-control-height-compact` (32 px), padding `0 --space-3`; `--font-size-sm`, `--font-weight-medium`, radius `--radius-sm` (8 px). Row actions in a table use the **quiet** variant (text only in `--color-primary`, `--color-surface-muted` fill on hover, radius `--radius-xs`) so a row does not turn into a wall of boxes; confirm buttons in dialogs keep their fills. Gap between buttons in a group `--space-2` |
| fields (`field-shell`, `text-field`, `number-field`, `select-field`, `text-area-field`) | Control height `--size-control-height`, text `--font-size-input`, padding `--space-2 --space-3`, radius `--radius-sm`; label `--font-size-sm` `--font-weight-medium`, `--space-2` above the control; hint and error `--font-size-xs`, `--space-1` from the control. `--space-5` between fields. Error stays above the control. Number fields centre their text between − (left end) and + (right end) and use `--font-numeric` (design system *Number field*, 2026-12-15) |
| `skill-chip` | `--font-size-xs`; padding `--space-half --space-1 --space-half --space-2`; min-height 24 px; radius `--radius-sm` (8 px, a soft rectangle rather than a pill); fill `--color-surface-muted`, 1 px `--color-border` edge; proficiency number in a small `--radius-pill` badge in `--font-numeric`. Chips in a list have a gap of `--space-2` both ways. Still never truncated, still not focusable |
| `dialog`, `confirm-dialog` | Padding `--space-6`; title in `--font-family-display`; `--space-5` between title, body and the button row; radius `--radius-md` (12 px); `--shadow-dialog`; 1 px `--color-border` edge |
| `status-message` | One line: icon + text, padding `--space-3 --space-4`, radius `--radius-sm`, 1 px `--color-success` border on `--color-success-surface` |
| `progress-bar` | Track `--size-progress-height` (6 px), `--radius-pill` ends, 1 px `--color-border-strong` outline so the empty track meets 3:1; the "{n} %" text stays, in `--font-numeric` |
| `processing-status` | In a table row: icon + stage label on the first line; the detail (chunks, failure reason, or a `10rem` bar with "{n} %") on a second line, `--space-1` below, in `--font-size-sm` |
| `file-drop-zone` | Padding `--space-5`, radius `--radius-sm`, 1 px dashed `--color-border-strong` on `--color-background` (the 2 px token `--size-border-drop-zone` becomes 1 px); sits in the side column |
| `empty-state`, `loading-state`, `error-state` | Left-aligned, inside the table panel, padding `--space-5`; loading keeps its spinner and text label; error keeps `role="alert"` and Try again |
| `error-summary` | Same anatomy; padding `--space-4`, radius `--radius-sm`, text `--font-size-sm` |
| App shell (`core/layout/`) | 56 px top bar (see §6.9); the skip link, `aria-current` and the non-colour current indicator stay |

---

## 4. Decision record (2026-11-30)

| # | Question (from the earlier §9) | Decision |
|---|---|---|
| 1 | Which direction | **C, Drafting Table**, with **more air and softer corners**: more padding and larger gaps between sections, rows, fields and panels; radii of 8–12 px on panels, inputs, buttons, chips and dialogs. Refined, not bubbly; tables stay the main way to show data |
| 2 | Data table on medium and wide screens | **Yes**, for team members and documents (§3.1) |
| 3 | Modes | **Light is primary.** Add a **dark variant**, "paper at night": warm dark surfaces, not pure black. It **follows `prefers-color-scheme`** by default, with a Light / Dark / System toggle in the navigation (added 2026-12-04) |
| 4 | Fonts | **Add Inter** (text, numbers) and **Source Serif 4** (headings), both SIL OFL 1.1, **self-hosted**. frontend-dev implements; solution-architect is evaluating how to ship the font files |
| 5 | Smallest text | **12 px** for column headers, hints and chips |
| 6 | Input text size | **14 px on wide** (within the 13–14 px range), **16 px on narrow** |
| 7 | Heatmap bands and tag colours | **Proposals** until their features (allocation dashboard; tech blueprint for `--color-tag-*`) |

The earlier recommendation was A (Ledger); the user chose C. A and B stay recorded in §7.

## 5. Direction C in one paragraph

An editorial, paper-like planning document. Warm off-white panels on a warm canvas, ink-indigo
accent, serif headings, Inter for everything else. Panels have 12 px corners, a hairline edge
and the faintest shadow; rows are 44 px with hairline dividers; fields and sections have room
to breathe. At night the same document turns into warm charcoal paper with cream ink and a
soft periwinkle accent. It reads like a well-set report, which suits the executive demo and the
cited-evidence checkpoints, and still shows a 10-person pool on one screen.

**Borrows from**: Observable notebooks and the Financial Times data tables (warm paper, serif
titles, tabular figures), Airtable and Height (soft grid with clear hairlines), Linear and
Notion for the generous spacing and quiet controls.

## 6. Direction C tokens

### 6.1 Colour, light (primary design)

Unchanged from the first proposal except one added ratio (focus ring on `--color-heat-available`).

| Token | Value | Use | Contrast (against) |
|---|---|---|---|
| `--color-background`, `--color-row-hover` | `#F7F5F0` | paper canvas, row hover | n/a; text on it 15.7:1 |
| `--color-surface` | `#FFFDF8` | panels, tables, dialogs, inputs | n/a |
| `--color-surface-muted` | `#EFECE4` | table header row, chips, progress track, nav current fill | n/a |
| `--color-text` | `#1C1B19` | body, numbers | 16.9:1 surface, 15.7:1 background, 14.5:1 surface-muted |
| `--color-text-muted`, `--color-text-subtle` | `#5C5850` | secondary text, column headers, hints | 6.9:1 surface, 6.4:1 background, 5.9:1 surface-muted |
| `--color-border` | `#E3DED3` | hairlines | decorative |
| `--color-border-strong` | `#7A7468` | input borders, progress outline, drop zone | 4.5:1 surface, 3.9:1 surface-muted |
| `--color-primary`, `--color-focus-ring`, `--color-status-running`, `--color-status-at-capacity` | `#3B3FB6` (ink indigo) | primary fill, links, focus, running, at-capacity glyph | 8.0:1 surface, 7.4:1 background, 6.9:1 surface-muted; ring inside cells 6.5:1 heat-available, 4.9:1 heat-at-capacity, 5.8:1 heat-overloaded |
| `--color-primary-hover` | `#2C2F8F` | primary hover | 10.9:1 with on-primary |
| `--color-on-primary`, `--color-on-danger` | `#FFFFFF` | text on fills | 8.1:1 on primary, 6.5:1 on danger |
| `--color-danger`, `--color-status-overloaded` | `#B3261E` | errors, overloaded | 6.4:1 surface, 5.5:1 surface-muted, 5.6:1 danger-surface; 4.6:1 against heat-overloaded |
| `--color-danger-surface` | `#FBEAE5` | error panel | text 14.7:1 |
| `--color-success`, `--color-status-available` | `#1E7A3C` | Ready, available | 5.2:1 surface, 4.5:1 surface-muted, 4.8:1 success-surface |
| `--color-success-surface` | `#EAF5EE` | status message | text 15.4:1 |
| `--color-status-warning` | `#9A5B00` | warnings | 5.3:1 surface, 4.5:1 surface-muted |
| `--color-heat-available` | `#E4E6F7` | cell (proposal) | text 13.8:1 |
| `--color-heat-at-capacity` | `#C3C7EE` | cell (proposal) | text 10.4:1 |
| `--color-heat-overloaded` | `#F6D2C8` | cell (proposal) | text 12.2:1 |
| `--color-backdrop` | `rgb(28 27 25 / 45%)` | dialog backdrop | decorative |

### 6.2 Colour, dark: "paper at night" (follows `prefers-color-scheme: dark`)

Warm charcoal, never pure black; cream ink; the indigo accent lightens to periwinkle so it keeps
its hue and meets contrast on dark paper. Text on fills becomes the dark canvas colour.

| Token | Value | Use | Contrast (against) |
|---|---|---|---|
| `--color-background` | `#1A1815` | canvas | n/a; text on it 14.5:1 |
| `--color-surface` | `#22201C` | panels, tables, dialogs, inputs | n/a |
| `--color-surface-muted`, `--color-row-hover` | `#2D2A25` | header row, chips, track, nav current fill, row hover | n/a |
| `--color-text` | `#EDE8DE` | body, numbers | 13.3:1 surface, 14.5:1 background, 11.7:1 surface-muted |
| `--color-text-muted`, `--color-text-subtle` | `#B3AC9F` | secondary, column headers, hints | 7.2:1 surface, 7.8:1 background, 6.3:1 surface-muted |
| `--color-border` | `#3A362F` | hairlines | decorative (1.3:1 surface) |
| `--color-border-strong` | `#8A8376` | input borders, progress outline, drop zone | 4.3:1 surface, 4.7:1 background, 3.8:1 surface-muted |
| `--color-primary`, `--color-focus-ring`, `--color-status-running`, `--color-status-at-capacity` | `#A9ACF5` (periwinkle) | primary fill, links, focus, running | 7.6:1 surface, 8.3:1 background, 6.7:1 surface-muted; ring inside cells 6.2:1 heat-available, 4.3:1 heat-at-capacity, 5.5:1 heat-overloaded |
| `--color-primary-hover` | `#C5C7FA` | primary hover | 10.9:1 with on-primary |
| `--color-on-primary`, `--color-on-danger` | `#1A1815` | text on fills | 8.3:1 on primary, 8.1:1 on danger |
| `--color-danger`, `--color-status-overloaded` | `#F2988A` | errors, overloaded | 7.4:1 surface, 8.1:1 background, 6.5:1 surface-muted, 6.7:1 danger-surface; 5.3:1 against heat-overloaded |
| `--color-danger-surface` | `#3B211C` | error panel | text 12.1:1 |
| `--color-success`, `--color-status-available` | `#7CCB8F` | Ready, available | 8.3:1 surface, 7.3:1 surface-muted, 7.3:1 success-surface |
| `--color-success-surface` | `#1F2E22` | status message | text 11.6:1 |
| `--color-status-warning` | `#E5B567` | warnings | 8.6:1 surface, 7.5:1 surface-muted |
| `--color-heat-available` | `#2B2D4A` | cell (proposal) | text 10.9:1 |
| `--color-heat-at-capacity` | `#3D4180` | cell (proposal) | text 7.5:1 |
| `--color-heat-overloaded` | `#5A2A22` | cell (proposal) | text 9.6:1 |
| `--color-backdrop` | `rgb(0 0 0 / 60%)` | dialog backdrop | decorative |

`:root` sets `color-scheme: light dark`, so native scrollbars and form controls follow the mode.
The `--color-tag-*` origin tags (decision 7) need a value in both modes when they are defined.

### 6.3 Spacing

One 4 px-based scale; the values of `--space-1` … `--space-7` do not change. Two steps are added
(`--space-half`, `--space-8`). "More air" comes from using larger steps in components:

| Token | Value | Main uses in C |
|---|---|---|
| `--space-half` | 2 px | icon-to-label gap, chip vertical padding |
| `--space-1` | 4 px | hint and error distance from the control, stage detail line |
| `--space-2` | 8 px | label above control, gap between chips, gap between buttons, input vertical padding |
| `--space-3` | 12 px | table cell vertical padding, input horizontal padding, compact button padding, panel title bottom |
| `--space-4` | 16 px | table cell horizontal padding, button padding, panel title top, narrow page padding, narrow panel padding |
| `--space-5` | 24 px | panel padding, first and last table cell inset, gap between fields, state padding, drop-zone padding |
| `--space-6` | 32 px | gap between panels (side by side and stacked), page header to content, dialog padding, wide page padding |
| `--space-7` | 48 px | gap between page sections |
| `--space-8` | 64 px | page bottom padding |

Compared with the first C proposal: table cells go from 8 × 16 px to 12 × 16 px (24 px inset at
the panel edge), panel gaps from 24 to 32 px, fields from 16 to 24 px apart, dialog padding from
16 to 32 px.

### 6.4 Sizes and row heights

| Token | Today | First C | Refined C |
|---|---|---|---|
| `--size-header-height` | none | 48 px | **56 px** (`3.5rem`) |
| `--size-control-height` / `-compact` | 40 / 32 px | 36 / 28 px | **40 / 32 px** (`2.5rem` / `2rem`) |
| `--size-row-height` / `-compact` | none | 36 / 32 px | **44 / 40 px** (`2.75rem` / `2.5rem`) |
| `--size-heat-cell` | none | `3.25rem` | **`3.5rem`** |
| `--size-content-max` | `72rem` | `80rem` | `80rem` |
| `--size-progress-height` | 8 px | 6 px | 6 px |
| `--size-target-min` | 24 px | 24 px | 24 px |

A row with buttons (44 px) leaves 6 px above and below its 32 px compact row actions, so they
never touch the hairlines; a row without buttons is 40 px. Measured in the layout audit (with the later 56 px rows that carry skill chips): at 1920 × 1080 all 10 team members fit with no scroll, including chips like "C# 5 · 10 yrs" (last row ends at y=915); at 1366 × 768 rows wrap to 56-73 px and the list scrolls (last row at y=1006).

### 6.5 Typography

| Token | Refined C |
|---|---|
| `--font-family-base` | `"Inter", "Inter Variable", "Segoe UI Variable Text", "Segoe UI", system-ui, -apple-system, Roboto, "Helvetica Neue", Arial, sans-serif` |
| `--font-family-display` | `"Source Serif 4", "Source Serif 4 Variable", "Source Serif Pro", Georgia, Cambria, "Times New Roman", serif`; with `font-optical-sizing: auto` (Source Serif 4 has an optical-size axis) |
| `--font-family-mono` | `ui-monospace, "Cascadia Mono", "SF Mono", Consolas, monospace` |
| `--font-size-xs` / `-sm` / `-md` / `-lg` / `-xl` | 12 / 13 / 14 / 18 / 28 px (`0.75rem` / `0.8125rem` / `0.875rem` / `1.125rem` / `1.75rem`) |
| `--font-size-input` | 16 px below 600 px, 14 px (`--font-size-md`) from 600 px |
| `--line-height-tight` / `-base` | 1.25 / 1.57 (22 px on 14 px) |
| `--font-weight-regular` / `-medium` / `-semibold` | 400 / 500 / 600 |
| `--font-numeric` | `tabular-nums` |

Where each face goes: Source Serif 4 semibold for `h1` (page title, `--font-size-xl`), `h2`
(panel titles such as "Documents", `--font-size-lg`), dialog titles and the wordmark. Inter for
everything else, including `h3` sub-headings (`--font-size-md` semibold), table headers
(`--font-size-xs` medium, sentence case) and all numbers. 12 px is the floor (decision 5).

Self-hosting (decision 4): two variable `woff2` files per family at most (upright; italics are
not used), `font-display: swap`, no CDN. How the files ship is solution-architect's call. The
fallback stacks keep tabular digits (Segoe UI, San Francisco) and a serif heading (Georgia), so
the layout holds before the fonts load.

### 6.6 Radius

| Token | First C | Refined C | Use |
|---|---|---|---|
| `--radius-xs` | none | **6 px** (new) | heatmap cells, legend swatches, nav link and quiet-button hover fill |
| `--radius-sm` | 6 px | **8 px** | buttons, inputs, chips, status message, error summary, drop zone |
| `--radius-md` | 8 px | **12 px** | panels and table frames, state blocks, dialogs |
| `--radius-pill` | 999 px | 999 px | progress track, proficiency badge only |

Nested shapes use a smaller radius than their container (chip 8 px inside a 12 px panel), which
keeps the look refined rather than bubbly. Chips change from pills to 8 px soft rectangles so
long skill names wrap into tidy blocks.

### 6.7 Elevation

| Token | Light | Dark | Use |
|---|---|---|---|
| `--shadow-raised` | `0 1px 2px rgb(28 27 25 / 6%)` | `none` | panels and table frames, together with their 1 px `--color-border` edge |
| `--shadow-dialog` | `0 16px 40px rgb(28 27 25 / 16%)` | `0 0 0 1px rgb(237 232 222 / 12%), 0 16px 40px rgb(0 0 0 / 55%)` | dialogs; in dark the first layer is a faint light ring because a dark shadow does not show on dark paper |

This replaces the first proposal's `--shadow-raised: none`: with softer corners a hairline alone
looked flat. Shadows are decorative; every surface keeps its border, so nothing depends on a
shadow (and forced-colours mode, which drops shadows, keeps the edges).

### 6.8 Motion

`--motion-duration-fast` / `-base`: 140 / 200 ms; `--motion-easing-standard`:
`cubic-bezier(0.2, 0, 0, 1)`. Both durations become `0ms` under `prefers-reduced-motion: reduce`.

### 6.9 Component look

- **App shell**: a 56 px bar on `--color-surface` with a hairline below: wordmark in
  `--font-family-display`, then nav links (36 px high, `--radius-xs` hover fill). Current link:
  `--color-surface-muted` fill, `--font-weight-semibold` and a 2 px `--color-primary` underline,
  so the current page never depends on colour alone. A breadcrumb line sits above each detail
  page's `h1`.
- **Page header**: breadcrumb (`--font-size-sm`), then `h1` in serif with the count beside it and
  the actions on the right; the intro in `--font-size-sm` `--color-text-muted`, max `44rem`
  wide; `--space-6` before the content.
- **Panel**: `--color-surface`, 1 px `--color-border`, `--radius-md`, `--shadow-raised`. Its title
  (`h2`, serif) sits in the panel with `--space-4` above and `--space-3` below, `--space-5` from
  the left edge.
- **Data table**: header row on `--color-surface-muted`, `--font-size-xs` `--font-weight-medium`
  `--color-text-subtle`, sentence case; hairline between rows; row hover `--color-row-hover`;
  cells `--space-3` × `--space-4`, first and last cell inset `--space-5`; the row header in
  `--font-weight-medium`; numbers right-aligned with tabular figures. On narrow screens the
  *Record list* replaces it (§3.1).
- **Button**: primary indigo fill (periwinkle with dark text at night); secondary
  `--color-surface` with a 1 px `--color-border-strong` edge; danger fill; row actions quiet.
- **Skill chip**: 8 px soft rectangle on `--color-surface-muted`, name then a small round
  proficiency badge.
- **Processing status**: icon + label on the first line, detail or bar on the second line.
- **Heatmap** (proposal): cells with 6 px corners and 2 px of surface between them, so the grid
  reads as tiles, not stripes.

### 6.10 Mock-ups (wide, ≥ 1024 px)

Resource pool:

```
+------------------------------------------------------------------------------------------+
| PlanForge (serif)     Resource pool   Projects                                   56 px   |
|                       ‾‾‾‾‾‾‾‾‾‾‾‾‾ (fill + 2 px underline + semibold)                     |
+------------------------------------------------------------------------------------------+
|                                                              (32 px page padding)        |
|   h1 Resource pool (serif, 28 px)   10 team members                [Add team member]     |
|   The people, skills and weekly hours that planning assigns work to.                     |
|   Proficiency: 1 is the lowest, 5 the highest.                                           |
|                                                              (32 px)                     |
|   .--------------------------------------------------------------------------------.     |
|   |  Name               Hours per week   Skills                                    |     | <- muted header, 12 px
|   |--------------------------------------------------------------------------------|     |
|   |  Rahul Mehta                    40   [C# 5] [ASP.NET Core 5] [SQL Server 4]  Edit  Delete | 44 px
|   |                                      [Angular 3] [Azure 3]                     |     |
|   |--------------------------------------------------------------------------------|     |
|   |  Sofia Rossi                    40   [Angular 5] [TypeScript 5] [RxJS 4]     Edit  Delete |
|   |--------------------------------------------------------------------------------|     |
|   |  Daniel Okafor                  40   [Java 5] [Spring Boot 4] [PostgreSQL 4] Edit  Delete |
|   |  ... 7 more rows; all 10 visible on a 1080p screen                             |     |
|   '--------------------------------------------------------------------------------'     |
|     (12 px panel corners; 24 px inset on first and last column; 8 px chip corners)       |
+------------------------------------------------------------------------------------------+
```

Project detail:

```
+------------------------------------------------------------------------------------------+
| PlanForge             Resource pool   Projects                                           |
+------------------------------------------------------------------------------------------+
|   Projects / Billing portal                                                              |
|   h1 Billing portal (serif)   12 weeks                                          [Edit]   |
|                                                                   (32 px)                |
|   .------------------------------------------------------.    .----------------------.   |
|   |  h2 Documents  5                                     |    |  h2 Add requirements |   |
|   |  Name              Size    Stage           (Actions) | 32 |                      |   |
|   |------------------------------------------------------| px |  h3 Upload files     |   |
|   |  scope-v2.md      2.4 MB   ✓ Ready           Delete  |    |  .- - - - - - - - -. |   |
|   |                            42 chunks                 |    |  ¦ Drag files here, ¦ |   |
|   |  billing-rules.md  640 KB  ◌ Chunking        Delete  |    |  ¦ or [Choose files]¦ |   |
|   |  Pasted text     18.3 KB   ◷ Queued          Delete  |    |  '- - - - - - - - -' |   |
|   |  old-brief.doc    412 KB   ! Failed          Delete  |    |  Accepted: .txt, .md,|   |
|   |                            This file type is not     |    |  .markdown. Up to    |   |
|   |                            supported. ...            |    |  100 MB per file.    |   |
|   |  big-spec.txt      88 MB   ↑ Uploading  Cancel upload|    |  (24 px)             |   |
|   |                            (=====-------) 20 %       |    |  h3 Paste text       |   |
|   '------------------------------------------------------'    |  Requirements text   |   |
|                                                               |  [                 ] |   |
|                                                               |          [Add text]  |   |
|                                                               '----------------------'   |
+------------------------------------------------------------------------------------------+
```

The side column is `20rem` wide on wide screens; on medium and narrow it stacks above the
documents with `--space-6` between them.

Allocation heatmap (future, proposal):

```
|   h2 Utilisation by week   Plan version 1                                                |
|   [—] No work   [░] Available   [▒] At capacity   [▓▲] Overloaded                        |
|   Person            Hours per week    W1     W2     W3     W4     W5     W6     W7     W8 |
|   Rahul Mehta                   40    85    100  ▲ 115  ▲ 120     95     60     40     30 |
|   Daniel Okafor                 40    60     75     75     90  ▲ 105  ▲ 110     80     40 |
|   Emma Johansson                36   100    100     89     67     56     44     33     22 |
```

Medium widths scroll the week columns inside the panel (the scroll region is focusable and
labelled); narrow shows one person per block with a week list.

### 6.11 Notes for frontend-dev (after approval)

- Light values on `:root`; dark values in one `@media (prefers-color-scheme: dark) { :root {} }`
  block in `src/web/src/styles.scss`. Only colour and shadow tokens change per mode.
- New tokens: everything in §3.3 plus the changed values in §6.3 to §6.8.
- Fonts: wait for solution-architect's decision on shipping the files; the fallback stacks work
  without them.

---

## 7. Recorded alternatives (not chosen)

Full token values for these stay in their previews.

**A. Ledger** ([a-ledger.html](visual-directions/a-ledger.html)): a calm neutral-grey ledger with
one cobalt accent (`#2456D6`); system font stack (nothing to add); 14 px body, 32 px rows;
radius 4 / 6 px; light default with dark following the OS. Strengths: smallest change, no font
loading. Risk: can still feel generic. It was the earlier recommendation.

**B. Control Room** ([b-control-room.html](visual-directions/b-control-room.html)): a dark,
cool operations console with a teal accent (`#2DD4BF`) and amber warnings; IBM Plex Sans and
Mono; 13 px body, 28 px rows; 2 / 4 px radius; a left nav rail; dark default. Strengths: the
strongest identity and the densest layout. Risks: a dark default washes out on projectors, and
12–13 px text is small for some attendees.

| | A Ledger | B Control Room | C Drafting Table (chosen, refined) |
|---|---|---|---|
| Default mode | light (dark follows OS) | dark (light supported) | light; dark follows OS |
| Surfaces | neutral grey | cool slate | warm paper / warm charcoal |
| Accent | cobalt | teal + amber | ink indigo / periwinkle |
| Type | system sans | IBM Plex Sans + Mono | Inter + Source Serif 4 headings |
| Body size / row | 14 px / 32 px | 13 px / 28 px | 14 px / 44 px |
| Radius (controls / panels) | 4 / 6 px | 2 / 4 px | 8 / 12 px |

## 8. Next steps

1. Done (2026-11-30): the user approved the refined preview.
2. Done (2026-11-30): ux-designer updated design-system.md (token values, new tokens, the *Data
   table* and *Utilisation heatmap* patterns, dark mode, a change-log row), resource-pool.md §5.1
   and projects.md §5.2.
3. Next: frontend-dev implements the tokens in `src/web/src/styles.scss`, the component changes in
   `shared/ui/` and the two list components, once solution-architect has decided how the font
   files ship.
