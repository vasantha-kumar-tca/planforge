# Plan: Number fields sized to their content, left-aligned, with a stepper

- **Status**: Approved, implemented (2026-12-08). Frontend only; no API change, no new package, no ADR.
- **Pattern**: [design-system.md, Form field, Number field](../ux/design-system.md#form-field-text-number-select-text-area).

## 1. Goal

User report: number fields are far wider than their values, have no increment or decrement
button, and are right-aligned "like cash". Every number input becomes as wide as its largest
value, left-aligned like other inputs, and gets a themed − / + stepper that respects the field's
limits, with the arrow keys doing the same in the field.

- **AC1** Every number input in the app is `rm-number-field`; no `type="number"` exists.
- **AC2** Each field's width follows its largest value, not the row; touch targets stay ≥ 24 px.
- **AC3** Values are left-aligned.
- **AC4** − / + buttons and ArrowUp / ArrowDown step by `step` within `min`/`max`; the button at a
  bound is disabled; typing stays free.
- **AC5** Buttons are named "Decrease/Increase {label}", are not tab stops, and work in forced
  colours; focus, invalid and read-only states match text fields.
- **AC6** Call sites keep their bindings; they only add `chars`, `min`, `max`, `step`.

## 2. Design

### Inventory (grep of `type="number"`, `inputmode`, `rm-number-field` in `src/web/src`)

| # | Where | Purpose | Today | Min | Max | Step | Chars |
|---|---|---|---|---|---|---|---|
| 1 | `resource-pool/.../team-member-form` | Weekly capacity (hours) | `rm-number-field`, full width, right | 1 (stepper only; API: above 0) | `rules.maximumWeeklyCapacityHours` (60) | 1 | from max and `rules.maximumWeeklyCapacityDecimalPlaces`: 5 |
| 2 | `projects/.../project-form` | Duration (weeks) | `rm-number-field` numeric, full width, right | `rules.minDurationWeeks` (1) | `rules.maxDurationWeeks` (104) | 1 | 3 |
| 3 | `projects/.../estimate-editor` (task dialog, Hours) | Task estimate | raw `<input type="text" inputmode="decimal">`, 5 rem, right, own label/hint/error, "h" suffix | 1 (stepper only; API: above 0) | `maxTaskHours` input (`policy.maxTaskHours`, 400) | 1 | from max, 2 fraction digits: 6 |
| - | Proficiency (`skill-rows-editor`) | not a number input: an `rm-select-field` (themed-dropdowns plan) | - | - | - | - | - |

No `type="number"` exists today; nothing else uses `inputmode`. Note: project weeks go up to
104, so that field needs 3 characters, not 2.

### `src/web`

- `shared/ui/number-field/` (changed, same public API plus optional inputs):
  - Template: the input gets `role="spinbutton"`, ARIA values, `(keydown)` for ArrowUp/ArrowDown,
    and two `<button type="button" tabindex="-1">` with `rm-icon` `minus`/`plus`, positioned
    inside the input's right edge in a `.stepper` wrapper (pattern in the design system).
  - SCSS: remove `text-align: right` (line 7); set the `ch`-based width and right padding; host
    `--number-field-chars` style binding.
  - `number-step.ts` **new**, pure functions, unit-tested: `parseNumberText(text): number | null`
    (plain dot decimals, same grammar as `estimate-input.ts`), `stepNumber(text, direction, { min,
    max, step }): string` (rules in the design system *Stepping*), `numberFieldChars(max,
    fractionDigits): number` (integer digits of `max`, plus 1 + `fractionDigits` when > 0). This
    is display behaviour; the API stays the authority on every limit.
- `shared/ui/icon/`: add `minus`, `plus` (Lucide paths, same commit as the others).
- `styles.scss`: token `--size-stepper-button: 1.75rem`; a forced-colours rule (design system
  row "Number field stepper button"). The global text-field focus rule already covers the input
  (it is `type="text"`), so focus needs nothing new.
- `team-member-form`, `project-form`: pass `chars`, `min`, `max`, `step` (computed from `rules()`;
  `null` while rules are missing, then `chars` falls back to its default).
- `estimate-editor`: replace the raw input, label, hint and error markup with `rm-number-field`
  (`label="Hours"`, hint and error as today). The "h" suffix goes (the label says Hours). Enter
  and Escape stay as `(keydown.enter)` / `(keydown.escape)` on `<rm-number-field>` (keys bubble
  from the input). `readonly` replaces `[readOnly]`/`aria-disabled` while saving. Open focus uses
  `focus(true)` (focus and select) instead of `querySelector('#hours-field')`. The
  `task().hoursLabel` aria-label is dropped: the dialog title names the task and the visible
  label "Hours" becomes the name (WCAG 2.5.3). `estimate-editor.component.scss` loses `.input`,
  `.hint`, `.field-error` and `.label`.

Why migrate it: one stepper, one look, one set of specs.

## 3. Contracts

No endpoint or DTO change. Values shown come from existing fields:
`TeamMemberRules.maximumWeeklyCapacityHours`, `.maximumWeeklyCapacityDecimalPlaces`,
`ProjectRules.minDurationWeeks`, `.maxDurationWeeks`, `AllocationPolicy.maxTaskHours` (already the
editor's `maxTaskHours` input), and the typed text itself.

```ts
// rm-number-field: unchanged
fieldId, label, hint, errors, inputMode, value = model(''), focus()
// new optional inputs and one optional parameter
chars = input(6);                       // widest expected value, in characters (min 2)
min = input<number | null>(null);       // stepper and aria-valuemin; not an HTML attribute
max = input<number | null>(null);
step = input(1);                        // > 0
readonly = input(false);                // input read-only, both buttons disabled, keys ignored
focus(select = false): void;            // select = true also selects the text
```

Step constants at the call sites are named (`CAPACITY_STEP_HOURS = 1`, `DURATION_STEP_WEEKS = 1`,
`ESTIMATE_STEP_HOURS = 1`, `ESTIMATE_FIELD_FRACTION_DIGITS = 2`); "above 0" fields pass
`min = step`, so stepping never produces a value the API refuses. The fraction-digit constant
only sizes the field; the API still checks decimals.

## 4. Flow

Main: capacity "40", click + → `stepNumber` gives "41" → `value.set` → `valueChange` →
`editHours('41')` (clears a stale error) → focus stays in the input. Failure: typed "70" → Save →
API 400 → error above the field as today; − gives "60".

## 5. UX

```
Weekly capacity (hours)                     Duration (weeks)
Up to 60 hours, with at most 2 decimal…     Whole weeks from 1 to 104, for example 12.
+----------------------+                    +-----------------+
| 37.5        (−) (+)  |  <- 5 chars         | 12   (−) (+)    |  <- 3 chars
+----------------------+                    +-----------------+
Task dialog, Hours fact:
Hours
Enter hours above 0, up to 400.
+------------------------+
| 12.25         (−) (+)  |   [Save] [Cancel]   (Save/Cancel stay below, as today)
+------------------------+
```

States (component level; the forms' empty/loading/error states are unchanged):

| State | Look and behaviour |
|---|---|
| Focus | `--color-focus-ring` border + `--shadow-focus-field` (global rule); a button click keeps it |
| Invalid | 2 px `--color-danger` border, "Error:" text above; buttons stay usable |
| At a bound / read-only | that button / both `disabled`, opacity 0.6; read-only ignores arrows |
| Empty text | both buttons enabled; either fills `min` |
| Forced colours | `Highlight` focus outline (global); buttons per the design-system row |

Keyboard: Tab reaches the input only. ArrowUp / ArrowDown step and `preventDefault` (no caret
jump); every other key types. Enter and Escape behave as each call site does today. Screen
readers hear "spin button, 40"; voice control users say "click Increase weekly capacity".

WCAG 2.2 AA: 2.5.8 buttons 28 × 28 px; 1.4.11 icons 7.3:1 / 7.5:1; 1.4.1 disabled is also
non-interactive; 2.4.7 field focus as text fields; 1.4.10 `max-width: 100%` at 320 px;
2.5.3 names start with the action and contain the label. Nothing is hover-only.

## 6. Tests (Vitest DOM specs; layout audit per [ADR 0036](../adr/0036-layout-audit-of-built-screens-in-a-real-browser.md))

- `number-step.spec`: parse (plain, leading dot, spaces, junk, empty); up/down keeps fraction;
  rounding (0.1 + 0.2 shows 0.3); clamp at min and max; above max − gives max; below min + gives
  min; empty/junk gives min (or step); `numberFieldChars` (60/2 → 5, 104/0 → 3, 400/2 → 6).
- `number-field.spec`: `role="spinbutton"`, `aria-valuemin/max/now` (no `valuenow` for junk);
  buttons named "Decrease/Increase …" with lower-cased label; `tabindex="-1"`, Tab skips them;
  click steps and emits `valueChange` once; ArrowUp/ArrowDown step, other keys do not;
  disabled at each bound and both when `readonly`; read-only ignores arrows; `mousedown`
  default prevented; `--number-field-chars` set from `chars` (min 2); no `type="number"`;
  `focus(true)` selects; existing label, hint, error and `aria-describedby` tests still pass.
- `icon.spec`: `minus`, `plus` render.
- Call sites: `team-member-form` (capacity + from the default, bound disabled at the rules max,
  stepping clears a stale error), `project-form` (weeks bounds from rules; rules `null` → no
  ARIA bounds), `estimate-editor` and `task-details` (open focuses and selects, Enter saves,
  Escape cancels and keeps the dialog open, read-only while saving, error above the field,
  focus after an API error), `error-summary` link still focuses the field.
- Layout audit: team member dialog, project form, task dialog Hours at 1280 and 320 px, light
  and dark: each number input narrower than its row, no text under the buttons at max chars,
  buttons ≥ 24 px and hit-test to themselves, no serious or critical axe finding; one
  forced-colours screenshot.

## 7. Work breakdown (one developer brief; each step ships its tests)

1. [developer · build-ui-component] `--size-stepper-button` and the forced-colours rule in
   `styles.scss`; icons `minus`, `plus`; `number-step.ts` with its spec.
2. [developer · build-ui-component] `rm-number-field`: width, left alignment, stepper, keys,
   ARIA, `readonly`, `focus(select)`; spec.
3. [developer · add-angular-feature] `team-member-form` and `project-form` pass `chars`, `min`,
   `max`, `step`; update their specs.
4. [developer · add-angular-feature] `estimate-editor` to `rm-number-field`; trim its SCSS;
   update `estimate-editor` and `task-details` specs.
5. [developer · write-frontend-tests] Layout audit scenarios in §6; attach screenshots.

Size: S-M (1 shared component changed, 3 call sites, ~7 specs).

## 8. Risks and open questions

- **D1 (decided at gate 1: accepted)**: the estimate editor loses its "h" suffix and the task-specific
  accessible name "Estimated hours for T1 …" (now "Hours" inside the task's dialog). Recommended;
  the alternative keeps an `ariaLabel` input on the shared field.
- **D2 (decided at gate 1: step 1)**: step size 1 for hours and weeks; typing any allowed value stays free.
- `role="spinbutton"` changes the role call-site specs query (`textbox` → `spinbutton`); step 3
  and 4 update those queries.
- Themed dropdowns plan: no shared files collide; both use `--shadow-focus-field` unchanged and
  the field-shell API this plan does not touch.

## 9. ADRs written

None: no package, project or cross-layer change; the pattern lives in the design system.
