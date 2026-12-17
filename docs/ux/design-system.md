# Design system

- **Status**: Approved (Gate 1, 2026-11-27). Visual refresh "Drafting Table" decided by the user
  on 2026-11-30 (see [visual-direction.md](visual-direction.md) for the reasoning and the
  preview; this file is the source of truth for values and patterns).

The visual and interaction rules every PlanForge screen follows. Token names are the CSS custom
properties that `frontend-dev` declares on `:root` in
[src/web/src/styles.scss](../../src/web/src/styles.scss). Patterns name the `shared/ui/`
component that implements them. This file is written by `architect`; `frontend-dev` builds
it.

Principles:

- **The API decides, the UI shows.** No pattern computes a business outcome. A status such as
  "overloaded" or "gap" is shown when an API field says so, never from a threshold in the UI.
- **Colour is never the only signal.** Every status colour comes with text or an icon.
- **Keyboard first.** Every pattern lists its keys and where focus goes.
- **WCAG 2.2 AA in light and in dark.** Text 4.5:1, large text and UI parts 3:1, visible focus,
  targets at least 24 × 24 CSS px.
- **Calm and information-first.** Tables with hairlines in soft-cornered panels, rows of 44 px,
  generous air between sections, colour used for status only.

## Tokens

### Colour

Light is the primary design. Dark ("paper at night": warm charcoal, cream ink, never pure
black) follows `prefers-color-scheme: dark`, or is forced by the user. A `data-theme` attribute
on `<html>` (`light`, `dark`, or absent for *system*), set by the theme service and before the app
loads by an inline `index.html` script, chooses the mode. Light values are declared on `:root`;
the dark values are declared once in a mixin and applied under `:root[data-theme='dark']` and
`@media (prefers-color-scheme: dark) { :root:not([data-theme='light']):not([data-theme='dark']) { ... } }`.
Components use the token names only: they never name a mode, never use a `.dark` class and never
change a token reference per mode. `:root` also sets `color-scheme` so scrollbars and native form
controls follow the mode.

Contrast ratios use the WCAG 2.x relative-luminance formula and are **rounded down** to one
decimal place. "Decorative" means the colour carries no information and has no contrast
requirement. Each cell gives light, then dark.

| Token | Light | Dark | Use | Contrast, light / dark (against) |
|---|---|---|---|---|
| `--color-background` | `#F7F5F0` | `#1A1815` | page canvas | n/a |
| `--color-surface` | `#FFFDF8` | `#22201C` | panels, tables, dialogs, inputs | n/a |
| `--color-surface-muted` | `#EFECE4` | `#2D2A25` | table header row, chips, progress track, current-nav fill, drag-over fill | n/a |
| `--color-row-hover` | `#F7F5F0` | `#28251F` | table row hover fill (decorative: hover carries no information). Dark is set apart from `--color-surface-muted` (the header row) so a hovered row never looks like the header | decorative. Text on it in dark: `--color-text` 12.5:1, `--color-text-muted` and `--color-text-subtle` 6.7:1, `--color-primary` (quiet-button text) 7.2:1. The quiet-button hover fill (`--color-surface-muted`) on a hovered dark row is only 1.0:1 to 1.1:1 apart, which is fine: the fill is decoration, the text and the focus ring carry the state |
| `--color-text` | `#1C1B19` | `#EDE8DE` | body text, headings, numbers, input text | 16.9:1 / 13.3:1 (`--color-surface`); 15.7:1 / 14.5:1 (`--color-background`); 14.5:1 / 11.7:1 (`--color-surface-muted`) |
| `--color-text-muted` | `#5C5850` | `#B3AC9F` | hints, secondary text, counts, intro | 6.9:1 / 7.2:1 (`--color-surface`); 6.4:1 / 7.8:1 (`--color-background`); 5.9:1 / 6.3:1 (`--color-surface-muted`) |
| `--color-text-subtle` | `#5C5850` | `#B3AC9F` | column headers, units, tertiary labels; only on `--color-surface` and `--color-surface-muted`. Same value as `--color-text-muted` today; kept as its own name so it can diverge | as `--color-text-muted` |
| `--color-border` | `#E3DED3` | `#3A362F` | hairlines between rows, panel edges, chip edges | decorative (never the only edge of a control) |
| `--color-border-strong` | `#7A7468` | `#8A8376` | input borders, secondary-button edge, progress outline, drop zone | 4.5:1 / 4.3:1 (`--color-surface`); 3.9:1 / 3.8:1 (`--color-surface-muted`); meets 3:1 for UI parts |
| `--color-primary` | `#3B3FB6` (ink indigo) | `#A9ACF5` (periwinkle) | primary button fill, links, quiet-button text, secondary-button text, current-nav underline | 8.0:1 / 7.6:1 as text on `--color-surface`; 7.4:1 / 8.3:1 on `--color-background`; 6.9:1 / 6.7:1 on `--color-surface-muted` |
| `--color-primary-hover` | `#2C2F8F` | `#C5C7FA` | primary fill on hover and active | 10.9:1 / 10.9:1 (`--color-on-primary` on it) |
| `--color-on-primary` | `#FFFFFF` | `#1A1815` | text and icons on `--color-primary` | 8.1:1 / 8.3:1 (on `--color-primary`) |
| `--color-focus-ring` | `#3B3FB6` | `#A9ACF5` | the focus outline of every focusable element | 8.0:1 / 7.6:1 (`--color-surface`); 7.4:1 / 8.3:1 (`--color-background`); 6.9:1 / 6.9:1 (`--color-danger-surface`); inside a heat cell: 6.5:1 / 6.2:1 (`--color-heat-available`), 4.9:1 / 4.3:1 (`--color-heat-at-capacity`), 5.8:1 / 5.5:1 (`--color-heat-overloaded`) |
| `--color-danger` | `#B3261E` | `#F2988A` | error text, invalid-input border, danger fill, error icon | 6.4:1 / 7.4:1 (`--color-surface`); 5.5:1 / 6.5:1 (`--color-surface-muted`); 5.6:1 / 6.7:1 (`--color-danger-surface`) |
| `--color-danger-hover` | `#8F1E18` | `#F7B3A8` | danger fill on hover and active | 8.8:1 / 10.0:1 (`--color-on-danger` on it) |
| `--color-on-danger` | `#FFFFFF` | `#1A1815` | text on `--color-danger` | 6.5:1 / 8.1:1 (on `--color-danger`) |
| `--color-danger-surface` | `#FBEAE5` | `#3B211C` | error summary and error state background | 14.7:1 / 12.1:1 (`--color-text` on it) |
| `--color-success` | `#1E7A3C` | `#7CCB8F` | success icon, Ready, toast icon and border | 5.2:1 / 8.3:1 (`--color-surface`); 4.5:1 / 7.3:1 (`--color-surface-muted`); 4.8:1 / 7.3:1 (`--color-success-surface`) |
| `--color-success-surface` | `#EAF5EE` | `#1F2E22` | toast background | 15.4:1 / 11.6:1 (`--color-text` on it); 7.3:1 / 6.7:1 (`--color-primary` on it, the toast's Close and action) |
| `--color-backdrop` | `rgb(28 27 25 / 45%)` | `rgb(0 0 0 / 60%)` | modal dialog backdrop | decorative |

**Status colours** (each always comes with text or an icon, see the pattern that uses it):

| Token | Light | Dark | Use | Contrast, light / dark | Text or icon rule |
|---|---|---|---|---|---|
| `--color-status-running` | `#3B3FB6` | `#A9ACF5` | running-stage icon, progress fill | 8.0:1 / 7.6:1 (`--color-surface`); 6.9:1 / 6.7:1 (`--color-surface-muted`, the track) | stage label as text |
| `--color-status-available` | `#1E7A3C` | `#7CCB8F` | available glyph (heatmap legend, utilisation bar) | as `--color-success` | the word "Available" |
| `--color-status-at-capacity` | `#3B3FB6` | `#A9ACF5` | at-capacity glyph | as `--color-primary` | the words "At capacity" |
| `--color-status-overloaded` | `#B3261E` | `#F2988A` | overloaded glyph, inset cell border, the word "Overloaded" | as `--color-danger`; 4.6:1 / 5.3:1 against `--color-heat-overloaded` | warning glyph and the word "Overloaded" |
| `--color-status-warning` | `#9A5B00` | `#E5B567` | warnings such as "external tools unreachable" | 5.3:1 / 8.6:1 (`--color-surface`); 4.5:1 / 7.5:1 (`--color-surface-muted`) | warning icon and text |

**Heatmap fills (proposal; final when the allocation dashboard is designed).** "None" uses
`--color-surface`. Text is always `--color-text`.

| Token | Light | Dark | Contrast of `--color-text` on it, light / dark |
|---|---|---|---|
| `--color-heat-available` | `#E4E6F7` | `#2B2D4A` | 13.8:1 / 10.9:1 |
| `--color-heat-at-capacity` | `#C3C7EE` | `#3D4180` | 10.4:1 / 7.5:1 |
| `--color-heat-overloaded` | `#F6D2C8` | `#5A2A22` | 12.2:1 / 9.6:1 |

**Reserved for later screens (names fixed, values set when the pattern is detailed):**
`--color-status-gap` (skill gap alert, Potential Gap badge), `--color-tag-mandated`,
`--color-tag-preferred`, `--color-tag-pool-aligned`, `--color-tag-recommended` (origin tags;
each needs a value in both modes, a calculated ratio and an icon or text rule before use).

#### Proposed for redesign (approved direction D)

**Status: proposed.** The user chose direction D, Meridian Violet, on 2026-12-01
([redesign.md §9.1](redesign.md#91-chosen-d--meridian-violet),
[preview](visual-directions/redesign-d-meridian-violet.html)). These are the final colour values
for that direction. They replace the values in the tables above when `frontend-dev` builds the
redesign; until then the tables above stay as they are and describe the current `styles.scss`.
Names marked *new* are added to `styles.scss`; the preview name is in brackets. Ratios are
rounded down to one decimal, light / dark.

| Token | Light | Dark | Use | Contrast, light / dark (against) |
|---|---|---|---|---|
| `--color-background` (`--canvas`) | `#F5F3FF` | `#0F0D17` | lavender canvas around the sheet | n/a |
| `--color-surface` (`--surface`) | `#FFFFFF` | `#16131F` | the sheet, panel, action bar, dialogs, menus, inputs | n/a |
| `--color-surface-muted` (`--surface-muted`) | `#F8F7FD` | `#1E1A2B` | tab track, evidence quotes, drop zone, button and menu-item hover | n/a |
| `--color-row-hover` (`--row-hover`) | `#FAF9FE` | `#1B1726` | table row hover | decorative |
| `--color-row-selected` *new* (`--row-sel`) | `#EDE9FE` | `#2A2245` | selected row, with a 3 px inset `--color-primary` bar on the first cell | bar 4.7 / 8.0 |
| `--color-tab-selected` *new* (`--tab-sel`) | `#EDE9FE` | `#2A2245` | current route tab fill (also weight 600 and a `--color-divider` edge) | see text rows |
| `--color-text` (`--text`) | `#1A1530` | `#EEEBF8` | body text, headings, numbers | 17.5 / 15.5 (`--color-surface`); 16.0 / 16.3 (`--color-background`); 14.8 / 12.6 (`--color-row-selected`) |
| `--color-text-muted`, `--color-text-subtle` (`--muted`) | `#57536B` | `#A9A3BF` | secondary text, layer and source columns, column headers, sidebar items | 7.3 / 7.5 (`--color-surface`); 6.7 / 7.9 (`--color-background`); 6.9 / 7.0 (`--color-surface-muted`); 6.1 / 6.1 (`--color-row-selected`) |
| `--color-border` (`--border`) | `#E6E3F2` | `#2A2539` | row hairlines, tab-track edge | decorative |
| `--color-divider` *new* (`--divider`) | `#D4CFE8` | `#3A3450` | sheet edge, dividers under sticky rows and above the action bar | decorative |
| `--color-border-strong` (`--border-strong`) | `#77718C` | `#7A7390` | input and secondary-button edges, quiet badge, drop zone | 4.6 / 4.0 (`--color-surface`); 4.2 / 4.2 (`--color-background`) |
| `--color-primary` (`--accent`) | `#7C3AED` | `#C4B5FD` | primary fill, brand mark, meter fill, checkbox accent | 5.6 / 9.9 as text on `--color-surface`; 5.1 / 10.4 on `--color-background`; 5.3 / 9.1 on `--color-surface-muted` |
| `--color-primary-hover` (`--accent-hover`) | `#6D28D9` | `#DDD6FE` | primary fill on hover and active | 7.1 / 13.1 (`--color-on-primary` on it) |
| `--color-on-primary` (`--on-accent`) | `#FFFFFF` | `#16131F` | label on `--color-primary` | 5.6 / 9.9 |
| `--color-link` *new* (`--link`) | `#7C3AED` | `#C4B5FD` | links, weight 600 | as `--color-primary` as text |
| `--color-focus-ring` (`--focus`) | `#7C3AED` | `#C4B5FD` | focus outline | 5.6 / 9.9 (`--color-surface`); 5.1 / 10.4 (`--color-background`); 5.3 / 9.1 (`--color-surface-muted`); 5.4 / 9.5 (`--color-row-hover`); 4.7 / 8.0 (`--color-row-selected`, `--color-tab-selected`); 3.4 / 5.0 (`--color-heat-at-capacity`) |
| `--color-status-gap` (`--gap`) | `#9A3412` | `#FDBA74` | Potential gap and skill gap text and ⚠ icon | 6.3 / 9.2 (`--color-status-gap-surface`); 6.1 / 8.8 (`--color-tab-selected`, the Blueprint tab note icon) |
| `--color-status-gap-surface` *new* (`--gap-surface`) | `#FFEDD5` | `#431407` | gap pill fill (coral, orange family, never pink) | text rule: ⚠ icon and the words "Potential gap" |
| `--color-success` (`--success`) | `#15803D` | `#4ADE80` | Ready and done icons | 5.0 / 10.5 (`--color-surface`) |
| `--color-tooltip` *new* (`--tip-bg`) | `#1A1530` | `#EEEBF8` | tooltip fill | n/a |
| `--color-on-tooltip` *new* (`--tip-text`) | `#FFFFFF` | `#0F0D17` | tooltip text | 17.5 / 16.3 |
| `--color-sidebar` *new* (`--sb`) | `#F5F3FF` | `#0F0D17` | sidebar and narrow top bar (same as the canvas) | text 16.0 / 16.3; muted 6.7 / 7.9 |
| `--color-sidebar-text` *new* | `#1A1530` | `#EEEBF8` | current and hovered sidebar item | as `--color-text` |
| `--color-sidebar-muted` *new* | `#57536B` | `#A9A3BF` | other sidebar items | as `--color-text-muted` on `--color-background` |
| `--color-sidebar-current` *new* (`--sb-current`) | `#FFFFFF` | `#1E1A2B` | current sidebar item fill (also weight 600, divider edge, accent icon) | text 17.5 / 14.4; accent icon and focus 5.6 / 9.1 |
| `--color-sidebar-divider` *new* (`--sb-divider`) | `#D4CFE8` | `#2A2539` | current item edge, drawer edge | decorative |
| `--color-status-running`, `--color-status-at-capacity` | `#7C3AED` | `#C4B5FD` | follow `--color-primary` | as `--color-primary` |
| `--color-backdrop` | `rgb(15 13 23 / 55%)` | `rgb(0 0 0 / 60%)` | scrim and dialog backdrop | decorative |

Not changed by D: `--color-danger*`, `--color-success-surface`, `--color-status-available`,
`--color-status-overloaded`, `--color-status-warning` and the heatmap fills keep their values.
Their stated ratios still hold or improve: in light, the new surfaces (`#FFFFFF`, `#F8F7FD`) are
lighter than the ones they were measured on, and in dark they are darker. The light canvas
`#F5F3FF` is a little darker than `#F7F5F0` (luminance 0.907 against 0.914); none of those
colours is used as text on the canvas.

#### C4 diagram colours (proposed, architecture diagram revision 2)

**Status: proposed (Gate 1).** Used only inside the *C4 architecture diagram* pattern. They follow
the C4 convention (dark blue people, blue containers, grey externals) so the picture reads like
an engineering explainer, and they deliberately sit outside the violet brand: the brand colour
stays for selection and focus, which then stand out on the diagram. Preview:
[architecture-diagram-v2.html](visual-directions/architecture-diagram-v2.html). Ratios rounded
down, light / dark.

| Token | Light | Dark | Use | Contrast, light / dark (against) |
|---|---|---|---|---|
| `--color-c4-person` | `#0B3D73` | `#2B5C99` | person head and body | 10.9 / 6.8 (`--color-on-c4` on it) |
| `--color-c4-container` | `#1F5FA8` | `#2E6DB4` | container shapes | 6.4 / 5.3 (`--color-on-c4` on it) |
| `--color-c4-external` | `#6B6B6B` | `#5E5E66` | external system boxes | 5.3 / 6.4 (`--color-on-c4` on it) |
| `--color-on-c4` | `#FFFFFF` | `#FFFFFF` | all text and icons on the three fills | see rows above |
| `--color-c4-outline` | `transparent` | `#8095B5` | 1 px shape edge; dark only, because dark fills are under 3:1 against the canvas | — / 6.0 (`--color-surface`) |
| `--color-c4-boundary` | `#1F5FA8` | `#8FB3E0` | dashed boundary stroke and its label | 5.8 / 8.0 (`--color-c4-boundary-fill`) |
| `--color-c4-boundary-fill` | `#F1F6FC` | `#121A29` | tint inside the boundary | n/a |
| `--color-c4-arrow` | `#475569` | `#A9B4C4` | arrow lines, arrowheads, step circles | 7.1 / 8.3 (`--color-c4-boundary-fill`); 7.5 / 8.8 (`--color-surface`) |
| `--color-on-c4-arrow` | `#FFFFFF` | `#16131F` | step number in its circle | 7.5 / 8.8 |

Revision 3 added six mark tokens (`--color-c4-detail-fill`, `-detail-stroke`, `-bar`, `-dot`,
`-rim`, `-hover`) and `--shadow-c4-node`. Revision 5 removed them from `styles.scss` because
nothing uses them; only the tokens in the table remain, and the sequence diagram uses those.

Text rule: no meaning is carried by these colours alone. Every shape also has its kind text
("Person", "Database · PostgreSQL", "External system") and the legend names each shape.

#### Cloud diagram colours (proposed, architecture diagram revision 5)

**Status: proposed (Gate 1).** Replace the C4 card colours inside the architecture diagram only
(the sequence diagram keeps `--color-c4-*`; the six revision 3 mark tokens and
`--shadow-c4-node` are removed). Colour comes from the product logos; everything
else is neutral, as in Azure Architecture Center diagrams. Preview:
[architecture-diagram-v5.html](visual-directions/architecture-diagram-v5.html). Ratios rounded.

| Token | Light | Dark | Use | Contrast |
|---|---|---|---|---|
| `--color-diagram-tier-fill` | `#F6F6F8` | `#1C1928` | tier box fill | n/a |
| `--color-diagram-tier-border` | `#C9C8D1` | `#3F3A55` | tier box 1 px border | decorative; the label names the tier |
| `--color-diagram-tier-label` | `#3B3848` | `#D9D5E6` | tier label text and icon | 10.6 / 11.6 (tier fill) |
| `--color-diagram-boundary` | `#1F5FA8` | `#8FB3E0` | dashed "Proposed solution" boundary and its label | 6.4 / 8.6 (`--color-surface`) |
| `--color-diagram-line` | `#4B4A55` | `#B4B0C4` | arrow lines and chevrons | 8.8 / 8.5 (`--color-surface`), 8.2 / 7.0 (tier fill) |
| `--color-diagram-step` | `#1A1A1F` | `#EEEBF8` | step circle fill | 17 / 16 (`--color-surface`) |
| `--color-on-diagram-step` | `#FFFFFF` | `#16131F` | step number | 17 / 16 |
| `--color-diagram-tile` | `#FFFFFF` | `#F4F3F8` | logo tile fill; light in dark theme so brand colours keep their meaning | n/a |
| `--color-diagram-tile-border` | `#C9C8D1` | `#57516F` | tile 1 px border | decorative (1.6 light); the logo and the name identify the button, focus and selection use `--color-focus-ring` |
| `--color-diagram-generic` | `#5D5A6B` | `#4A4658` | generic kind icon on a tile | 6.6 / 8.4 (tile) |
| `--color-diagram-external-tile` | `#ECECF0` | `#D9D7E2` | external system tile, grey to mark it outside | icon `--color-diagram-generic` 5.8 / 6.5 |

Logo rule: a brand colour under 2:1 on `--color-diagram-tile` is drawn in `--color-text`
instead (a light-theme value, because the tile stays light). Text rule: tier, origin and gap
are always words (tier label, badge accessible name and title, "Gap" pill); colour adds nothing
that the text does not say.

### Spacing

One scale in 4 px steps plus a half step. Use the token, never a raw value. "More air" comes from
using the larger steps in components.

| Token | Value | Main uses |
|---|---|---|
| `--space-half` | `0.125rem` (2 px) | icon-to-label gap, chip vertical padding |
| `--space-1` | `0.25rem` (4 px) | hint and error distance from the control, stage detail line |
| `--space-2` | `0.5rem` (8 px) | label above control, gap between chips, gap between buttons, input vertical padding |
| `--space-3` | `0.75rem` (12 px) | table cell vertical padding, input horizontal padding, compact button padding, panel title bottom |
| `--space-4` | `1rem` (16 px) | table cell horizontal padding, button padding, panel title top, narrow page and panel padding |
| `--space-5` | `1.5rem` (24 px) | panel padding, first and last table cell inset, gap between fields, state padding, drop-zone padding |
| `--space-6` | `2rem` (32 px) | gap between panels, page header to content, dialog padding, wide page padding |
| `--space-7` | `3rem` (48 px) | gap between page sections |
| `--space-8` | `4rem` (64 px) | page bottom padding, gap before a new page section on wide |

### Sizes

Row heights are **minimums**, never fixed heights, so text still fits under user text spacing
(WCAG 1.4.12) and zoom. On a `<tr>` CSS `height` already acts as a minimum; on every other
element use `min-height`.

| Token | Value | Use |
|---|---|---|
| `--size-header-height` | `3.5rem` (56 px) | the app bar |
| `--size-content-max` | `80rem` | maximum width of the main content column |
| `--size-control-height` | `2.5rem` (40 px) | inputs, selects and standard buttons |
| `--size-control-height-compact` | `2rem` (32 px) | row-action buttons (Edit, Delete, Remove) |
| `--size-control-height-touch` | `2.75rem` (44 px) | the touch control height; below 600 px the *Dialog* footer sets `--size-control-height` to it, so footer buttons reach 44 px (defined in `styles.scss`) |
| `--size-row-height` | `2.75rem` (44 px) | minimum height of a table row that holds buttons |
| `--size-row-height-compact` | `2.5rem` (40 px) | minimum height of a table row without buttons |
| `--size-heat-cell` | `3.5rem` | minimum width of a heatmap cell (proposal) |
| `--size-target-min` | `1.5rem` (24 px) | the smallest target allowed anywhere (WCAG 2.5.8) |
| `--size-stepper-button` *new* | `1.75rem` (28 px) | each − / + button inside a *Number field* (above `--size-target-min`; fits a 40 px field with its border and a `--space-1` inset) |
| `--size-dialog-md` | `40rem` | width of a form dialog on medium and wide screens |
| `--size-dialog-sm` | `28rem` | width of a confirm dialog on medium and wide screens |
| `--size-dialog-lg` | `56rem` | width of a details dialog on medium and wide screens (new, 2026-12-03, Redesign v2; *Dialog* size `lg`) |
| `--size-toast-max` | `32rem` | widest toast on medium and wide screens (new, 2026-12-03, *Toast*); about 70 characters a line at 14 px |
| `--size-focus-ring` | `2px` | focus outline width |
| `--size-focus-offset` | `2px` | gap between the element and its focus outline |
| `--size-focus-offset-inset` | `-2px` | focus ring drawn inside a cell where an outer ring would be clipped or overlap a neighbour |
| `--size-border` | `1px` | standard border width |
| `--size-border-invalid` | `2px` | border width of an input that has an error |
| `--size-progress-height` | `0.375rem` (6 px) | height of a progress bar track |
| `--size-border-drop-zone` | `1px` | dashed border of a file drop zone (was 2 px) |
| ~~`--size-fit-content-min`~~ | removed 2026-12-08 | was the smallest panel row height in fit-to-screen mode; retired with the *Fit-to-screen panel* ([layout audit fixes](../plans/layout-audit-fixes.md)) |
| ~~`--size-sticky-head-offset`~~ | removed 2026-12-08 | was the panel body's `scroll-padding-top`; the view's scroll root (`rm-view` content, ADR 0035) already sets `scroll-padding-top` for the sticky table header |
| `--size-draft-text-height` | `12rem` (192 px) | fixed height of the scroll area that holds an agent's draft text; the page never grows as lines stream in (new, 2026-12-04, *Agent draft*) |
| `--size-option-list-max-height` | `20rem` (320 px) | tallest an opened *Option list* grows (about 7 options at 40 px plus padding); shorter when the viewport leaves less room, then it scrolls (new, 2026-12-08, *Option list*) |

A row with buttons (44 px) leaves 6 px above and below a 32 px compact action, so buttons never
touch the hairlines. Measured in the layout audit: at 1920 × 1080 all 10 seeded team members fit with no scroll, including chips like "C# 5 · 10 yrs" (each row is 56 px; the last row ends at y=915). At 1366 × 768 rows wrap to 56-73 px and the list scrolls (last row at y=1006).

**Breakpoints.** CSS custom properties cannot be used in media queries, so the breakpoints are
Sass variables in one partial (location is frontend-dev's choice), used by every component:

| Name | Range | Sass variable |
|---|---|---|
| narrow | below 600 px | (default, mobile first) |
| medium | 600 px to 1023 px | `$breakpoint-medium: 600px` |
| wide | 1024 px and up | `$breakpoint-wide: 1024px` |
| ~~fit (height condition)~~ | removed 2026-12-08 with the *Fit-to-screen panel* | ~~`$breakpoint-fit-height`~~ |

**Fit-to-screen media query** (retired 2026-12-08; every page uses one scroll root, ADR 0035, so
nothing needs a height condition. Kept below for history): `(min-width: 1024px) and (min-height: 640px)`,
written once as a Sass mixin (for example `@include fit-to-screen { … }`) in the breakpoints
partial, so every page and panel uses the same rule. Inside it, pages use the *Fit-to-screen
panel* pattern; outside it, every page scrolls normally. 640 px leaves a 1366 × 768 laptop
browser (about 650 px of viewport) in fit mode, and puts a 1920 × 1080 screen at 200 % zoom
(960 × 540 CSS px) in page-scroll mode.

Layouts must also reflow at 320 CSS px wide (400 % zoom, WCAG 1.4.10) without horizontal
scrolling. The narrow layout covers this; a table does not reflow at 320 px, so tables are used
from 600 px up only (see *Data table*).

### Typography

One family, **Source Sans 3** (product owner decision, 2026-12-02), self-hosted from an
`@fontsource` package ([ADR 0028](../adr/0028-self-hosted-web-fonts-from-fontsource-packages.md),
[docs/dependencies/fonts.md](../dependencies/fonts.md)), latin subset, `font-display: swap`:

| Family | Weights loaded | Files |
|---|---|---|
| Source Sans 3 (`@fontsource/source-sans-3`) | 400, 600 | `latin-400.css`, `latin-600.css` |

No other font family is loaded: Inter and Source Serif 4 are retired. Headings use 600
(`--font-weight-semibold`); the design uses no weight that is not loaded, so the browser never
fakes a bold. Frontend-dev swaps the packages and updates the dependency note and ADR 0028.

| Token | Value | Use |
|---|---|---|
| `--font-family-base` | `"Source Sans 3", "Source Sans 3 Variable", "Segoe UI Variable Text", "Segoe UI", system-ui, -apple-system, Roboto, "Helvetica Neue", Arial, sans-serif` | all text, all headings and all numbers |
| `--font-family-display` | removed; headings use `--font-family-base` | none |
| `--font-family-mono` | `ui-monospace, "Cascadia Mono", "SF Mono", Consolas, monospace` | file sizes or IDs where a monospace look is wanted (rarely; numbers stay in Source Sans 3) |
| `--font-size-xs` | `0.75rem` (12 px) | column headers, hints, errors, chips, legend; **the smallest text allowed** |
| `--font-size-sm` | `0.8125rem` (13 px) | labels, intro text, stage detail, breadcrumb, buttons |
| `--font-size-md` | `0.875rem` (14 px) | body text, table cells, `h3` |
| `--font-size-lg` | `1.125rem` (18 px) | `h2` and dialog titles |
| `--font-size-xl` | `1.75rem` (28 px) | `h1` page title |
| `--font-size-input` | `1rem` (16 px) below 600 px; `--font-size-md` (14 px) from 600 px | text inside inputs. Redefined in a media query on `:root` (the query itself cannot use a custom property). 16 px stops iOS zooming on focus |
| `--line-height-tight` | `1.25` | headings, chips |
| `--line-height-base` | `1.57` (22 px on 14 px) | body text, hints, messages |
| `--font-weight-regular` | `400` | body text |
| `--font-weight-medium` | alias of `600` (`--font-weight-semibold`); no 500 is loaded | row names, nav links, buttons, labels, column headers |
| `--font-weight-semibold` | `600` | `h1`, `h2`, `h3`, current nav link, proficiency badge |
| `--font-numeric` | `tabular-nums` | the value of `font-variant-numeric` for every number in a table, count or progress label; numbers are right-aligned in their column |

Where the face goes: Source Sans 3 semibold for `h1` (`--font-size-xl`), `h2`
(`--font-size-lg`), dialog titles, the wordmark and `h3` (`--font-size-md`); `--font-weight-medium`
(which is 600) for table headers (`--font-size-xs`, sentence case); regular for the rest, including all numbers. The
fallback stack keeps tabular digits (Segoe UI, San Francisco), so layout holds before the font
loads.

**Condition for frontend-dev** (from the font evaluation): check in the first build that
`font-variant-numeric: tabular-nums` makes "111" and "888" the same width in Source Sans 3. If
not, stop and report to solution-architect.

Body text is 14 px with a 22 px line. Text must stay readable with user text spacing overrides
(WCAG 1.4.12): no fixed heights on text containers.

### Elevation and shape

| Token | Light | Dark | Use |
|---|---|---|---|
| `--radius-xs` | `6px` | same | heatmap cells, legend swatches, nav-link hover fill, quiet-button hover fill |
| `--radius-sm` | `8px` | same | buttons, inputs, chips, toast, error summary, drop zone |
| `--radius-md` | `12px` | same | panels, table frames, state blocks, dialogs |
| `--radius-pill` | `999px` | same | progress track and proficiency badge only |
| `--shadow-raised` | `0 1px 2px rgb(28 27 25 / 6%)` | `none` | panels and table frames, always together with their 1 px `--color-border` edge |
| `--shadow-dialog` | `0 16px 40px rgb(28 27 25 / 16%)` | `0 0 0 1px rgb(237 232 222 / 12%), 0 16px 40px rgb(0 0 0 / 55%)` | dialogs and the toast; in dark the first layer is a faint light ring because a dark shadow does not show on dark paper |
| `--shadow-focus-field` *new* | `0 0 6px 1px rgb(124 58 237 / 28%)` | `0 0 8px 1px rgb(196 181 253 / 30%)` | the soft glow of a focused text field, input, select or textarea, always together with a `--color-focus-ring` border (see *Focus* in Global rules). Tinted from `--color-focus-ring` (direction D values) at low alpha. Decorative: the border change carries the state. Dark is a light tint because a dark shadow does not show on dark paper |

Nested shapes use a smaller radius than their container (an 8 px chip inside a 12 px panel).
Shadows are decorative. Every surface keeps its 1 px border, so nothing depends on a shadow, and
forced-colours mode (which drops shadows) keeps the edges.

### Motion

| Token | Value | Use |
|---|---|---|
| `--motion-duration-fast` | `140ms` | hover and focus colour changes |
| `--motion-duration-base` | `200ms` | dialog fade-in, toast entering |
| `--motion-easing-standard` | `cubic-bezier(0.2, 0, 0, 1)` | all transitions |

Under `@media (prefers-reduced-motion: reduce)`, `styles.scss` sets both durations to `0ms`,
and the loading spinner stops rotating (its text label still says what is happening). No
information is conveyed by motion alone.

### Global rules for `styles.scss`

- `:root`: `color-scheme: light dark`; light token values; then one dark-token mixin applied by
  `:root[data-theme='dark']` and by
  `@media (prefers-color-scheme: dark) { :root:not([data-theme='light']):not([data-theme='dark']) { ... } }`,
  redefining only colour and shadow tokens. `data-theme` is set by the theme service (and pre-boot
  by `index.html`).
- `body`: `--font-family-base`, `--font-size-md`, `--line-height-base`, `--color-text` on
  `--color-background`. `h1`, `h2`: `--font-family-display`, `--font-weight-semibold`.
- **Focus**: every focusable element uses `:focus-visible { outline: var(--size-focus-ring)
  solid var(--color-focus-ring); outline-offset: var(--size-focus-offset); }`. Never
  `outline: none` without this replacement. An `outline` (not a `box-shadow`) is used so the
  ring survives Windows forced-colours mode and follows `border-radius`. Inside a table or
  heatmap cell where the outer ring would be clipped or overlap a neighbour, use
  `outline-offset: var(--size-focus-offset-inset)`.
- **Scrollbars** (2026-12-16): a scroll region inside a panel or dialog uses the thin, token-coloured
  scrollbar (`styles/_scrollbar.scss`, `scrollbar.thin`: `--color-border-strong` thumb, transparent
  track); never hard-coded colours. First users: the document preview viewers.
- **Links and navigation text** (user decision, 2026-12-15, final): no text underline, ever: not
  at rest, not on hover, not on focus. This covers every `<a>` and every link-style button:
  table row links, nav links, the breadcrumb and back link, standalone links, error-summary
  items and risk-finding links. One rule in `styles.scss` (`a`, plus the link-style button
  class) with `text-decoration: none` in every state, and no `text-decoration` in any
  component stylesheet (this replaces the old global `a:hover, a:focus-visible` underline and
  the `data-table.row-link` `$underline` default).
  - **Rest**: `color: var(--color-link)` (same value as `--color-primary`), weight
    `--font-weight-semibold`. Identified by that colour, the weight and the context (a table
    name cell, `<nav>`, a line of its own).
  - **Hover** (replaces the underline): `color: var(--color-primary-hover)`, transition
    `--motion-duration-fast`. Light `#6D28D9` on `--color-surface` 7.1:1 (rest `#7C3AED` is
    5.6:1); dark `#DDD6FE` 13.1:1 (rest `#C4B5FD` 9.9:1). In a table the row also fills
    `--color-row-hover`, so the shift is read together with the fill. Standalone links keep
    the trailing arrow on hover and focus (decoration; the link works without it).
  - **Focus**: the global focus ring only (`:focus-visible`, `--color-focus-ring`, 5.6 / 9.9:1
    on `--color-surface`). The text keeps its rest colour; the ring is the indicator.
  - **Muted breadcrumb and back link**: rest `--color-text-muted`, weight regular; hover
    `--color-text` (colour shift, no underline). They are identified by context: a
    `<nav aria-label="Breadcrumb">`, a "/" separator between items and the current page as
    plain `--color-text` text with `aria-current="page"`.
  - **Error summary item**: see *Error summary* (danger colour, hover `--color-danger-hover`).
  - **Not by colour alone (WCAG 1.4.1)**: a link that is not inside a sentence is identified
    by its context and needs no further cue. A link inside running text would need a 3:1
    contrast with the surrounding text, and it has only 3.1:1 in light (`#7C3AED` on `#1A1530`
    text) and 1.6:1 in dark (`#C4B5FD` on `#EEEBF8`), where weight does not count. So **no link
    sits inside a sentence**: write it as a standalone link on its own line, at the end of the
    paragraph or in a list ("Go to the blueprint"). No new token.
  - **Forced colours**: links stay `LinkText` (see the Forced colours table); context carries
    identification there too.
- **Focus of text fields** (user decision, 2026-12-08): text inputs, selects and textareas do
  not draw the outline. On `:focus` (a click or a key press; `:focus-visible` matches text
  fields on a click anyway) they get `border-color: var(--color-focus-ring)` and
  `box-shadow: var(--shadow-focus-field)`; the border stays 1 px, so nothing moves. Selector
  (one rule, in `styles.scss`): `input` except the types `checkbox`, `radio`, `range`, `file`,
  `color`, `button`, `submit`, `reset`, `image`; plus `select` and `textarea`. Checkboxes,
  radios, buttons, links, tabs, rows and everything else keep the outline on keyboard focus.
  An invalid field keeps its `--color-danger` border (its own rule is more specific) and gets
  the glow. The outline is kept but transparent (`outline: var(--size-focus-ring) solid
  transparent`), so forced-colours mode can show it (see the Forced colours table).
  WCAG 2.2 AA: **2.4.7 Focus Visible**: the focused field changes border colour and gains a
  glow; the border is the indicator, the glow only helps. **1.4.11 Non-text contrast**: the
  focused border `--color-focus-ring` against `--color-surface` is 5.6:1 light (`#7C3AED` on
  `#FFFFFF`) and 9.9:1 dark (`#C4B5FD` on `#16131F`); both pass 3:1. Against the resting
  border `--color-border-strong` the change is only 1.2:1 light (`#77718C` to `#7C3AED`) and
  2.4:1 dark (`#7A7390` to `#C4B5FD`): the hue, the glow and the caret together make focus
  clear, and WCAG asks for the indicator to contrast with its surroundings, not with the
  previous state. The caret stays visible on `--color-text`. Not hover-only; the field is
  already 40 px tall (target size 2.5.8).
  Developer, in `src/web/src/styles.scss`: add `--shadow-focus-field` to `:root` (light, near
  `--color-focus-ring`, ~line 27) and to the `dark-tokens` mixin (~line 190), then below the
  global `:focus-visible` rule (~line 335):
  ```scss
  $text-field-selector: "input:not([type='checkbox'], [type='radio'], [type='range'], [type='file'], [type='color'], [type='button'], [type='submit'], [type='reset'], [type='image'])", 'select', 'textarea';

  #{$text-field-selector} {
    &:focus {
      border-color: var(--color-focus-ring);
      outline: var(--size-focus-ring) solid transparent;
      box-shadow: var(--shadow-focus-field);
    }
  }
  ```
  and inside the existing `@media (forced-colors: active)` block:
  ```scss
  #{$text-field-selector} {
    &:focus {
      outline-color: Highlight;
    }
  }
  ```
  **Dropdowns (2026-12-08)**: the themed select trigger is a `div` with `role="combobox"`, not a
  native control, so `$text-field-selector` gains `"[role='combobox']"` as a fourth entry. The
  combobox field is an `input` and is already covered. Both keep the border and glow while their
  list is open, because focus stays on the trigger (`aria-activedescendant`).
  Nothing is removed from component stylesheets: the global `:focus-visible` rule stays for
  every other control, and `_control.scss`, `estimate-editor.component.scss` need no change
  (their `[aria-invalid='true']` rules out-rank the new rule, the resting borders lose to it
  only while focused). Add a `styles.scss`-level check to the layout audit or a spec that a
  focused `rm-text-field` input has the `--color-focus-ring` border.
- **Numbers**: every number in a table, count or progress label uses `--font-numeric`.
- **`.visually-hidden`**: the standard clip pattern, for text that screen readers need and
  sighted users do not (for example "Error:" before an error message).
- **Forced colours** (`forced-colors: active`): chips, buttons, panels, table frames and the
  error summary keep a `1px` border (transparent where the design has none); borders that carry
  meaning use system colours. The browser replaces background and text colours, so anything
  that is told apart only by a fill disappears. Inside `@media (forced-colors: active)` these
  elements set explicit system colours (no token values, no `forced-color-adjust: none`):
  | Element | Needs | Why |
  |---|---|---|
  | Current-page nav link | `border-bottom-color: Highlight` (underline kept at its normal width) and `color: Highlight`; keep `aria-current="page"` | the indicator is an underline and a `--color-surface-muted` fill; the fill is dropped |
  | Focus ring | `outline-color: Highlight` (keep the width and offset) | keeps it visible on every surface |
  | Text field, select, textarea (focused) | `outline-color: Highlight` (the 2 px outline is transparent otherwise) | the glow is a shadow and the border colour is replaced by the system colour, so the outline is the only focus signal |
  | Option list panel | `border: 1px solid CanvasText` | the shadow is dropped |
  | Number field stepper button | transparent 1 px border becomes `border-color: Highlight` on hover; icon `ButtonText`, disabled icon `GrayText` | the hover fill and the disabled opacity are dropped |
  | Option list: active option | `outline-color: Highlight` on its inset outline | the hover fill is dropped |
  | Option list: selected option | no rule needed; the check icon (`currentColor`) and weight 600 stay | the `--color-row-selected` fill is dropped |
  | Primary and danger button | `border: 1px solid ButtonText`; text `ButtonText` on `ButtonFace` | fill is the only edge |
  | Quiet button hover and focus | `border-color: Highlight` on hover | the hover fill is dropped |
  | Table row hover | no rule needed (decoration only); header row keeps `border-bottom: 1px solid CanvasText` | header is set apart by fill |
  | Panel, table frame, dialog | `border: 1px solid CanvasText` | shadow and fill are dropped |
  | Chip | `border: 1px solid CanvasText` | the fill is dropped; the label text stays |
  | Error summary, inline alert, toast | `border: 1px solid CanvasText`; the icon and text stay | `--color-danger-surface` and `--color-success-surface` are dropped; the icon and text already carry the meaning |
  | Progress bar and utilisation heatmap cell | track and cell `border: 1px solid CanvasText`; fill `Highlight`; heat cells keep their text label | fills are dropped; the percentage text is the signal |
  | File drop zone | dashed border `CanvasText`; `Highlight` while dragging over | fill is dropped |
  | Links | leave to the browser (`LinkText`) | do not override |
  A new screen that signals state with a fill, shadow or token colour adds its row here.

## Patterns

Each pattern: purpose, anatomy, states, keyboard, ARIA, copy rules, implementing component.
Components live in `src/web/src/app/shared/ui/<name>/` and take inputs and emit outputs only
(no services, no HTTP).

### App shell

- **Purpose**: the frame around every routed page.
- **Anatomy**: a "Skip to main content" link (first focusable element, visible on focus), a
  56 px (`--size-header-height`) header on `--color-surface` with a `--color-border` hairline
  below, holding the product name "PlanForge" (text, not a heading: each page owns its `h1`) in
  `--font-family-display`, then `<nav aria-label="Main">` with one link per module (links 36 px
  high, `--font-weight-medium`, `--radius-xs` hover fill in `--color-surface-muted`), and
  `<main id="main-content" tabindex="-1">` holding the router outlet. The content column is at
  most `--size-content-max`.
- **States**: the nav link of the current route has `aria-current="page"` and an indicator that
  is not colour only: `--color-surface-muted` fill, `--font-weight-semibold` and a 2 px
  `--color-primary` bottom border (a state bar, not a text underline). Other nav links follow
  the *Links and navigation text* rule: no text underline on hover (hover is the
  `--color-surface-muted` fill).
- **Keyboard**: Tab order is skip link, nav links, then page content. The skip link moves focus
  to `<main>`.
- **Document title**: each route sets `<page name> · PlanForge` (Angular route `title`).
- **Toast host** (2026-12-03): the shell renders `rm-toast-host` once, after `<main>` in the
  DOM, so Tab reaches a toast after the page content (see *Toast*).
- **Implementation**: `core/layout/` (an app singleton, not `shared/`). Links, in order:
  "Resource pool" (`/resource-pool`), "Skills" (`/skills`) and "Projects" (`/projects`);
  Projects is current on `/projects` and every route below it.
- **Fit-to-screen mode** (retired 2026-12-08 with the *Fit-to-screen panel*): the shell is a grid `height: 100dvh`,
  rows `auto minmax(0, 1fr)`; `<main>` has `overflow-y: auto` as a safety valve, so content is
  never clipped when the window is smaller than a page's minimum. Outside fit mode the shell
  is unchanged and the document scrolls.

### Page header and panel

- **Page header**: optional breadcrumb or back link (`--font-size-sm`), then one line with the
  `h1` (Source Serif 4, `--font-size-xl`), the count beside it in `--color-text-muted`, and the
  page actions right-aligned; then the intro in `--font-size-sm`, `--color-text-muted`, at most
  `44rem` wide; `--space-6` before the content. Narrow: the header stacks and the primary action
  is full width under the intro.
- **Panel**: `--color-surface`, 1 px `--color-border`, `--radius-md`, `--shadow-raised`. Its title
  (`h2`, Source Serif 4, `--font-size-lg`) sits inside with `--space-4` above, `--space-3` below
  and `--space-5` from the left edge. Panel padding `--space-5` (narrow: `--space-4`). Gap
  between panels, side by side or stacked: `--space-6`.
- **Implementation**: styles in the page and feature components; no shared component. A panel
  that holds a list uses the *Fit-to-screen panel* below.

### Fit-to-screen panel

**Retired 2026-12-08** ([layout audit fixes](../plans/layout-audit-fixes.md), ADR 0035): every
routed page renders `rm-view`, whose content area is the only scroll root. `rm-fit-panel`
stays as a plain bordered panel (header slot, body slot, `overflow: clip` so a sticky table
head still sticks to the view's scroll root); it no longer measures overflow, makes its body a
focusable region, or offers `reveal()`. Callers scroll a row into view with
`element.scrollIntoView({ block: 'nearest' })`. The text below is kept for history.

New (2026-11-30, [skills.md](skills.md), [resource-pool.md §5.1](resource-pool.md#51-resource-pool-resource-pool-pagesresource-pool-page),
[projects.md §5.1 and §5.2](projects.md#5-screens)).

- **Purpose**: keep each screen's sections in view on a desktop. A panel is sized to the
  viewport; a long list scrolls inside the panel while the panel's heading, count and actions
  stay visible. The page itself does not scroll.
- **When it applies**: only inside the fit-to-screen media query (wide, ≥ 1024 px, **and** at
  least 640 px tall). Outside it (medium, narrow, short windows, 200 % zoom on 1080p) every
  panel is as tall as its content, nothing scrolls inside a panel, and the page scrolls as
  before. One scroll context at a time: never a scrolling panel inside a scrolling page on
  small screens.
- **Anatomy**: a *panel* (surface, border, radius, shadow as above) laid out as a flex column:
  - **Header** (does not scroll): the panel `h2`, its count or explanation, and any panel
    actions. Padding as the panel title. Optional: when the page header already holds the
    title, count and actions (Projects list), the panel has no visible header; its `h2` stays
    visually hidden and still names the region.
  - **Body** (scrolls): `overflow-y: auto; min-height: 0; flex: 1 1 auto`. Holds the table,
    record list, cards, form blocks or a state.
  - The panel itself: `max-height: 100%`, `align-self: start`, `overflow: hidden` (clips the
    corners). It is **as tall as its content** and at most as tall as its grid row, so a short
    list, an empty state, loading or an error gives a short panel, never a large empty box.
- **Page layout in fit mode**: the routed page is a grid that fills `<main>` (`height: 100%`),
  rows `auto` for each header, status or progress region, then the panel row
  `minmax(var(--size-fit-content-min), 1fr)`. Side-by-side panels share the panel row as
  columns. Page padding `--space-6`, including the bottom. If the window is smaller than the
  page's minimum, `<main>` scrolls (App shell): nothing is clipped.
- **Scroll region (accessibility)**: while the body overflows (measured, for example with a
  `ResizeObserver` comparing `scrollHeight` with `clientHeight`, not guessed from an item count)
  it has `tabindex="0"`, `role="region"` and `aria-labelledby` pointing at the panel heading,
  so a keyboard user can Tab to it and scroll with Arrow keys, Page Up/Down, Home, End and
  Space (native), and a screen reader announces it by name (WCAG 2.1.1, 4.1.2). When it does
  not overflow it has none of the three, so there is no empty tab stop. Its tab position is
  after the panel header's actions and before the first control in the body.
- **Focus ring**: the body draws the global focus ring inset (`--size-focus-offset-inset`) so the
  panel's clipping does not hide it; controls inside keep their normal ring, inset where an
  outer ring would be clipped.
- **Focus and scrolling**: a control focused programmatically uses `focus()` without
  `preventScroll`, so the browser scrolls it into view inside the body (AC: focus moved into a
  panel by an action is visible). To show a changed row without moving focus (a row just
  added, a group just confirmed), the owner calls the panel's `reveal(element)`, which uses
  `scrollIntoView({ block: 'nearest' })`. No smooth scrolling (motion rule). With a sticky
  table header, `scroll-padding-top: var(--size-sticky-head-offset)` keeps the target clear of
  it (WCAG 2.4.11).
- **Scroll cue**: no custom shadow or indicator. The count in the header, the native scrollbar
  and the row cut off at the panel's bottom edge show that there is more.
- **Reflow and zoom** (WCAG 1.4.10): at 200 % zoom on a 1920 × 1080 screen (960 × 540 CSS px)
  and at 400 % (320 px) the query does not match, so content reflows into normal page scroll.
  Text spacing (1.4.12) only makes panels taller; the body scrolls, nothing is cut.
- **Forced colours**: the panel border becomes `CanvasText`; the body's focus ring uses
  `Highlight` (global rule). No colour carries meaning.
- **Implementation**: `shared/ui/fit-panel/` (`rm-fit-panel`), presentational, no services.
  Content projection with two slots (header, body); input `labelledBy` (the id of the
  projected heading). It owns the overflow measurement, the region attributes and
  `reveal(element)`. The component that owns the heading today keeps it and wraps its content
  in `rm-fit-panel`. Fit-mode styles sit inside the shared media-query mixin only.

### Button

- **Purpose**: every action. Links (`<a>`) are for navigation only.
- **Anatomy**: a native `<button>` with visible text; an optional leading icon is decorative
  (`aria-hidden="true"`) with `--space-2` between icon and label.
- **Type**: `--font-size-sm`, `--font-weight-medium`, radius `--radius-sm`. Gap between buttons
  in a group: `--space-2`.
- **Variants**:
  | Variant | Fill | Text | Border | Use |
  |---|---|---|---|---|
  | primary | `--color-primary` (hover `--color-primary-hover`) | `--color-on-primary` | none (transparent 1 px for forced colours) | the one main action of a page or dialog |
  | secondary | `--color-surface` | `--color-primary` | 1 px `--color-border-strong` | Cancel, Edit (page header), Add skill, Try again |
  | danger | `--color-danger` (hover `--color-danger-hover`) | `--color-on-danger` | none (transparent 1 px) | the confirm button of a destructive action only |
  | quiet | transparent; hover fill `--color-surface-muted`, radius `--radius-xs` | `--color-primary` | none | **row actions inside a table** (Edit, Delete, Cancel upload, Retry upload, Remove, Refresh status), so a row does not turn into a wall of boxes |
- **Sizes**: standard height `--size-control-height` (40 px), padding `0 --space-4`; compact
  `--size-control-height-compact` (32 px), padding `0 --space-3`, for row actions. Never smaller
  than `--size-target-min` in either direction. Confirm buttons in dialogs keep their fills.
- **States**: default, hover, focus-visible (focus ring), active, **busy**. Busy: the text
  changes to the busy label (for example "Saving…"), a decorative spinner appears before it,
  and the button gets `aria-disabled="true"` and ignores activation. Do not use the `disabled`
  attribute for busy buttons: it drops focus to `<body>`.
- **Accessible name**: the visible text. When the visible text needs context ("Edit" in a table
  row), use `aria-label` that **starts with the visible text** ("Edit Rahul Mehta"), so voice
  control still works (WCAG 2.5.3).
- **Contrast**: primary text 8.1:1 / 8.3:1 (light / dark); quiet text 8.0:1 / 7.6:1 on
  `--color-surface` and 6.9:1 / 6.7:1 on its hover fill; secondary edge 4.5:1 / 4.3:1.
- **Copy**: a verb, sentence case, no full stop: "Add team member", "Save", "Delete".
- **Implementation**: `shared/ui/button/`, an attribute component on the native element
  (`button[rmButton]`) with inputs `variant` (`primary | secondary | danger | quiet`), `size`
  (`standard | compact`), `busy` (boolean) and `busyLabel` (text). **Changed**: sizes,
  type, radius and the quiet variant's use in tables.

### Icon button tooltip

- **Purpose**: shows the name of an icon-only button (and its shortcut) to sighted pointer and
  keyboard users. It is never the only source of the name: the button's `aria-label` is.
- **Anatomy**: `button[rmIconButton]` (`shared/ui/icon-button/`, 32 × 32 px; the number field's
  stepper buttons are 28 px) with inputs `label` (required) and `shortcut`. Two copies of the
  text: a permanent `visually-hidden` span inside the button, the target of its
  `aria-describedby`, so the description exists at rest; and the visible tooltip, `aria-hidden`,
  rendered only while shown.
- **Placement**: the visible tooltip renders in the **top layer** through the CDK connected
  overlay with `usePopover: 'inline'` (the same mechanism as the [Option list](#option-list-select-and-combobox),
  ADR 0045). No `overflow` ancestor (dialog body, details panel, table scroller) can clip it and
  it sits above an open modal dialog. Preferred position: below the button, centred (below, so a
  sticky table header never covers it). When that does not fit the viewport it tries below with
  left edges aligned, below with right edges aligned, then the same three above; if none fits it
  is pushed inside the viewport, at least `--space-2` (8 px) from its edge. It follows scroll.
  Positions live in `tooltip-positions.ts`; callers never choose a side (`tooltipAlign` is
  retired).
- **Look**: fill `--color-tooltip`, text `--color-on-tooltip` (17.6:1 light / 16.4:1 dark),
  `--font-size-sm`, `--font-weight-regular`, `--line-height-tight`, padding
  `--space-1 --space-2`, `--radius-xs`, one line; `max-width: calc(100vw - 2 * var(--space-2))`,
  after which it wraps (reflow at 320 px). A transparent `--space-1` hit area above and below
  the text bridges the gap to the button.
- **Behaviour (WCAG 1.4.13)**: opens on pointer enter and on keyboard focus. Stays open while
  the pointer is over the button or the tooltip (moving between them keeps it) or the button has
  focus. Closes on pointer leaving both, on blur, on Escape and on activating the button (so it
  never covers a menu or panel the button opens). No delays, no animation. It never takes focus
  and is not a Tab stop.
- **No hover**: under `(hover: none)` the visible tooltip is not shown; the `aria-label` is the
  name.
- **Forced colours**: `Canvas` fill, `CanvasText` text and a `--size-border` `CanvasText` border.
- **Implementation**: `shared/ui/icon-button/` (only `shared/ui/` imports the CDK, ADR 0045).

### Form field (text, number, select, text area)

- **Purpose**: one labelled input with its hint and its error.
- **Anatomy** (top to bottom): label (`--font-size-sm`, `--font-weight-medium`, `--space-2`
  above the control), error message (`--color-danger`, `--font-size-xs`, only when there is an
  error), hint (`--color-text-muted`, `--font-size-xs`, optional), then the control (min height
  `--size-control-height`, 1 px `--color-border-strong` border, `--radius-sm`, padding
  `--space-2 --space-3`, text `--font-size-input`). Hint and error sit `--space-1` from the
  control. `--space-5` between fields. The error sits above the control so it is not hidden by
  the on-screen keyboard or an autocomplete popup.
- **Kinds**:
  - **Text field**: `<input type="text">`.
  - **Number field** (changed 2026-12-08, [plan](../plans/number-fields.md); stepper at the
    ends 2026-12-15, [plan](../plans/number-field-stepper-ends.md)):
    `<input type="text" inputmode="decimal" role="spinbutton">`. Never `type="number"` anywhere
    in the app: it changes values on mouse-wheel scroll, reads badly in screen readers and draws
    browser spinners that differ per browser; with `type="text"` there are no native spinners to
    hide. The text is **centred** between the − and + buttons (a quantity picker: the value
    sits between the two actions that change it; tables keep right-aligned numbers) and uses
    `--font-numeric`. The field accepts any
    text; the owning form converts it. No HTML `step`, `min` or `max` attributes (invalid on a
    text input); limits are stated in the hint, from API values, and enforced by the API. A
    pre-filled value is shown in its shortest form (40, 37.5; never 40.00) with a dot as the
    decimal separator. `inputMode` is `decimal` (default) or `numeric` (whole numbers).
    - **Width**: sized to its content, not the row. The input is
      `calc(var(--number-field-chars) * 1ch + 2 * var(--size-stepper-button) + 4 * var(--space-1) + 2 * var(--size-border))`
      wide (`1ch` is one tabular digit at `--font-size-input`), `max-width: 100%`. The
      component sets `--number-field-chars` from its `chars` input (at least 2). Label, hint and
      error keep the full row width.
    - **Stepper**: two icon buttons inside the two ends of the input: `[ (−)   37.5   (+) ]`.
      DOM order is − button, input, + button, so reading order matches the screen. Each is
      `--size-stepper-button` square, `--space-1` from its border (logical
      `inset-inline-start` / `inset-inline-end`), vertically centred; the input keeps the
      border and focus glow and has `padding-inline: calc(var(--size-stepper-button) + 2 * var(--space-1))`
      on both sides, so text never runs under them. Tooltips place themselves (see
      [Icon button tooltip](#icon-button-tooltip)). Look: transparent, `--radius-xs`, icon `minus` /
      `plus` (Lucide, 16 px, `--color-text-muted`, 7.3:1 / 7.5:1 on `--color-surface`); hover
      fill `--color-surface-muted` (icon 6.9:1 / 7.0:1). Disabled: `disabled` attribute,
      opacity 0.6, `cursor: not-allowed`; the button also stops responding, so opacity is not the
      only signal. Names: "Decrease {label}", "Increase {label}" with the label's first letter
      lower-cased ("Increase weekly capacity (hours)"); they start with the action verb, which
      voice control users say. The buttons have `tabindex="-1"`: the APG spin button pattern
      puts the keys in the field (ArrowUp, ArrowDown), so keyboard and screen reader users never
      need them, and two extra tab stops per field would slow every form. `mousedown` is
      prevented so a click keeps focus (and the focus glow) in the input.
    - **Stepping**: ArrowUp / ArrowDown in the input, or a click, add or subtract `step` from the
      typed value, keep its fraction (37.5 + 1 = 38.5, no snapping), clamp to `min`/`max`, round
      to the larger decimal count of the value and the step, and write the shortest form back as
      if typed (`valueChange` fires). Empty or non-numeric text steps to `min` (or `step` when
      there is no `min`). Above `max`, decrease goes to `max`; below `min`, increase goes to
      `min`. − is disabled when the value is at or below `min`, + at or above `max`; both when
      `readonly`. Typing stays free; the stepper never rejects text.
    - **ARIA**: `role="spinbutton"`, `aria-valuemin`/`aria-valuemax` when set, `aria-valuenow`
      only while the text is a number, `aria-readonly="true"` when read-only.
  - **Select field** (changed 2026-12-08, ADR 0045): a themed select-only combobox. The closed
    control looks like a text field with the chosen option's label (or the placeholder in
    `--color-text-muted`) and a decorative `chevron` icon at the right edge (`--space-3` inset);
    it opens an *Option list*. A placeholder ("Select", "All people") is the first option, with
    an empty value, when the field has no default. No native `<select>` is used anywhere.
  - **Combobox field** (new 2026-12-08): a text input that suggests values from a list and
    keeps free text ("pick or type"). Same look as the text field plus a 24 × 24 px chevron
    button inside the right edge (`tabindex="-1"`, opens the full list for pointer users;
    keyboard users press Alt+ArrowDown). Typing filters the *Option list*.
  - **Text area**: native `<textarea>` with a `rows` input (default 8), `resize: vertical`, no
    `maxlength`; Enter adds a line and never submits.
- **States**: default; focus (`--color-focus-ring` border plus `--shadow-focus-field`, no outline;
  see *Focus of text fields* in Global rules); **invalid**: border `--size-border-invalid`
  `--color-danger`, `aria-invalid="true"`, and the error text visible with a leading
  visually hidden "Error:". The border change is never the only signal.
- **ARIA**: `<label for>` linked to the control's `id`. `aria-describedby` lists the hint id,
  then the error id when present. Fields are not marked with an asterisk: when every field of a
  form is required, the form says so once at the top.
- **Copy**: label is a noun in sentence case ("Name", "Weekly capacity (hours)"). Hints state a
  fact the user needs before typing. Error messages from the API are shown **verbatim**; the UI
  writes its own text only for problems the API never sees.
- **Implementation**: `shared/ui/field-shell/`, `text-field/`, `number-field/`, `select-field/`,
  `combobox-field/`, `text-area-field/`. **Changed**: control height, text size token, padding,
  radius, label and hint type, spacing; 2026-12-08 the select is themed, the combobox is new,
  and the number field is content-width and has a stepper; 2026-12-15 the stepper moves to the
  two ends and the value is centred.

### Option list (select and combobox)

New (2026-12-08, [plan](../plans/themed-dropdowns.md),
[ADR 0045](../adr/0045-themed-dropdowns-on-angular-aria-and-cdk-overlay.md)).

- **Purpose**: the opened list of a *Select field* or *Combobox field*. One look for both.
- **Anatomy**: a `role="listbox"` panel, `--space-1` below the control (or above it when it
  flips), at least as wide as the control and at most the viewport minus `2 × --space-4`.
  `--color-surface`, 1 px `--color-divider` edge, `--radius-md`, `--shadow-dialog` (as the
  overflow menu), padding `--space-1`, `max-height: var(--size-option-list-max-height)` or less
  when the viewport is short, `overflow-y: auto`, `overscroll-behavior: contain`. Each option is a
  `role="option"` row: min height `--size-control-height` (40 px), or
  `--size-control-height-touch` (44 px) below 600 px, padding `0 --space-3`, `--radius-sm`, `--font-size-md`, text wraps (never
  truncated), and a 16 px `check` icon slot at the right, filled only on the selected option.
- **States**:
  | State | Look | Contrast, light / dark |
  |---|---|---|
  | rest | `--color-text` on `--color-surface` | 17.5 / 15.5 |
  | hover | `--color-row-hover` fill (decoration) | n/a |
  | active (keyboard position, `aria-activedescendant`) | `--color-row-hover` fill and a 2 px inset outline in `--color-focus-ring` (`outline-offset: var(--size-focus-offset-inset)`) | ring 5.4 / 9.5 on the fill |
  | selected (`aria-selected="true"`) | `--color-row-selected` fill, `--font-weight-semibold`, `check` icon | text 14.8 / 12.6; ring when also active 4.7 / 8.0 |
  | no match (combobox only) | one muted line, not an option, `--color-text-muted` | 7.3 / 7.5 |
  Selection is never shown by colour alone: the check icon and weight carry it.
- **Placement**: rendered in the top layer next to its field (`cdkConnectedOverlay`,
  `usePopover: 'inline'`), so a dialog body's `overflow` never clips it and it sits above a modal
  dialog. Below the control by default; flips above when there is not enough room; follows the
  control while the page or dialog body scrolls; closes when the control scrolls out of view.
  Opening scrolls the selected (or active) option into view.
- **Keyboard and ARIA**: see the *Select field* and *Combobox field* tables in the
  [plan §5](../plans/themed-dropdowns.md#5-ux). Focus never leaves the control; the control has
  `aria-expanded`, `aria-controls` (the listbox id) and `aria-activedescendant` (the active option
  id, only while open). The listbox is labelled by the field's label.
- **Motion**: none; the list appears at once (no animation to honour or skip).
- **Implementation**: SCSS mixins in `src/styles/_option-list.scss` (`option-list-panel`,
  `option`), used by `shared/ui/select-field/` and `shared/ui/combobox-field/`.

### Error summary

- **Purpose**: after a failed submit, one place that says the form was not saved and lists
  every problem.
- **Anatomy**: a panel at the top of the form (`--color-danger-surface`, 1 px `--color-danger`
  border, `--radius-sm`, padding `--space-4`, text `--font-size-sm`) with an error icon
  (decorative), a heading, and a list. Each list item that belongs to a field is a link-styled
  button (text `--color-danger`, `--font-weight-semibold`, no underline in any state; hover
  `--color-danger-hover`; focus ring; the list sits under the heading and the error icon, so
  context identifies it) that moves focus to that field. Items with no field
  are plain text.
- **States**: hidden when there are no errors. Shown after a failed submit; it then receives
  focus (`tabindex="-1"`, `aria-labelledby` its heading). It disappears once the user submits
  again successfully or closes the form.
- **Keyboard**: Tab moves through the items; Enter or Space on an item focuses its field.
- **ARIA**: not a live region (it is focused instead).
- **Copy**: heading names the outcome ("The team member was not saved"); items are the field
  messages, prefixed with the row when the field repeats ("Skill 2: Enter a skill name.").
- **Implementation**: `shared/ui/error-summary/`. **Changed**: padding, radius, text size.

### Data table

New (2026-11-30). Used on medium and wide screens (600 px and up) for team members
([resource-pool.md §5.1](resource-pool.md#51-resource-pool-resource-pool-pagesresource-pool-page))
and documents ([projects.md §5.2](projects.md#52-project-detail-projectsprojectid-pagesproject-detail-page)).

- **Purpose**: records with the same few values, compared across rows, with row actions. No
  sorting, filtering or row selection: those would be new features.
- **Anatomy**: a native `<table>` in a *panel* (rounded 12 px frame, `overflow: hidden` so the
  header row follows the corners). A visually hidden `<caption>` that adds to the section
  heading rather than repeating it (for example "Team members with weekly hours and skills").
  `<thead>` row on `--color-surface-muted`: `<th scope="col">` in `--font-size-xs`,
  `--font-weight-medium`, `--color-text-subtle`, sentence case, with the **unit in the header**
  ("Hours per week"), so cells hold the bare number. Body rows: `<th scope="row">` holds the
  record name (`--font-weight-medium`, `--color-text`); other cells are `<td>`. A 1 px
  `--color-border` hairline between rows. Cell padding `--space-3` vertical, `--space-4`
  horizontal; the first and last cell are inset `--space-5` from the panel edge. Row minimum
  height `--size-row-height` (a row with buttons) or `--size-row-height-compact` (without).
  Numbers are right-aligned with `--font-numeric`; the header over a number column is
  right-aligned too. A final action column has an empty visual header, but a visually hidden
  `<th scope="col">` text "Actions" so the column is named.
- **States**: row hover fills `--color-row-hover` (decoration only: nothing appears on hover and
  every action is always visible). A name link in a row has no underline; on hover it shifts
  to `--color-primary-hover` (see *Links and navigation text*). Focus is on the buttons inside the row; the row itself is not
  focusable. Where a button's outer ring would be clipped by `overflow: hidden`, use the inset
  ring.
- **Second line in a cell**: detail text (chips wrapping, a stage detail, a failure reason) sits
  in the same cell, `--space-1` below the first line, in `--font-size-sm`. It stays in the row
  (no second `<tr>`), so a row is still one record.
- **Keyboard**: Tab reaches the buttons in the table in reading order. Screen readers use table
  navigation: "Rahul Mehta, Hours per week, 40".
- **ARIA**: native table semantics only; no `role="grid"`. Status shown in a cell is text
  (and an icon), never colour alone.
- **Narrow (< 600 px)**: a table does not reflow at 320 px, so the *Record list* pattern is used
  instead. Render **one structure at a time** (chosen with a media-query signal, e.g.
  `matchMedia`), never both with one hidden by CSS only, so assistive technology reads the
  records once.
- **Empty, loading and error**: shown inside the panel in place of the table (see the state
  patterns), not as an empty table.
- **Sticky header** (changed 2026-12-08): the head cells stick to the view's scroll root
  (`rm-view` content), not to a panel body; no ancestor between them may set `overflow`
  other than `clip`. The scroll root's `scroll-padding-top` keeps a focused row clear of it.
  History, fit-to-screen panel (2026-11-30, retired): the `<thead>` is `position: sticky; top: 0`
  inside the panel body with an opaque `--color-surface-muted` fill (and a `--color-border`
  hairline below), so the column headers stay while the rows scroll. No element between the
  panel body and the `<thead>` may set `overflow`, or sticky stops working: in fit mode the
  table frame drops its `overflow: hidden` and the fit panel clips its own corners. The body
  sets `scroll-padding-top: var(--size-sticky-head-offset)`, so a focused row button is scrolled
  clear of the sticky header (WCAG 2.4.11 Focus not obscured). Forced colours: the sticky
  header keeps a `CanvasText` bottom border so it stays distinct from the rows below.
- **Implementation**: no shared component yet (two lists use it); each list component applies the
  pattern. Extract `shared/ui/data-table/` when a third table appears or when the
  heatmap is built.

### Record list

- **Purpose**: the narrow-screen form of the data table, and short lists that are not tables
  (the projects list). Compact variant for long lists of short records.
- **Anatomy**: a `<ul>` (with `role="list"`, so list semantics survive `list-style: none` in
  Safari); each `<li>` is one record with its name as a heading (one level below the section
  heading; the compact variant uses semibold text, not a heading, with the list labelled by the
  heading above via `aria-labelledby`), its values **with visible text units** (there is no
  column header to explain them: "40 h per week"), and its actions at the end.
- **Look**: separate cards on narrow (`--radius-md`, 1 px `--color-border`, `--shadow-raised`,
  padding `--space-4`, gap `--space-4`); on medium and wide the projects list is a panel with
  `--color-border` dividers between rows, row minimum height `--size-row-height`.
- **Layout**: narrow stacks everything; actions in one row at the bottom of the card, equal
  width. Compact variant (skills list): one grid line per record on wide and medium
  (`minmax(0, 1fr) auto auto`: name with a secondary line in `--color-text-muted`
  `--font-size-sm`, a value such as "3 holders", then actions); narrow stacks the actions at
  equal width.
- **Keyboard**: the row itself is not focusable; its actions are, in reading order.
- **Implementation**: no shared component; each feature's list component applies the pattern.

### Inline alert

- **Purpose**: an error that belongs to one record or card in a list (for example a confirm that
  the API refused), shown next to it, without a dialog or an error summary.
- **Anatomy**: one line or short paragraph in `--color-danger` (6.4:1 / 7.4:1 on
  `--color-surface`), `--font-size-sm`, starting with a visually hidden "Error:", placed
  directly under the record's buttons.
- **ARIA**: `role="alert"`, rendered only when there is a message; focus stays on the button
  that was pressed.
- **Lifetime**: cleared when the user acts on that record again or the list reloads.
- **Copy**: the API's message verbatim when it names the problem (409), otherwise "Could not
  {verb} {thing}. Try again."
- **Implementation**: no shared component (one use); the feature component renders it.
- **Warning kind** (Draft, Day 10 [deck export](presentation-deck.md)): a result that succeeded
  with a caveat, for example "Deck downloaded with standard wording: …". `--color-text` (17.5:1)
  after a 16 px `warning` icon in `--color-status-warning` (5.4:1 on `--color-surface`, UI part),
  a visually hidden "Note:" instead of "Error:", `role="status"` (polite; never `alert`), no
  toast. Placed under the page's alert slot; cleared on the next action of the same kind.

### Skill chip

- **Purpose**: shows one skill and its proficiency. Used for members, and later on tasks and
  blueprint choices.
- **Anatomy**: an 8 px **soft rectangle** (`--radius-sm`, not a pill) on `--color-surface-muted`
  with a 1 px `--color-border` edge, `--font-size-xs`, `--line-height-tight`, minimum height
  24 px, padding `--space-half --space-1 --space-half --space-2`. It holds the skill name, then
  the proficiency number in a small `--radius-pill` badge (`--color-surface` fill, `--font-weight-semibold`,
  `--font-numeric`). Visible: `C#  5`. Chips in a list have a gap of `--space-2` both ways.
- **Contrast**: name and badge text 14.5:1 / 11.7:1 on the chip fill (light / dark). The edge is
  decorative; the text is what identifies a chip.
- **Accessible text**: "C#, proficiency 5". The words ", proficiency" are visually hidden. The
  screen that uses chips explains the scale once in visible text ("{min} is the lowest, {max}
  the highest"), with both ends taken from the API, never written as literals.
- **States**: display only (not focusable, no hover). An interactive chip would need its own
  keyboard rules first.
- **Rules**: chips wrap; they are never truncated. A chip list is a `<ul role="list">` with a
  visually hidden label ("Skills").
- **Years (optional, Draft 2026-12-10)**: an optional `years` input (`number | null`). When set,
  "· {n} yrs" ("· 1 yr") follows the badge in `--color-text-muted` (5.9:1 / 6.3:1 on
  `--color-surface-muted`), `--font-numeric`, `aria-hidden`; the accessible text gains ", {n}
  years" (", 1 year"), visually hidden. `null` renders the chip unchanged. The chip never shows
  "not recorded"; the screen that uses it explains blanks once.
- **Implementation**: `shared/ui/skill-chip/`. **Changed**: shape, size, edge, badge.

### External source badge

- **Purpose**: marks a link or fact that came from an external source (an MCP server such as
  Microsoft Learn), so users can tell it from the model's own knowledge. Draft (Gate 1),
  [External tools visibility](external-tools-visibility.md#54-external-source-badge-shared-inside-source-links).
- **Anatomy**: the Skill chip's shape: `--radius-sm`, `--color-surface-muted` fill, 1 px
  `--color-border` edge, `--font-size-xs`, `--line-height-tight`, minimum height 24 px, padding
  `--space-half --space-2`. Text "External · {sourceDisplayName}" in `--color-text-muted`
  (5.9:1 / 6.3:1 on `--color-surface-muted`). No colour carries meaning; the word "External"
  does.
- **Accessible text**: the badge is `aria-hidden="true"`; the link it belongs to carries
  ", external source: {sourceDisplayName}" in visually hidden text, so it is announced once.
- **States**: display only, not focusable, no hover.
- **Rules**: sits after the link text on the same line and wraps with it; never truncated.
  The source name comes from the API (`sourceDisplayName`), never a literal.
- **Implementation**: `shared/ui/external-source-badge/`, used by `source-links`.

### Dialog

- **Purpose**: a short, focused task over the current page (add or edit a record) without
  leaving it.
- **Anatomy**: a native `<dialog>` opened with `showModal()` (the page behind becomes inert and
  the backdrop is `--color-backdrop`). Three parts: **header** with the title (`h2`, Source
  Serif 4, `--font-size-lg`), **body** (the only part that scrolls), **footer** with the
  buttons, right-aligned, secondary first and primary last in both DOM and visual order; below
  600 px the footer sets `--size-control-height` to `--size-control-height-touch` (44 px). Surface
  `--color-surface`, 1 px `--color-border` edge, radius `--radius-md`, `--shadow-dialog`,
  padding `--space-6`, `--space-5` between title, body and footer. Width: `--size-dialog-md`
  (form) or `--size-dialog-sm` (confirm), at most `100vw - 2 × --space-4`; height at most
  `90dvh`. Narrow: full screen (`100vw × 100dvh`, no radius, padding `--space-5`).
- **Viewer dialogs** (`fillBody`, opt-in; first user: the document preview): the body stops scrolling and
  passes its height to the content (`flex: 1 1 auto; min-height: 0` down to the viewer), so the
  viewer's own region is the only scrollbar; a short content keeps a natural, smaller dialog.
- **Focus not obscured**: header and footer are outside the scroll container, so they never
  cover a focused field (WCAG 2.4.11).
- **Keyboard**: focus is trapped by `showModal()`. On open, focus goes to the element the
  screen spec names (first field for a form, the safe button for a confirm). Escape fires
  `cancel`: the component prevents the native close and emits `cancelRequested`; the owner
  decides. While the owner reports busy, Escape is ignored. On close, the **owner** moves focus
  to the element the screen spec names (normally the trigger).
- **ARIA**: `aria-labelledby` the title; `aria-describedby` the intro text when there is one.
- **Size `lg`** (new, 2026-12-03, Redesign v2): `--size-dialog-lg` (56 rem) for a **details
  dialog** that holds facts, a small table and actions (first user: the Plan tab,
  [plan-hierarchy §V2.2](plan-hierarchy.md#v22-details-dialog-plan-node-dialog)). Full screen
  below 600 px like the others. Optional part: a **header close** icon button (`close` icon,
  32 px, label "Close details"); the footer still ends with a Close button. The header may hold
  a breadcrumb; there is no Previous or Next. The footer wraps. The page
  behind is inert, so a details dialog that writes data has its own visually hidden
  `role="status"` region for announcements.
- **Dialog opened from a dialog**: at most two levels. The child opens with `showModal()` on top
  of the parent, which stays open and inert; the child is never wider than the parent (below
  600 px both are full screen). Escape closes only the topmost dialog (the child handles and
  `preventDefault`s it); on close, focus returns to the control in the parent that opened the
  child. A child never opens a third dialog; confirmations inside it are inline.
- **Links in a node dialog and the plan tree**: follow the global *Links and navigation text*
  rule (no underline in any state, hover colour shift, focus ring). Since 2026-12-15 the muted
  breadcrumb no longer keeps an underline; there is no exception left.
- **Writes inside a node dialog show no toast**: they announce only through the dialog's own
  `role="status"` region (see *Toast*).
- **Implementation**: `shared/ui/dialog/`. **Changed**: padding, title face, radius, shadow,
  edge; v2 adds `lg` and the header close.

### Confirm dialog

- **Purpose**: confirm a destructive action, such as deleting a team member.
- **Anatomy**: the dialog pattern at `sm` size: title as a question naming the thing ("Delete
  Rahul Mehta?"), one sentence on the consequence, an error message slot, and two buttons:
  Cancel (secondary) and the action (danger), named with the verb ("Delete"), never "OK" or
  "Yes". Confirm buttons keep their fills even though row actions are quiet.
- **Variant** (draft, Day 7a): `confirmVariant="primary"` for an action with lasting effect that
  deletes nothing ("Restore version 1?"); `danger` stays the default.
- **States**: open; busy (action button busy, Cancel and Escape ignored); error (message in
  `--color-danger` with a visually hidden "Error:", in a `role="alert"` element; both buttons
  active again).
- **Keyboard**: initial focus on **Cancel**, the safe choice. Tab moves between Cancel and the
  action. Enter or Space activates the focused button. Escape is Cancel.
- **Implementation**: `shared/ui/confirm-dialog/`. Built on the dialog component.

### Toast

New (2026-12-03). Replaces the retired *Status message* line: a success is now shown as a toast
that floats over the page instead of a line that pushes the content down.

- **Purpose**: tells the user that an action they started has finished ("Added Rahul Mehta to the
  resource pool."), without moving focus and without changing the page layout. Only for
  outcomes the user already reached; never for errors, warnings or progress (see *Toast or
  inline alert* below).
- **Anatomy** (one row, left to right):
  1. the existing `check` icon (`rm-icon`, 16 px, decorative, `aria-hidden="true"`), in
     `--color-success`;
  2. the message, `--font-size-md`, `--color-text`, `--line-height-base`; it wraps, never
     truncates;
  3. an optional **action** button (see *Action*);
  4. a **Close** icon button.

  Surface `--color-success-surface`, 1 px `--color-success` border, radius `--radius-sm`,
  `--shadow-dialog` (it floats over content; in dark the faint ring layer keeps the edge
  visible), padding `--space-3` (top, bottom, right) and `--space-4` (left), gap `--space-3`
  between the parts. Buttons are top-aligned with the first line of text. Minimum height
  `--size-control-height` (a minimum, never a fixed height, WCAG 1.4.12).
- **Width and placement** (fixed position over the content; the page underneath does not move):
  | Width | Placement |
  |---|---|
  | Medium and wide (600 px and up) | horizontally centred over the **workspace sheet** (not the window, so it never covers the sidebar); top edge `--space-4` below the top of the sheet. Width fits the text, at most `--size-toast-max` (new, 32 rem), at least `20rem` |
  | Narrow (< 600 px, including 390 px and 320 px) | full width minus `--space-2` on each side; top edge `--space-2` below the top bar (`--size-topbar-height`), so the Menu button stays visible and usable |

  The top is used, not the bottom, because the action bars of the redesign (primary actions
  such as Approve blueprint) and the narrow bottom sheet sit at the bottom. The toast sits
  above the sticky table headers, overflow menus and tooltips and below the skip link (the
  skip link is `z-index: 60`; the toast uses `50`). Native modal dialogs and the navigation
  drawer are in the top layer and always cover it; while one is open the toast is inert.
- **Stacking**: **at most one toast at a time, no queue.** A new toast replaces the visible one
  (text, timer and action are replaced; no exit and enter animation between them). The stores
  already keep one current outcome, and the project announcer joins messages that arrive within
  one second into one text, so a queue would only replay stale news.
- **Timing** (WCAG 2.2.1 and 2.2.2):
  | Kind | Visible for | Used for |
  |---|---|---|
  | `standard` | 6 s; 10 s when the text is longer than 100 characters (joined messages) | every success message |
  | `persistent` | until closed, replaced, or dismissed by its owner | **only a toast with an action**; none today. The Day 5b apply confirmation ([plan-hierarchy §5b.8](plan-hierarchy.md#5b8-interactions)) is `standard` (user decision 2026-12-03) |

  The timer **pauses** while the pointer is over the toast, while focus is inside it, and while
  the browser tab is hidden (`document.visibilityState`). When the pause ends the timer resumes
  with the time that was left, but never less than 2 s. Durations are named constants in the
  toast service (`TOAST_DURATION_MS`, `TOAST_DURATION_LONG_MS`, `TOAST_RESUME_MIN_MS`), not CSS
  tokens. A standard toast **survives navigation** (a project is created on `/projects` and its
  toast stays visible on the new project's page); a persistent toast is dismissed by its owner
  when the owner's page is left.
- **Close**: the shared icon button (`button[rmIconButton]`, `shared/ui/icon-button/`, the
  *Icon button with tooltip* of [redesign §10](redesign.md#10-design-system-changes)) with the
  existing `close` icon, 32 × 32 px, label (accessible name and tooltip) "Close message". Closing never moves focus unless focus was inside the toast;
  then focus goes to `<main>` (`#main-content`, already `tabindex="-1"`), never to `<body>`.
  **Escape** closes the toast from anywhere on the page, without moving focus (this is what keeps
  a toast that covers a focused control within WCAG 2.4.11): the host listens for `keydown` on
  `document` in the bubble phase and ignores the event when `event.defaultPrevented` is true or a
  modal `<dialog>` is open. Every component that uses Escape itself calls `preventDefault()` when
  it acts on it, so one press does one thing.
- **Action** (optional, one at most): a quiet button with a verb ("Undo"), only where an API
  action for it exists. The action is a shortcut: the same result must also be reachable on the
  page, because the toast sits at the end of the tab order. A toast with an action is always
  `persistent`. Activating it runs the owner's handler, closes the toast and moves focus to
  `<main>` unless the owner names a better target. **No toast has an action today.**
- **Keyboard and focus**: focus never moves to a toast when it appears. The toast host is placed
  in the app shell **after `<main>`**, so Tab from the last control of the page reaches the action
  and Close. Escape as above. Tab order inside: action, then Close.
- **ARIA**: the toast itself is **not a live region** (no `role="status"`, `role="alert"` or
  `aria-live`) and not a dialog. The announcement goes through the page's **existing persistent
  polite `role="status"` region**, which exists from the first render and gets the same text at
  the same moment; so a screen reader hears it once, whether or not the toast is still visible.
  A page that shows a toast must have that region (every page in this app does).
- **Contrast** (light / dark): message text 15.4:1 / 11.6:1 on `--color-success-surface`; check
  icon 4.8:1 / 7.3:1; border meets 3:1 against the surface it floats over (5.2:1 / 8.3:1 on
  `--color-surface`); Close and action text (quiet button, `--color-primary`) 7.3:1 / 6.7:1 on
  `--color-success-surface`, and 5.1:1 / 7.7:1 with the direction D values; focus ring the same.
- **Motion**: enters with a fade and an 8 px slide down over `--motion-duration-base` with
  `--motion-easing-standard`; leaves with a fade over `--motion-duration-fast`. Under
  `prefers-reduced-motion: reduce` there is no slide and the durations are `0ms` (global rule):
  it simply appears and disappears.
- **Forced colours**: `border: 1px solid CanvasText` (the surface fill and shadow are dropped),
  the check icon and text keep the meaning; Close and action keep the global button and focus
  rules (`ButtonText`, `Highlight`).
- **Reflow and zoom**: at 320 px and 400 % zoom the toast is full width and wraps; with long text
  it grows in height, never scrolls sideways. It covers at most the page header area, and Escape
  or Close removes it.
- **Copy**: one or two short sentences in the past tense, naming the thing ("Saved changes to
  Payments revamp."). No "Success!", no exclamation marks, no IDs except the domain IDs the user
  sees on screen (task IDs, suggestion IDs, version numbers).
- **Implementation**:
  - `ToastService` in `core/toast/` (an app singleton, `providedIn: 'root'`): `show(text,
    options?)` with `kind` (`standard | persistent`, default `standard`) and an optional
    `action` (`{ label, run }`); returns an id; `dismiss(id)` (no effect when that toast has
    already been replaced); exposes the current toast as a read-only signal. It owns the timer,
    pause and resume.
  - `rm-toast-host` in `core/layout/` (or `core/toast/`), rendered once by the app shell after
    `<main>`; it reads the service, handles pointer, focus, visibility and the document Escape
    listener, and renders the presentational `rm-toast`.
  - `rm-toast` in `shared/ui/toast/`: inputs `message`, `actionLabel` (`string | null`);
    outputs `closed`, `actionClicked`. No service, no timer.
  - The toast never announces. Its caller also puts the text in the page's persistent
    `role="status"` region (most stores already do).

- **Not inside a node dialog**: a write made inside the plan node dialog (save estimate, pin,
  unpin) shows no toast, by design; it announces through the dialog's status region only.

#### Toast or inline alert

| Message | Shown as | Why |
|---|---|---|
| An action the user started has succeeded or had nothing left to do ("Deleted Zoe.", "Zoe was already removed …", "No new suggestions …") | Toast | The result is visible on the page; the toast only confirms it |
| An error, a refusal or a failed load or save | Inline: error state, error summary, inline alert or the single error slot (`role="alert"`) next to the thing it is about | An error needs to stay until it is fixed and to sit where the user acts. **Never a toast** ([redesign §8](redesign.md#8-errors-and-copy)) |
| A warning or something the user must decide ("Potential gap", "Live progress lost", unavailable suggestions) | Inline, in the region it is about | It describes the page's state, not a finished action |
| Progress ("Uploading…", "Suggesting…") | Inline (busy button, processing status, progress label) | It changes until it ends |
| Background news that is not an outcome ("Plan version 4 loaded.", "{n} tasks match.") | Polite live region only, no visible message | The change is already on screen |

### Progress bar

- **Purpose**: shows a percentage that the API (or, for uploads, the browser) measured. Only
  for measurable progress: a stage with no percentage shows no bar, never an indeterminate or
  fake one.
- **Anatomy**: a track (`--color-surface-muted`, 1 px `--color-border-strong` outline so the
  empty track meets 3:1, radius `--radius-pill`, height `--size-progress-height`) with a fill in
  `--color-status-running` (6.9:1 / 6.7:1 against the track); the number "{n} %" is always shown
  as text next to the bar (`--font-numeric`), so the bar is never the only signal. In a table
  row the bar is `10rem` wide.
- **ARIA**: native `<progress max="100" value="n">` (or `role="progressbar"` with
  `aria-valuenow`, `aria-valuemin="0"`, `aria-valuemax="100"`), with an accessible name from the
  `label` input. Not a live region.
- **Motion**: the fill width may transition with `--motion-duration-base`; none under reduced
  motion.
- **Forced colours**: the track border and fill use system colours (`CanvasText`, `Highlight`).
- **Implementation**: `shared/ui/progress-bar/`. **Changed**: height, outline, numeric label.

### Processing status

- **Purpose**: one line that says which stage a long-running item is in, with a percentage
  when one is measured, and a detail line (such as a failure reason).
  Will also serve the step states of *Streaming agent progress*.
- **Anatomy**: first line: icon (decorative, `aria-hidden`) + stage label
  (`--font-weight-medium`) + "{n} %" when present. Second line, `--space-1` below, in
  `--font-size-sm`: the progress bar when there is a percentage, or the detail text
  (`--color-text` for results, `--color-danger` for a failure reason).
- **Stages and signals** (the label is always text; icon and colour repeat it):
  | Kind | Icon | Colour (light / dark contrast on `--color-surface`) | Example labels |
  |---|---|---|---|
  | waiting | clock | `--color-text-muted` (6.9:1 / 7.2:1) | Queued |
  | running | spinner, or an arrow for uploads | `--color-status-running` (8.0:1 / 7.6:1) | Uploading, Checking, Extracting, Chunking |
  | done | check | `--color-success` (5.2:1 / 8.3:1) | Ready |
  | failed | error (exclamation) | `--color-danger` (6.4:1 / 7.4:1) | Failed |
  The screen names the stages; the component only knows the four kinds and the text it is
  given. Which stage applies comes from an API field, never from a UI rule.
- **ARIA**: no live region in the component (several rows update at once).
- **Motion**: the spinner stops under reduced motion; the label still says the stage.
- **Implementation**: `shared/ui/processing-status/`. **Changed**: two-line anatomy.

### File drop zone

- **Purpose**: choose files with a button or by dragging them in.
- **Anatomy**: a panel on `--color-background` with a 1 px dashed `--size-border-drop-zone`
  `--color-border-strong` edge (4.5:1 / 4.3:1 on `--color-surface`), radius `--radius-sm`,
  padding `--space-5`, holding the text "Drag files here, or" (medium and wide only), a secondary
  **button** (the only focusable element), and a hint (`--color-text-muted`, `--font-size-xs`)
  naming the accepted types and size limit from API values. A visually hidden
  `<input type="file">` with `tabindex="-1"` and `aria-hidden="true"` is opened by the button.
  It sits in the *Add requirements* panel (side column on wide).
- **States**: default; **drag-over** (border `--color-primary`, background
  `--color-surface-muted` (text 14.5:1 / 11.7:1), the text changes to "Drop to upload": the text
  change is the signal, not the colour); disabled (button `aria-disabled`).
- **Keyboard**: Tab reaches the button; Enter or Space opens the picker. Dragging is never the
  only way (WCAG 2.5.7).
- **Behaviour**: a drop emits the same output as the picker. The zone does not check types or
  sizes; the owner decides. Dropping outside the zone must not open the file in the browser (the
  owning page prevents the default on `dragover`/`drop`).
- **Implementation**: `shared/ui/file-drop-zone/`. **Changed**: border width, radius, padding,
  fill.

### Step nav

- **Status**: approved at gate 1 (2026-12-15).
- **Purpose**: route links for ordered checkpoints (the project's 1 Requirements, 2 Blueprint,
  3 Plan), where a later step opens only when the API says it has content. Replaces *Route tabs*.
  Step 1 is named "Requirements" (label and page h2); its route stays `/documents`.
- **Anatomy**: `nav` (named by the owner) holding an `ol`; per step a marker
  (`--size-step-marker`, 1.5 rem circle, 1 px `--color-border-strong`), the label, and an optional
  note (text, optional `warning` icon) on the label's line after a 1 px `--color-divider` rule, so
  every step is one line high and a note never makes its step taller. Steps are joined by a decorative `--color-divider` line.
- **States** (each has text or an icon, never colour alone):
  - *open*: a link; marker shows the number;
  - *current*: open plus `aria-current="step"`, `--color-tab-selected` fill, weight 600, marker
    `--color-primary` with `--color-on-primary` number (8.1:1);
  - *done*: marker shows the `check` icon in `--color-success` (5.2:1), visually hidden ", done";
  - *locked*: a `span`, not a link and not focusable; `lock` icon, label, no reason text, in
    `--color-text-muted` (7.3:1 on `--color-surface`), no opacity; visually hidden ", locked"
    after the label.
- **Keyboard**: Tab reaches open steps in order; Enter follows the link. Locked steps are skipped.
- **Responsive**: below 600 px three equal columns, marker above the label; plain notes
  visually hidden (still read); warning icons stay. Targets ≥ `--size-target-min`.
- **Behaviour**: the component only displays states; which step is open is decided by the owner
  (the project's `projectStepsOf`, ADR 0062) and enforced by a route guard. The component never
  navigates: when a step unlocks, the owner announces it in its live region and offers a link
  (no auto-navigation).
- **Implementation**: `shared/ui/step-nav/`. *Icon* gains `lock` (Lucide).

### Empty, loading and error states

Page-level states for any screen that shows data. Each sits in the content area below the page
header, **inside a panel** (`--color-surface`, `--radius-md`, 1 px `--color-border`, padding
`--space-5`), **left-aligned** at every width, and replaces the table or list.

| State | Anatomy | ARIA | Implementation |
|---|---|---|---|
| **Loading** | a spinner (decorative, `aria-hidden`, stops under reduced motion) and a text label saying what is loading ("Loading the resource pool…") | the label is inside the page's persistent `role="status"` region | `shared/ui/loading-state/` |
| **Empty** | a heading saying there is nothing yet, one or two sentences on what belongs here, and the primary action that fixes it | none (static content) | `shared/ui/empty-state/` |
| **Error** | `--color-danger-surface` panel with an error icon (decorative), a heading saying what failed, a sentence on what to check, and a "Try again" secondary button | the panel has `role="alert"` | `shared/ui/error-state/` |

Copy rules: say what happened in the domain's words, then what to do. No error codes, stack
traces, IDs or raw ProblemDetails text on screen.

### Utilisation heatmap (proposal, for the allocation dashboard)

Named now so the visual direction can show it. Band names, colours and field names are
**proposals** until the allocation dashboard is designed; no allocation contract exists yet.

- **Anatomy**: a `<table>` with one row per person (row header: name; next column: weekly
  capacity) and one column per plan week ("W1" …, the week's start date as a visually hidden
  addition). Each cell shows the utilisation number from the API (placeholder
  `utilisationPercent`) as text with `--font-numeric`. The cell fill comes from the API's band
  field (placeholder `utilisationBand`: none, available, at capacity, overloaded) mapped to a
  `--color-heat-*` token (none: `--color-surface`); the UI never compares a percentage with a
  threshold. Cells have `--radius-xs` corners with 2 px of surface between them and a minimum
  width `--size-heat-cell`. An overloaded cell also shows a warning glyph (decorative), a 2 px
  inset border in `--color-status-overloaded`, and "overloaded" in its accessible name.
  A legend above the grid explains each band in words and glyphs.
- **Keyboard**: one tab stop for the grid; arrow keys move the focused cell (roving
  `tabindex`), Home and End go to the first and last week; the focus ring is inset
  (`--size-focus-offset-inset`). Accessible name of a cell: "Rahul Mehta, week 3, 115 %,
  overloaded".
- **Responsive**: medium widths scroll the week columns inside the panel (the scroll region is
  focusable and labelled); narrow shows one person per block with a week list.
- **Implementation**: not built yet.

### Menu button (overflow menu with a labelled trigger)

New (Draft, Day 10, [deck export](presentation-deck.md)). The icon-only overflow menu is in
[redesign](redesign.md); this adds a labelled form of the same component.

- **Purpose**: a visible toolbar action that offers two or more ways to do it ("Export deck" →
  Executive deck, Technical deck).
- **Anatomy**: `rm-overflow-menu` with `triggerText` (and optional `triggerIcon`) renders the
  trigger as a *Button* quiet compact (32 px): icon, text, then the 16 px `chevron` icon. The menu
  panel is unchanged (opens below, aligned to the trigger's end, flips above when short).
- **States**: rest, hover, focus ring and open as the quiet button; `disabled` → `aria-disabled`
  with the reason in a described hint (the trigger stays focusable); `busy` → `busyText` as the
  *Button* busy state, `aria-disabled`, the menu cannot open; picks are ignored while busy.
- **Keyboard and ARIA**: as the overflow menu (`aria-haspopup="menu"`, `aria-expanded`, Enter,
  Space, ArrowDown open on the first item, ArrowUp on the last, Escape and Tab return focus).
  The accessible name is `label`; it starts with the visible text (WCAG 2.5.3).
- **Copy**: verb + object on the trigger ("Export deck"), nouns on the items.
- **Implementation**: `shared/ui/overflow-menu/`, new inputs `triggerText`, `triggerIcon`,
  `busy`, `busyText`; the icon-only form is unchanged when `triggerText` is empty.

### Choice group (radio and checkbox)

New (Draft, Gate 1, 2026-12-11, [team planning scope](team-planning-scope.md)).

- **Purpose**: pick one of a few options with an explanation each (radio), or several items
  from a short list (checkbox), inside a form or dialog. Not for switching views (that is the
  segmented control) and not for long lists (that is a select or combobox).
- **Anatomy**: a `<fieldset>` with a `<legend>` (as a field label: `--font-size-sm`,
  `--font-weight-medium`), then one row per option: a **native** `<input type="radio">` or
  `type="checkbox"`, 1.5 rem square (24 px target, WCAG 2.5.8), `accent-color:
  var(--color-primary)`, `margin: 0`; its `<label>` (`--font-size-md`) to the right with
  `--space-2` gap, the whole label clickable. An optional option hint below the label in
  `--color-text-muted`, `--font-size-xs`, tied by `aria-describedby`. An optional trailing fact
  (such as "3 members") in `--color-text-muted`. Rows `--space-3` apart; a nested group (the
  checkboxes that belong to one radio) is indented by `--space-6` and follows that radio in DOM
  order. The group error sits under the legend, as the form field error.
- **States**: rest; focus: the global focus ring on the input (no soft focus; see *Focus of
  text fields*); checked: native mark in `--color-primary` (5.6:1 / 9.9:1 on `--color-surface`);
  disabled: `disabled` attribute, label in `--color-text-muted`, plus a visible reason in the
  option hint (never only the greyed look); invalid: group error text with hidden "Error:", and
  `aria-invalid` on the inputs.
- **Keyboard and ARIA**: native behaviour: Tab enters a radio group on the checked radio, arrow
  keys move and select; Space toggles a checkbox. No custom roles. The legend names the group.
- **Copy**: legend is a short noun phrase ("Plan with", "Members of Payments"); labels are nouns;
  hints state the consequence in one sentence.
- **Implementation**: not built yet; build `shared/ui/choice-group/` with `rm-radio-group`
  and `rm-checkbox-list` (options with `value`, `label`, `hint`, `trailing`, `disabled`). The
  blueprint table's Reviewed checkbox keeps its own styles.

### C4 architecture diagram

- **Purpose**: draw a proposed solution as a static C4 container diagram that reads like an
  engineering explainer; the table and a text list stay the full alternative.
- **Anatomy**: people above a dashed, tinted boundary ("Proposed solution"); containers inside it
  in bands; external systems in a column to the right; right-angled arrows with a numbered label
  pill; a "Delivery and operations" panel below the boundary for tooling choices (compact
  cards, no arrows); a legend and a "Connections and people" toggle underneath. Shapes, icons and sizes per
  kind: [architecture-diagram.md, Visual rules](architecture-diagram.md#5-screens).
- **Tokens**: the *C4 diagram colours* above, `--color-surface` and
  `--color-border` for pills, `--color-primary` for the highlight ring, `--color-focus-ring`.
- **Icons**: *Icon* gains Lucide (ISC) `app-window`, `smartphone`, `server`, `cog`, `database`,
  `inbox`, `hard-drive`, `zap`, `key-round`, `box`, `globe`, `book-open`; one size (16 px, 14 px
  in chips), `aria-hidden`, always next to text. No brand logos.
- **States**: rest; hover (a light overlay on the shape, never needed for information);
  highlighted (`aria-pressed`, ring outside the shape); focus (2 px ring at 8 px offset). Legacy:
  containers only, with a note.
- **Keyboard and ARIA**: only containers are focusable `<button>`s, named by their visible text;
  the SVG is `aria-hidden`; the figcaption gives the counts.
- **Implementation**: `features/projects/components/architecture-diagram/`, with the
  presentational `architecture-legend` and `architecture-details` beside it (one use today; they
  move to `shared/` when item B or C reuses them). Text 15 px (`--font-size-md`), 12 px at the
  minimum fit scale of 0.8.
- **Revision 5 (proposed)**: cloud reference style. Logo tiles (64 px, logo 40 px) with name
  and technology under them, tier boxes Clients, Application, Data inside the boundary, people
  left, externals right, numbered step circles and a "Flow" list, tooling in a grouped "Built
  and run with" grid. Uses the *Cloud diagram colours*; logos come only from `tech-logos.ts`
  (simple-icons CC0 and Azure architecture icons, ADR 0069), so "No brand logos" above no
  longer holds for this diagram. Spec:
  [architecture-diagram.md §6c](architecture-diagram.md).

### Sequence diagram (Blueprint Flows view)

- **Purpose**: one UML sequence diagram per verified user flow (ADR 0070). Full spec:
  [flow-sequence-diagrams.md](flow-sequence-diagrams.md).
- **Anatomy**: participant headers (C4 fills; containers inside a dashed "Proposed solution"
  boundary; only containers are buttons), dashed lifelines (`--color-text-muted`), a folded
  flow-title note (`--color-surface-muted`), numbered step circles (`--color-text` fill,
  `--color-surface` number), solid call with filled head, dashed reply with open head, self-call
  loop, labels with a surface halo, a legend in words, and a numbered `<ol>` as text alternative.
- **Rules**: line style and head shape carry the meaning, never colour; layout is deterministic
  (`sequence-layout.ts`); six participants fit 1280 px, more scroll inside the diagram region.
  No new tokens.

### Later patterns (outline only, detailed when their feature is designed)

- **Origin tag chip**: exactly one of *Mandated*, *Preferred*, *Pool-Aligned*,
  *Recommended*, shown from the API's tag field, always as visible text with its own
  `--color-tag-*` token and icon. **Potential Gap** is a separate badge shown when the API marks
  the choice, with text "Potential gap" and a warning icon, never colour alone.
- **Utilisation bar**: shows the API's utilisation value as a bar plus the number as text
  ("212 of 256 h, 83 %", all values from API fields). State colours
  (`--color-status-available`, `--color-status-at-capacity`, `--color-status-overloaded`) follow
  an API flag such as `isOverloaded`, never a threshold in the UI; the overloaded state also
  shows the word "Overloaded" and an icon.
- **Skill gap alert**: an alert panel naming the task and the missing skill, with the
  API's hire or upskill recommendation as text and `--color-status-gap` plus an icon.
- **Streaming agent progress**: an ordered list of steps with a text state per step
  (Waiting, Running, Done, Failed) and an icon; a polite live region announces step changes,
  not every streamed token; the user can leave and come back when the API supports resuming.

## Change log

| Date | Change | Feature |
|---|---|---|
| 2026-11-27 | First version: colour, spacing, size, typography, elevation and motion tokens; global focus and visually-hidden rules; patterns app shell, button, form field, error summary, record list, skill chip, dialog, confirm dialog, status message, empty/loading/error states; reserved status and tag token names and outlines for later patterns. | [Resource pool](resource-pool.md) (Day 1) |
| 2026-11-27 | Skill chip: the visible proficiency scale text takes its ends from the API (plan D10), no literal 1 or 5. | [Resource pool](resource-pool.md) (Day 1) |
| 2026-11-27 | Number field: no `step`/`min`/`max` attributes; limits go in the hint from API values; pre-filled values in shortest form without trailing zeros (plan D16). | [Resource pool](resource-pool.md) (Day 1) |
| 2026-11-28 | Approved (Gate 1, 2026-11-28): Record list compact variant (no heading per record) and Inline alert pattern. No new tokens. | [Resource pool §8](resource-pool.md#8-skills-panel-and-alias-suggestions-day-2) (Day 2) |
| 2026-11-30 | Gate 1 approved the Day 3a additions below. Processing status gains the kind `waiting` (clock icon, `--color-text-muted`) for the `Queued` stage (D8). | [Projects](projects.md) (Day 3a) |
| 2026-11-28 | Proposed for Gate 1: value for `--color-status-running`; new tokens `--size-progress-height`, `--size-border-drop-zone`; patterns Progress bar, Processing status, File drop zone; form field Text area kind and number field `inputMode`; app shell nav link "Projects". | [Projects](projects.md) (Day 3a) |
| 2026-11-30 | **Visual refresh, Direction C "Drafting Table"** (approved by the user). New colour values for light, and a dark variant that follows `prefers-color-scheme`; values for the reserved status colours (`available`, `at-capacity`, `overloaded`, `warning`) and a proposal for `--color-heat-*`; new tokens `--color-text-subtle`, `--color-row-hover`, `--color-danger-hover` dark value, `--space-half`, `--space-8`, `--size-header-height`, `--size-row-height`, `--size-row-height-compact`, `--size-heat-cell`, `--size-focus-offset-inset`, `--radius-xs`, `--font-family-display`, `--font-family-mono`, `--font-size-xs`, `--font-size-input`, `--font-weight-medium`, `--font-numeric`; changed values for `--font-size-*` (12/13/14/18/28 px), `--line-height-base` (1.57), `--radius-sm/md` (8/12 px), `--shadow-*`, `--motion-duration-fast` (140 ms), `--size-content-max` (80 rem), `--size-control-height*` unchanged (40/32 px), `--size-progress-height` (6 px), `--size-border-drop-zone` (1 px). Fonts: Inter 400/500/600 and Source Serif 4 600 (no 700), self-hosted. New patterns: Data table, Page header and panel, Utilisation heatmap (proposal). Changed patterns: app shell, button (quiet variant for table row actions), form field, error summary, record list (narrow form), skill chip (8 px rectangle), dialog, status message (one line), progress bar, processing status (two lines), file drop zone, empty/loading/error states (left-aligned in a panel). Behaviour, copy and ARIA are unchanged except as listed in the Data table pattern. | [Visual direction](visual-direction.md); [Resource pool](resource-pool.md) §5.1, [Projects](projects.md) §5.2 |
| 2026-11-30 | From the UX review: dark `--color-row-hover` changes from `#2D2A25` to `#28251F` (contrast of muted text and quiet-button text stated); new global Forced colours list under Global rules. | [Visual direction](visual-direction.md) |
| 2026-12-02 | Typography: Source Sans 3 (400, 600) is the only font family (product owner decision). Inter and Source Serif 4 retire; `--font-family-display` is removed and headings use `--font-family-base`. | [Plan hierarchy](plan-hierarchy.md) |
| 2026-12-01 | Draft (Gate 1): reserved tokens `--color-tag-*` and `--color-status-gap` get alias values (primary, success, text-muted, status-warning; no new hex); Origin tag chip and Potential gap badge detailed in the planning spec. | [Planning run](planning-run.md) §5.5 |
| 2026-12-01 | **Proposed, not approved (redesign, pending the direction choice):** sidebar workspace shell; patterns Route tabs, Summary line, Review table (row actions on hover, focus or selection plus an overflow menu), Details panel (side column from 1200 px, sheet below), Action bar, Icon button with tooltip; one scroll root per view; Fit-to-screen panel retired. Token names and per-direction values in [redesign §10](redesign.md#10-design-system-changes). Values here stay unchanged until the user picks A, B or C. | [Redesign](redesign.md) |
| 2026-12-01 | **Direction chosen: D, Meridian Violet** (Meridian's styles with a lighter violet from Signal). Final colour values proposed in "Proposed for redesign (approved direction D)" under Colour; new tokens `--color-row-selected`, `--color-tab-selected`, `--color-divider`, `--color-link`, `--color-status-gap-surface`, `--color-tooltip`, `--color-on-tooltip`, `--color-sidebar*`; changed values for background, surfaces, text, borders, primary, focus and success. Existing values stay until the redesign is built. | [Redesign §9.1](redesign.md#91-chosen-d--meridian-violet) |
| 2026-12-03 | Draft (user request): pattern *Status message* retired and replaced by *Toast* (one at a time, top of the sheet, 6 s / 10 s, pauses on hover, focus and hidden tab, Close and Escape, optional single action that makes it persistent, announced through the page's existing `role="status"` region, never focused) and the rule *Toast or inline alert* (errors are never toasts). New size token `--size-toast-max` (32 rem); no new colour value: reuses `--color-success-surface`, `--color-success`, `--color-text`, `--color-primary`, `--shadow-dialog`, `--radius-sm`, the motion tokens. Forced-colours row updated. `shared/ui/status-message/` is removed once every caller uses the toast. | [Resource pool](resource-pool.md), [Skills](skills.md), [Projects](projects.md), [Redesign](redesign.md), [Plan hierarchy §5b](plan-hierarchy.md#day-5b-plan-commentary-and-pins) |
| 2026-12-03 | Draft (Gate 1), **Redesign v2 of the Plan tab**: *Dialog* gains size `lg` (new token `--size-dialog-lg`, 56 rem), an optional header navigation row and header close, a wrapping footer, an inner `role="status"` region for details dialogs that write, and the rule for a dialog opened from a dialog (two levels at most, Escape closes the topmost). *Toast* correction (user decision): `persistent` is only for a toast with an action (none today); the Day 5b apply confirmation is `standard`, 6 s or 10 s, top centre. Shared layout fixes for clipping: summary row `min-height`, summary items wrap, details panel footer wraps. | [Plan hierarchy, Redesign v2](plan-hierarchy.md#redesign-v2-plan-tab-details-dialog-and-tree) |
| 2026-12-03 | Spec corrections after review: *Dialog* gains the link rule for the plan tree and node dialog (no underline at rest or on hover, focus ring, muted breadcrumb keeps its underline; user decision); *Toast* and *Dialog* state that writes inside a node dialog show no toast. No new tokens. | [Plan hierarchy, Redesign v2](plan-hierarchy.md#redesign-v2-plan-tab-details-dialog-and-tree) |
| 2026-12-03 | New size token `--size-control-height-touch` (2.75rem, 44 px), already in `styles.scss`; *Dialog* footer sets `--size-control-height` to it below 600 px. | [Design system](design-system.md) |
| 2026-12-07 | Draft (Gate 1): *Confirm dialog* gains `confirmVariant` (`danger` default, `primary`) for confirmations that delete nothing, such as restoring a plan version; the purpose line widens to "confirm an action with lasting effect". *Icon* gains `history` (Lucide). No new tokens. | [Plan hierarchy, Day 7a](plan-hierarchy.md#day-7a-plan-versions) |
| 2026-12-08 | Soft focus for text fields (user request): new token `--shadow-focus-field`; inputs, selects and textareas (not checkbox, radio, range, file, color, buttons) show a `--color-focus-ring` border and a blurred glow on focus instead of the outline; forced-colours row added; other controls keep the ring. | [Design system](design-system.md) |
| 2026-12-08 | Draft (Gate 1, user request): *Select field* becomes a themed select-only combobox; new *Combobox field* (pick or type); new pattern *Option list*; new size token `--size-option-list-max-height` (20 rem); the soft focus selector gains `[role='combobox']`; three forced-colours rows. No new colour values (reuses `--color-row-hover`, `--color-row-selected`, `--color-divider`, `--shadow-dialog`). | [Themed dropdowns](../plans/themed-dropdowns.md) |
| 2026-12-08 | Draft (Gate 1, user report): *Number field* is left-aligned (was right-aligned), content-width (`chars` input, `ch`-based width) and gains a − / + stepper inside its right edge (`tabindex="-1"`, ArrowUp/ArrowDown in the field, `role="spinbutton"`); `type="number"` is banned app-wide. New size token `--size-stepper-button` (1.75 rem); *Icon* gains `minus` and `plus` (Lucide); one forced-colours row. No new colour values. | [Number fields](../plans/number-fields.md) |
| 2026-12-08 | Draft (Gate 1): new pattern *External source badge* (Skill chip shape, muted text, `aria-hidden` with hidden link text); *Icon* gains `nav-settings`, `ban` and `clock` (Lucide `settings`, `ban`, `clock`); app shell gains the "Settings" nav link after "Skills". No new tokens. | [External tools visibility](external-tools-visibility.md) |
| 2026-12-08 | Draft (Gate 1): *Fit-to-screen panel* retired (one scroll root per view, ADR 0035); `rm-fit-panel` becomes a plain panel with `overflow: clip`; tokens `--size-fit-content-min`, `--size-sticky-head-offset` and `$breakpoint-fit-height` removed; *Data table* sticky header sticks to the view's scroll root. Links: no change to the rule, two components that override it are fixed. No new tokens. | [Layout audit fixes](../plans/layout-audit-fixes.md) |
| 2026-12-09 | Draft (Gate 1): new pattern *Menu button* (labelled trigger, `busy` and `disabled` states for `rm-overflow-menu`); *Inline alert* gains a warning kind (`role="status"`, `warning` icon); *Icon* gains `download` (Lucide). Deck slides reuse the light colour tokens and Source Sans 3 (plan §5). No new tokens. | [Presentation deck](presentation-deck.md) |
| 2026-12-09 | Approved (Gate 1): *Icon* gains `users` (Lucide `users`, the same paths as `nav-pool`) for the people-in-the-pool count on a swap suggestion. *Text field* gains `readOnly` and `disabled` inputs (both default `false`; the chat composer is read-only while asking and disabled at the turn limit). No new tokens. | [Swap suggestions](swap-suggestions.md) |
| 2026-12-10 | Draft (Gate 1): *Skill chip* gains an optional years segment ("· 6 yrs", muted, hidden ", 6 years"). No new tokens. | [Resource pool §9](resource-pool.md#9-years-of-experience-draft-gate-1-2026-12-10) |
| 2026-12-11 | Draft (Gate 1): new pattern *Choice group* (native radio and checkbox in a `fieldset`, 24 px targets, option hints, nested checkbox list under a radio, disabled options state a reason). No new tokens. | [Team planning scope](team-planning-scope.md) |
| 2026-12-15 | Draft (Gate 1, user request): *Number field* puts − at the left end and + at the right end with the value centred (was left-aligned text with both buttons at the right); width formula drops the `--space-3` left padding for a fourth `--space-1`. New pattern *Icon button tooltip* (user report: clipped tooltip): the tooltip renders in the top layer through the CDK connected overlay (ADR 0045 mechanism), places itself below / sideways / above and stays inside the viewport; closes on activation; `tooltipAlign` retired from the icon button and all usages. No new tokens. | [Number field stepper ends](../plans/number-field-stepper-ends.md) |
| 2026-12-15 | Approved (Gate 1, user request): new pattern *Step nav* replaces *Route tabs* (`shared/ui/route-tabs/` is removed); new size token `--size-step-marker` (1.5 rem); *Icon* gains `lock` (Lucide). No new colour values. | [Project checkpoint steps](../plans/project-checkpoint-steps.md) |
| 2026-12-15 | User decision (final): links and navigation text never show a text underline (rest, hover, focus), including table row links, breadcrumbs (the muted exception is gone), link-style buttons, error-summary items and risk-finding links. Hover is a colour shift to `--color-primary-hover` (breadcrumb: `--color-text-muted` to `--color-text`); focus is the ring; no link inside a sentence (1.4.1). *Global rules* gains the rule; *App shell*, *Error summary*, *Data table* and *Dialog* aligned. No new tokens. | [Design system](design-system.md) |
| 2026-11-30 | Draft (Gate 1): new pattern *Fit-to-screen panel* (`shared/ui/fit-panel/`); fit-to-screen media query `(min-width: 1024px) and (min-height: 640px)` with `$breakpoint-fit-height`; new size tokens `--size-fit-content-min` and `--size-sticky-head-offset`; App shell gains the "Skills" link and a fit-mode grid; Data table gains a sticky header inside a fit panel. No new colours. | [Skills](skills.md), [Resource pool](resource-pool.md), [Projects](projects.md) |
| 2026-12-16 | Draft (Gate 1, user request): new colour tokens `--color-c4-person`, `--color-c4-container`, `--color-c4-external`, `--color-on-c4`, `--color-c4-outline`, `--color-c4-boundary`, `--color-c4-boundary-fill`, `--color-c4-arrow`, `--color-on-c4-arrow` and elevation token `--shadow-c4-node` (light and dark); new pattern *C4 architecture diagram*; *Icon* gains 12 Lucide icons for container kinds, external systems and doc counts. | [Architecture diagram](architecture-diagram.md) |
| 2026-12-16 | Revision 3 (built): six diagram mark tokens `--color-c4-detail-fill`, `--color-c4-detail-stroke`, `--color-c4-bar`, `--color-c4-dot`, `--color-c4-rim`, `--color-c4-hover`; pattern *C4 architecture diagram* gains the "Delivery and operations" panel, `architecture-legend` and `architecture-details`. | [Architecture diagram](architecture-diagram.md) |
| 2026-12-16 | Draft (Gate 1, revision 5, user request): eleven *Cloud diagram colours* `--color-diagram-*` and `--color-on-diagram-step` (light and dark); *C4 architecture diagram* gains the cloud reference style with vendored brand logos. | [Architecture diagram](architecture-diagram.md) |
| 2026-12-16 | Draft (Gate 1, user request): new pattern *Sequence diagram* for the Blueprint Flows view; reuses the C4 tokens, `--color-surface-muted`, `--color-text` and `--color-text-muted`. Replaces item B (activity diagram). No new tokens. | [Flow sequence diagrams](flow-sequence-diagrams.md) |
| 2026-12-17 | Removed the six revision 3 C4 mark tokens (`--color-c4-detail-fill`, `-detail-stroke`, `-bar`, `-dot`, `-rim`, `-hover`) and `--shadow-c4-node`, deleted from `styles.scss`; `--color-c4-*` fills stay for the sequence diagram. | [Architecture diagram](architecture-diagram.md) |
| 2026-12-15 | Document preview dialog: a use of the existing *Dialog* (size `lg`) with a footer of Download (secondary) and Close (initial focus); body shows PDF pages, Word content, plain text or an empty/error state. No new tokens or patterns. | [Document preview plan §5](../plans/document-preview.md) |
