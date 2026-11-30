# Design system

- **Status**: Approved (Gate 1, 2026-11-27)

The visual and interaction rules every ReqMapper screen follows. Token names are the CSS custom
properties that `frontend-dev` declares on `:root` in
[src/web/src/styles.scss](../../src/web/src/styles.scss). Patterns name the `shared/ui/`
component that implements them. This file is written by `ux-designer`; `frontend-dev` builds
it.

Principles:

- **The API decides, the UI shows.** No pattern computes a business outcome. A status such as
  "overloaded" or "gap" is shown when an API field says so, never from a threshold in the UI.
- **Colour is never the only signal.** Every status colour comes with text or an icon.
- **Keyboard first.** Every pattern lists its keys and where focus goes.
- **WCAG 2.2 AA.** Text 4.5:1, large text and UI parts 3:1, visible focus, targets at least
  24 × 24 CSS px.

## Tokens

### Colour

Contrast ratios use the WCAG 2.x relative-luminance formula and are **rounded down** to one
decimal place. "Decorative" means the colour carries no information and has no contrast
requirement.

| Token | Value | Use | Contrast (against) |
|---|---|---|---|
| `--color-background` | `#F5F7FA` | page background behind the content | n/a (background) |
| `--color-surface` | `#FFFFFF` | cards, list rows, dialogs, inputs | n/a (background) |
| `--color-surface-muted` | `#EEF1F5` | skill chips, quiet panels | n/a (background) |
| `--color-text` | `#1A2230` | body text, headings, input text | 15.5:1 (`--color-surface`), 14.5:1 (`--color-background`), 13.7:1 (`--color-surface-muted`) |
| `--color-text-muted` | `#4A5566` | hints, secondary text, counts | 7.5:1 (`--color-surface`), 7.0:1 (`--color-background`), 6.6:1 (`--color-surface-muted`) |
| `--color-border` | `#D3D9E0` | dividers between list rows | decorative (1.4:1 against `--color-surface`); never the only edge of a control |
| `--color-border-strong` | `#6B7685` | input, select and secondary-button borders; chip outline | 4.6:1 (`--color-surface`), 4.2:1 (`--color-background`) — meets 3:1 for UI parts |
| `--color-primary` | `#1F5FAD` | primary button fill, links, secondary-button text | 6.3:1 as text on `--color-surface`, 5.9:1 on `--color-background` |
| `--color-primary-hover` | `#174A87` | primary button fill on hover and active | 8.8:1 (`--color-on-primary` on it) |
| `--color-on-primary` | `#FFFFFF` | text and icons on `--color-primary` | 6.3:1 (`--color-primary`) |
| `--color-focus-ring` | `#1F5FAD` | the focus outline of every focusable element | 6.3:1 (`--color-surface`), 5.9:1 (`--color-background`), 5.5:1 (`--color-danger-surface`) |
| `--color-danger` | `#B3261E` | error text, invalid-input border, danger button fill | 6.5:1 as text on `--color-surface`, 6.0:1 on `--color-background`, 5.7:1 on `--color-danger-surface` |
| `--color-danger-hover` | `#8F1E18` | danger button fill on hover and active | 8.8:1 (`--color-on-danger` on it) |
| `--color-on-danger` | `#FFFFFF` | text on `--color-danger` | 6.5:1 (`--color-danger`) |
| `--color-danger-surface` | `#FCEDEC` | error summary and error state background | 13.7:1 (`--color-text` on it) |
| `--color-success` | `#1E7A3C` | success icon and success-message border | 5.3:1 (`--color-surface`), 4.8:1 (`--color-success-surface`) |
| `--color-success-surface` | `#EAF5EE` | success status message background | 13.9:1 (`--color-text` on it) |
| `--color-backdrop` | `rgb(26 34 48 / 60%)` | the modal dialog backdrop | decorative |
| `--color-status-running` | `#1F5FAD` | icon of a running stage (Processing status), progress bar fill | 6.3:1 (`--color-surface`), 5.2:1 (`--color-surface-muted`, the bar track) — meets 3:1 for UI parts. Same value as `--color-primary`, separate name so status colours can change on their own. Day 3a, proposed |

**Reserved for later screens (named now, values set when the pattern is detailed).** These
names are fixed so later features do not invent synonyms. Each one gets a value, a calculated
contrast ratio and an icon or text rule before it is used:
`--color-status-overloaded`, `--color-status-at-capacity`, `--color-status-available` (utilisation
bar, Day 5–6), `--color-status-gap` (skill gap alert, Potential Gap badge), `--color-tag-mandated`,
`--color-tag-preferred`, `--color-tag-pool-aligned`, `--color-tag-recommended` (origin tags,
Day 4), `--color-status-warning` (warnings such as "external tools unreachable", Day 8).
`--color-status-running` got its value on Day 3a (table above).

### Spacing

One scale in 4 px steps. Use the token, never a raw value.

| Token | Value |
|---|---|
| `--space-1` | `0.25rem` (4 px) |
| `--space-2` | `0.5rem` (8 px) |
| `--space-3` | `0.75rem` (12 px) |
| `--space-4` | `1rem` (16 px) |
| `--space-5` | `1.5rem` (24 px) |
| `--space-6` | `2rem` (32 px) |
| `--space-7` | `3rem` (48 px) |

### Sizes

| Token | Value | Use |
|---|---|---|
| `--size-content-max` | `72rem` | maximum width of the main content column |
| `--size-control-height` | `2.5rem` (40 px) | height of inputs, selects and standard buttons |
| `--size-control-height-compact` | `2rem` (32 px) | row-action buttons (Edit, Delete, Remove) |
| `--size-target-min` | `1.5rem` (24 px) | the smallest target allowed anywhere (WCAG 2.5.8) |
| `--size-dialog-md` | `40rem` | width of a form dialog on medium and wide screens |
| `--size-dialog-sm` | `28rem` | width of a confirm dialog on medium and wide screens |
| `--size-focus-ring` | `2px` | focus outline width |
| `--size-focus-offset` | `2px` | gap between the element and its focus outline |
| `--size-border` | `1px` | standard border width |
| `--size-border-invalid` | `2px` | border width of an input that has an error |
| `--size-progress-height` | `0.5rem` (8 px) | height of a progress bar track (Day 3a, proposed) |
| `--size-border-drop-zone` | `2px` | dashed border of a file drop zone (Day 3a, proposed) |

**Breakpoints.** CSS custom properties cannot be used in media queries, so the breakpoints are
Sass variables in one partial (location is frontend-dev's choice), used by every component:

| Name | Range | Sass variable |
|---|---|---|
| narrow | below 600 px | (default, mobile first) |
| medium | 600 px to 1023 px | `$breakpoint-medium: 600px` |
| wide | 1024 px and up | `$breakpoint-wide: 1024px` |

Layouts must also reflow at 320 CSS px wide (400 % zoom, WCAG 1.4.10) without horizontal
scrolling. The narrow layout covers this.

### Typography

| Token | Value | Use |
|---|---|---|
| `--font-family-base` | `"Segoe UI", system-ui, -apple-system, Roboto, "Helvetica Neue", Arial, sans-serif` | all text |
| `--font-size-sm` | `0.875rem` (14 px) | hints, chips, counts |
| `--font-size-md` | `1rem` (16 px) | body text, inputs, buttons |
| `--font-size-lg` | `1.25rem` (20 px) | dialog titles, list-row names |
| `--font-size-xl` | `1.5rem` (24 px) | page title (`h1`) |
| `--line-height-tight` | `1.25` | headings, chips |
| `--line-height-base` | `1.5` | body text, hints, messages |
| `--font-weight-regular` | `400` | body text |
| `--font-weight-semibold` | `600` | headings, labels, buttons, list-row names |

Inputs use `--font-size-md` or larger, so mobile browsers do not zoom on focus. Text must stay
readable with user text spacing overrides (WCAG 1.4.12): no fixed heights on text containers.

### Elevation

| Token | Value | Use |
|---|---|---|
| `--radius-sm` | `4px` | inputs, buttons |
| `--radius-md` | `8px` | list rows on narrow screens, dialogs, state panels |
| `--radius-pill` | `999px` | chips |
| `--shadow-raised` | `0 1px 2px rgb(26 34 48 / 12%)` | list rows, panels |
| `--shadow-dialog` | `0 8px 24px rgb(26 34 48 / 24%)` | dialogs |

Shadows are decorative. Every surface that needs an edge also has a border or a background
change.

### Motion

| Token | Value | Use |
|---|---|---|
| `--motion-duration-fast` | `120ms` | hover and focus colour changes |
| `--motion-duration-base` | `200ms` | dialog fade-in, status message appearing |
| `--motion-easing-standard` | `cubic-bezier(0.2, 0, 0, 1)` | all transitions |

Under `@media (prefers-reduced-motion: reduce)`, `styles.scss` sets both durations to `0ms`,
and the loading spinner stops rotating (its text label still says what is happening). No
information is conveyed by motion alone.

### Global rules for `styles.scss`

- `body`: `--font-family-base`, `--font-size-md`, `--line-height-base`, `--color-text` on
  `--color-background`.
- **Focus**: every focusable element uses `:focus-visible { outline: var(--size-focus-ring)
  solid var(--color-focus-ring); outline-offset: var(--size-focus-offset); }`. Never
  `outline: none` without this replacement. An `outline` (not a `box-shadow`) is used so the
  ring stays visible in Windows forced-colours mode.
- **`.visually-hidden`**: the standard clip pattern, for text that screen readers need and
  sighted users do not (for example "Error:" before an error message).
- **Forced colours**: chips, buttons and the error summary keep a `1px` border (transparent
  where the design has none), so they stay visible under `forced-colors: active`.

## Patterns

Each pattern: purpose, anatomy, states, keyboard, ARIA, copy rules, implementing component.
Components live in `src/web/src/app/shared/ui/<name>/` and take inputs and emit outputs only
(no services, no HTTP).

### App shell

- **Purpose**: the frame around every routed page.
- **Anatomy**: a "Skip to main content" link (first focusable element, visible on focus), a
  header with the product name "ReqMapper" (text, not a heading: each page owns its `h1`), a
  `<nav aria-label="Main">` with one link per module, and `<main id="main-content"
  tabindex="-1">` holding the router outlet.
- **States**: the nav link of the current route has `aria-current="page"` and a visible
  indicator that is not colour only (a 3 px bottom border in `--color-primary` plus
  `--font-weight-semibold`).
- **Keyboard**: Tab order is skip link, nav links, then page content. The skip link moves focus
  to `<main>`.
- **Document title**: each route sets `<page name> · ReqMapper` (Angular route `title`).
- **Implementation**: `core/layout/` (an app singleton, not `shared/`). Day 1 has one nav link:
  "Resource pool". Day 3a adds "Projects" after it; it is current on `/projects` and every
  route below it.

### Button

- **Purpose**: every action. Links (`<a>`) are for navigation only.
- **Anatomy**: a native `<button>` with visible text; an optional leading icon is decorative
  (`aria-hidden="true"`).
- **Variants**:
  | Variant | Fill | Text | Border | Use |
  |---|---|---|---|---|
  | primary | `--color-primary` (hover `--color-primary-hover`) | `--color-on-primary` | none (transparent 1 px for forced colours) | the one main action of a page or dialog |
  | secondary | `--color-surface` | `--color-primary` | `--color-border-strong` | Cancel, Edit, Add skill, Try again |
  | danger | `--color-danger` (hover `--color-danger-hover`) | `--color-on-danger` | none (transparent 1 px) | the confirm button of a destructive action only |
  | quiet | transparent | `--color-primary`, underlined on hover | none | low-emphasis row actions such as Remove |
- **Sizes**: standard height `--size-control-height`; compact `--size-control-height-compact`
  for row actions. Horizontal padding `--space-4` (standard) or `--space-3` (compact). Never
  smaller than `--size-target-min` in either direction.
- **States**: default, hover, focus-visible (focus ring), active, **busy**. Busy: the text
  changes to the busy label (for example "Saving…"), a decorative spinner appears before it,
  and the button gets `aria-disabled="true"` and ignores activation. Do not use the `disabled`
  attribute for busy buttons: it drops focus to `<body>`.
- **Accessible name**: the visible text. When the visible text needs context ("Edit" in a list
  row), use `aria-label` that **starts with the visible text** ("Edit Rahul Mehta"), so voice
  control still works (WCAG 2.5.3).
- **Copy**: a verb, sentence case, no full stop: "Add team member", "Save", "Delete".
- **Implementation**: `shared/ui/button/`, an attribute component on the native element
  (`button[rmButton]`) with inputs `variant` (`primary | secondary | danger | quiet`), `size`
  (`standard | compact`), `busy` (boolean) and `busyLabel` (text). Not built yet.

### Form field (text, number, select)

- **Purpose**: one labelled input with its hint and its error.
- **Anatomy** (top to bottom): label (`--font-weight-semibold`), hint (`--color-text-muted`,
  `--font-size-sm`, optional), error message (`--color-danger`, `--font-size-sm`, only when
  there is an error), then the control (height `--size-control-height`, border
  `--size-border` `--color-border-strong`, radius `--radius-sm`). The error sits above the
  control so it is not hidden by the on-screen keyboard or an autocomplete popup.
- **Kinds**:
  - **Text field**: `<input type="text">`.
  - **Number field**: `<input type="text" inputmode="decimal">`. Not `type="number"`: that
    changes values on mouse-wheel scroll and reads badly in screen readers. The field accepts
    the text; the owning form converts it. No `step`, `min` or `max` attributes (invalid on a
    text input); limits such as a maximum or a number of decimal places are stated in the hint,
    from API values, and enforced by the API. A pre-filled value is shown in its shortest form
    (40, 37.5; never 40.00 or 37.50) with a dot as the decimal separator.
    The `inputMode` input is `decimal` (default) or `numeric` (whole numbers such as weeks,
    Day 3a); both stay `type="text"`.
  - **Select field**: native `<select>`, with a first option "Select" (empty value) when the
    field has no default.
  - **Text area** (Day 3a, proposed): native `<textarea>` with a `rows` input (default 8),
    `resize: vertical`, no `maxlength`; Enter adds a line and never submits. Same label, hint,
    error and ARIA rules. `shared/ui/text-area-field/`. Not built yet.
- **States**: default; focus (focus ring); **invalid**: border `--size-border-invalid`
  `--color-danger`, `aria-invalid="true"`, and the error text visible with a leading
  visually hidden "Error:". The border change is never the only signal: the message is always
  shown.
- **ARIA**: `<label for>` linked to the control's `id`. `aria-describedby` lists the hint id,
  then the error id when present. Fields are not marked with an asterisk: when every field of a
  form is required, the form says so once at the top.
- **Copy**: label is a noun in sentence case ("Name", "Weekly capacity (hours)"). Hints state a
  fact the user needs before typing. Error messages from the API are shown **verbatim**; the UI
  writes its own text only for problems the API never sees (input that is not a number, a
  select left on "Select", a failed request).
- **Implementation**: `shared/ui/text-field/`, `shared/ui/number-field/`,
  `shared/ui/select-field/`. Common inputs: `label`, `hint` (optional), `errors` (`string[]`,
  each shown on its own line), `fieldId`; the value is bound two-way (`model()` or
  ControlValueAccessor, frontend-dev's choice). Select field also takes `options`
  (`{ value, label }[]`) and `placeholder`. Each exposes `focus()` so an error summary or a
  form can move focus to it. Not built yet.

### Error summary

- **Purpose**: after a failed submit, one place that says the form was not saved and lists
  every problem.
- **Anatomy**: a panel at the top of the form (`--color-danger-surface`, border
  `--size-border` `--color-danger`, radius `--radius-sm`) with an error icon (decorative), a
  heading, and a list. Each list item that belongs to a field is a link-styled button (text
  `--color-danger`, underlined) that moves focus to that field. Items with no field (a failed
  request) are plain text.
- **States**: hidden when there are no errors. Shown after a failed submit; it then receives
  focus (`tabindex="-1"`, `aria-labelledby` its heading) so a screen reader reads it at once.
  It disappears once the user submits again successfully or closes the form.
- **Keyboard**: Tab moves through the items; Enter or Space on an item focuses its field.
- **ARIA**: not a live region (it is focused instead; both would read it twice).
- **Copy**: heading names the outcome ("The team member was not saved"); items are the field
  messages, prefixed with the row when the field repeats ("Skill 2: Enter a skill name.").
- **Implementation**: `shared/ui/error-summary/`, inputs `heading` and `items`
  (`{ message: string; targetId: string | null }[]`); it focuses the target element by id
  itself. Exposes `focus()`. Not built yet.

### Record list

- **Purpose**: a short list of records (Day 1: team members) where each record has a few
  values and row actions. For many columns that need sorting and comparison (the allocation
  board, Day 5–6) a **data table** pattern will be added; it is not specified yet.
- **Anatomy**: a `<ul>` (with `role="list"`, so list semantics survive `list-style: none` in
  Safari); each `<li>` is one record with its name as a heading (one level below the page
  heading), its values with visible text units (no column header to explain them), and its
  actions at the end. Rows are `--color-surface` with a `--color-border` divider between rows
  (wide and medium) or separate cards with `--radius-md` and `--shadow-raised` (narrow).
- **Layout**: CSS grid. Wide: one line per record, columns aligned across rows. Medium: name,
  values and actions on the first line, long values (chips) on the second. Narrow: everything
  stacked; actions in one row at the bottom of the card.
- **Keyboard**: the row itself is not focusable; its actions are, in reading order. Screen
  reader users can jump between records with heading navigation.
- **Implementation**: no shared component; each feature's list component applies the pattern.
- **Compact variant** (Day 2, Approved (Gate 1, 2026-11-28); first use: the skills panel, [resource-pool.md
  §8](resource-pool.md#8-skills-panel-and-alias-suggestions-day-2)): for long lists of short
  records (30+ skills) where a heading per record would flood heading navigation. The record
  name is `--font-weight-semibold` text, **not a heading**; the list itself is labelled by the
  heading above it (`aria-labelledby`). One grid line per record on wide and medium
  (`minmax(0, 1fr) auto auto`: name with a secondary line in `--color-text-muted`
  `--font-size-sm`, a value such as "3 holders", then actions); narrow stacks the actions in one
  row at equal width. `--color-border` dividers, no cards. Records without actions are plain
  text. Values carry their unit in visible text.

### Inline alert

- **Purpose**: an error that belongs to one record or card in a list (for example a confirm that
  the API refused), shown next to it, without a dialog or an error summary. Approved (Gate 1, 2026-11-28);
  first use [resource-pool.md §8](resource-pool.md#8-skills-panel-and-alias-suggestions-day-2).
- **Anatomy**: one line or short paragraph in `--color-danger` (6.5:1 on `--color-surface`),
  `--font-size-sm`, starting with a visually hidden "Error:", placed directly under the
  record's buttons. Same look as the confirm dialog's error slot.
- **ARIA**: the element has `role="alert"` and is rendered only when there is a message, so its
  appearance is announced; focus stays on the button that was pressed.
- **Lifetime**: cleared when the user acts on that record again or the list reloads.
- **Copy**: the API's message verbatim when it names the problem (409), otherwise "Could not
  {verb} {thing}. Try again."
- **Implementation**: no shared component on Day 2 (one use); the feature component renders it.
  Extract to `shared/ui/` when a second feature needs it.

### Skill chip

- **Purpose**: shows one skill and its proficiency. Used for members on Day 1, and later on
  tasks and blueprint choices.
- **Anatomy**: a pill (`--radius-pill`, `--color-surface-muted` fill, `--size-border`
  `--color-border-strong` outline, `--font-size-sm`, `--line-height-tight`, padding
  `--space-1` `--space-2`) holding the skill name, then the proficiency number in a small
  inner badge (`--font-weight-semibold`, separated by a `--color-border-strong` left border).
  Visible: `C#  5`.
- **Accessible text**: "C#, proficiency 5". The words ", proficiency" are visually hidden. The
  screen that uses chips explains the scale once in visible text ("{min} is the lowest, {max}
  the highest"), with both ends taken from the API (on Day 1, `TeamMemberRules`), never written
  as literals.
- **States**: display only on Day 1 (not focusable, no hover). An interactive chip variant
  would need its own keyboard rules first.
- **Rules**: chips wrap; they are never truncated. A chip list is a `<ul role="list">` with a
  visually hidden label ("Skills").
- **Implementation**: `shared/ui/skill-chip/`, inputs `name` (`string`) and `proficiency`
  (`number`). Not built yet.

### Dialog

- **Purpose**: a short, focused task over the current page (add or edit a record) without
  leaving it.
- **Anatomy**: a native `<dialog>` opened with `showModal()` (the page behind becomes inert and
  the backdrop is `--color-backdrop`). Three parts: **header** with the title (`h2`,
  `--font-size-lg`), **body** (the only part that scrolls), **footer** with the buttons,
  right-aligned, secondary first and primary last in both DOM and visual order. Surface
  `--color-surface`, radius `--radius-md`, shadow `--shadow-dialog`, padding `--space-5`.
  Width: `--size-dialog-md` (form) or `--size-dialog-sm` (confirm), at most
  `100vw - 2 × --space-4`; height at most `90dvh`. Narrow: full screen (`100vw × 100dvh`,
  no radius).
- **Focus not obscured**: header and footer are outside the scroll container, so they never
  cover a focused field (WCAG 2.4.11).
- **Keyboard**: focus is trapped by `showModal()`. On open, focus goes to the element the
  screen spec names (first field for a form, the safe button for a confirm). Escape fires
  `cancel`: the component prevents the native close and emits `cancelRequested`; the owner
  decides. While the owner reports busy, Escape is ignored. On close, the **owner** moves focus
  to the element the screen spec names (normally the trigger). Do not rely on the browser's
  automatic focus return: the trigger may no longer exist.
- **ARIA**: `aria-labelledby` the title; `aria-describedby` the intro text when there is one.
- **Implementation**: `shared/ui/dialog/`, inputs `open` (boolean), `heading`, `size`
  (`md | sm`), `busy` (boolean); output `cancelRequested`; body and footer projected
  (`<ng-content select="[rmDialogFooter]">`). Not built yet.

### Confirm dialog

- **Purpose**: confirm a destructive action, such as deleting a team member.
- **Anatomy**: the dialog pattern at `sm` size: title as a question naming the thing ("Delete
  Rahul Mehta?"), one sentence on the consequence, an error message slot, and two buttons:
  Cancel (secondary) and the action (danger), named with the verb ("Delete"), never "OK" or
  "Yes".
- **States**: open; busy (action button busy, Cancel and Escape ignored); error (message in
  `--color-danger` with a visually hidden "Error:", in a `role="alert"` element; both buttons
  active again).
- **Keyboard**: initial focus on **Cancel**, the safe choice. Tab moves between Cancel and the
  action. Enter or Space activates the focused button. Escape is Cancel.
- **Implementation**: `shared/ui/confirm-dialog/`, inputs `open`, `heading`, `message`,
  `confirmLabel`, `busyLabel`, `busy`, `error` (`string | null`); outputs `confirmed`,
  `cancelled`. Built on the dialog component. Not built yet.

### Status message

- **Purpose**: tells the user an action succeeded ("Added Rahul Mehta to the resource pool."),
  without moving focus.
- **Anatomy**: a panel above the content it is about: `--color-success-surface`, a `4px` left
  border in `--color-success`, a check icon in `--color-success` (decorative), text in
  `--color-text`. The text says what happened, so the icon and colour are not the only signal.
- **ARIA**: the page renders one **persistent** `role="status"` container (polite live region)
  that exists from the first render, empty; the message text is placed inside it. A live region
  inserted at the same time as its text is often not announced.
- **Lifetime**: stays until the next user action that starts something new (opening a dialog,
  Retry), then it is cleared. It does not time out, so nobody misses it (WCAG 2.2.1).
- **Implementation**: `shared/ui/status-message/`, input `message` (`string | null`). Not built
  yet.

### Progress bar

Day 3a, proposed; first use [projects.md §5.2](projects.md#52-project-detail-projectsprojectid-pagesproject-detail-page).

- **Purpose**: shows a percentage that the API (or, for uploads, the browser) measured. Only
  for measurable progress: a stage with no percentage shows no bar, never an indeterminate or
  fake one.
- **Anatomy**: a track (`--color-surface-muted`, `--size-border` `--color-border-strong`,
  radius `--radius-pill`, height `--size-progress-height`, full width of its container) with a
  fill in `--color-status-running` (5.2:1 against the track); the number "{n} %" is always shown
  as text next to or above the bar, so the bar is never the only signal.
- **ARIA**: native `<progress max="100" value="n">` (or `role="progressbar"` with
  `aria-valuenow`, `aria-valuemin="0"`, `aria-valuemax="100"`), with an accessible name from the
  `label` input ("Upload progress for scope-v2.md"). Not a live region: value changes are not
  announced; the owning screen announces outcomes.
- **Motion**: the fill width may transition with `--motion-duration-base`; none under reduced
  motion.
- **Forced colours**: the track border and fill use system colours (`CanvasText`, `Highlight`).
- **Implementation**: `shared/ui/progress-bar/`, inputs `value` (0–100) and `label`. Not built
  yet.

### Processing status

Day 3a, proposed; first use projects.md §5.2. Will also serve the step states of *Streaming
agent progress*.

- **Purpose**: one line that says which stage a long-running item is in, with a percentage
  when one is measured, and a detail line (a result such as "42 chunks" or a failure reason).
- **Anatomy**: icon (decorative, `aria-hidden`) + stage label (`--font-weight-semibold`) +
  "{n} %" when present; then a progress bar when there is a percentage; then the detail text
  (`--font-size-sm`; `--color-text` for results, `--color-danger` for a failure reason).
- **Stages and signals** (the label is always text; icon and colour repeat it):
  | Kind | Icon | Colour | Example labels |
  |---|---|---|---|
  | waiting | clock | `--color-text-muted` (7.5:1 on `--color-surface`) | Queued |
  | running | spinner, or an arrow for uploads | `--color-status-running` | Uploading, Checking, Extracting, Chunking |
  | done | check | `--color-success` | Ready |
  | failed | error (exclamation) | `--color-danger` | Failed |
  The screen names the stages; the component only knows the four kinds and the text it is
  given. Which stage applies comes from an API field, never from a UI rule.
- **ARIA**: no live region in the component (several rows update at once). The page's polite
  status region announces only outcomes the screen spec lists.
- **Motion**: the spinner stops under reduced motion; the label still says the stage.
- **Implementation**: `shared/ui/processing-status/`, inputs `kind` (`waiting | running |
  done | failed`), `label`, `percentage` (`number | null`), `progressLabel`, `detail` (`string |
  null`). Not built yet.

### File drop zone

Day 3a, proposed; first use projects.md §5.2.

- **Purpose**: choose files with a button or by dragging them in.
- **Anatomy**: a panel (`--color-surface`, dashed `--size-border-drop-zone`
  `--color-border-strong` (4.6:1), radius `--radius-md`, padding `--space-5`) holding the text
  "Drag files here, or" (medium and wide only), a secondary **button** (the only focusable
  element), and a hint (`--color-text-muted`, `--font-size-sm`) naming the accepted types and
  size limit from API values. A visually hidden `<input type="file">` with `tabindex="-1"` and
  `aria-hidden="true"` is opened by the button.
- **States**: default; **drag-over** (border `--color-primary`, background
  `--color-surface-muted` (text 13.7:1), the text changes to "Drop to upload": the text change is
  the signal, not the colour); disabled (button `aria-disabled`).
- **Keyboard**: Tab reaches the button; Enter or Space opens the picker. Dragging is never the
  only way (WCAG 2.5.7).
- **Behaviour**: a drop emits the same output as the picker. The zone does not check types or
  sizes; the owner decides. Dropping outside the zone must not open the file in the browser (the
  owning page prevents the default on `dragover`/`drop`).
- **Implementation**: `shared/ui/file-drop-zone/`, inputs `accept` (string), `multiple`,
  `buttonLabel`, `hint`, `disabled`; output `filesSelected` (`File[]`). Not built yet.

### Empty, loading and error states

Page-level states for any screen that shows data. Each occupies the content area below the page
header, in a panel (`--color-surface`, `--radius-md`, padding `--space-6`, centred text on
medium and wide, left-aligned on narrow).

| State | Anatomy | ARIA | Implementation |
|---|---|---|---|
| **Loading** | a spinner (decorative, `aria-hidden`, stops under reduced motion) and a text label saying what is loading ("Loading the resource pool…"). No skeleton rows on Day 1. | the label is inside the page's persistent `role="status"` region | `shared/ui/loading-state/`, input `label` |
| **Empty** | a heading saying there is nothing yet, one or two sentences on what belongs here, and the primary action that fixes it | none (static content) | `shared/ui/empty-state/`, inputs `heading`, `message`; the action is projected |
| **Error** | `--color-danger-surface` panel with an error icon (decorative), a heading saying what failed, a sentence on what to check, and a "Try again" secondary button | the panel has `role="alert"` so its appearance is announced | `shared/ui/error-state/`, inputs `heading`, `message`, `retryLabel`; output `retry` |

Copy rules: say what happened in the domain's words, then what to do. No error codes, stack
traces, IDs or raw ProblemDetails text on screen.

### Later patterns (outline only, detailed when their feature is designed)

These are named now so the system is ready; none is built on Day 1.

- **Origin tag chip** (Day 4): exactly one of *Mandated*, *Preferred*, *Pool-Aligned*,
  *Recommended*, shown from the API's tag field, always as visible text with its own
  `--color-tag-*` token and icon. **Potential Gap** is a separate badge shown when the API marks
  the choice, with text "Potential gap" and a warning icon, never colour alone.
- **Utilisation bar** (Day 5–6): shows the API's utilisation value as a bar plus the number as
  text ("212 of 256 h, 83 %", all values from API fields). State colours
  (`--color-status-available`, `--color-status-at-capacity`, `--color-status-overloaded`) follow
  an API flag such as `isOverloaded`, never a threshold in the UI; the overloaded state also
  shows the word "Overloaded" and an icon.
- **Skill gap alert** (Day 6): an alert panel naming the task and the missing skill, with the
  API's hire or upskill recommendation as text and `--color-status-gap` plus an icon.
- **Streaming agent progress** (Day 3–7): an ordered list of steps with a text state per step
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
