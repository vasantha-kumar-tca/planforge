# Plan: Number field with − and + at its ends; projects start at 1 week; tooltips never clipped

- **Status**: Draft (Gate 1), 2026-12-15, revision 1 (adds the tooltip fix). Frontend
  (`src/web`) plus the layout audit (`.claude/tools/preview-shots/`). No package, no API change,
  no new ADR (§9).
- **Pattern**: [Number field](../ux/design-system.md#form-field-text-number-select-text-area)
  and [Icon button tooltip](../ux/design-system.md#icon-button-tooltip) (both updated). Builds on
  [number-fields.md](number-fields.md).

## 1. Goal

In Create project the user sets the duration with − and + at the two ends of the box and the
value in the middle, and a new project starts at 1 week instead of an empty box. The layout lives
in the shared number field, so every number box (Duration; Weekly capacity; Total years of
experience; Years per skill row) changes the same way.

The user also saw the Duration + tooltip cut off at the dialog's left edge ("...se duration
(weeks)"). Cause: the icon button tooltip is a `position: absolute` child of the button, so any
`overflow` ancestor (dialog body, panel, table scroller) or the viewport clips it; `tooltipAlign`
only chose which side gets cut. The fix moves every icon button tooltip into the top layer and
lets it place itself.

- **AC1** Every number field renders `[−] [value] [+]`: − at the left end, + at the right end,
  value centred.
- **AC2** Unchanged: buttons `tabindex="-1"`, ArrowUp/ArrowDown, `min`/`max` disable the
  buttons, names, `role="spinbutton"` ARIA, hint and errors, width from `chars`, `readonly`.
- **AC3** Create project opens with Duration = 1; Edit shows the saved value; Cancel and
  validation unchanged.
- **AC4** No icon button tooltip is clipped by a dialog, panel, table or the viewport: it opens
  below, centred, and moves sideways or above when there is no room.
- **AC5** Tooltip contract kept: WCAG 1.4.13 (hoverable, Escape, persistent), `aria-describedby`
  text present at rest, hidden under `(hover: none)`, forced-colours look.
- **AC6** `tooltipAlign` is removed from the icon button and its 12 usages.
- **AC7** Specs and the layout audit (ADR 0036) cover AC1-AC5, including a dialog tooltip at the
  edge of a 320 px screen.

## 2. Design

- **Backend**: no change.
- **`shared/ui/number-field/`** (same public API):
  - `number-field.html`: in `.input-frame` the order becomes **decrease button, input, increase
    button**; the `.stepper` wrapper goes. DOM order equals visual order (WCAG 1.3.2). Buttons
    keep every attribute except `tooltipAlign`. The input stays the only Tab stop.
  - `number-field.scss`: the input keeps the border and focus glow, gets `text-align: center`
    and `padding-inline: calc(var(--size-stepper-button) + 2 * var(--space-1))`. Each
    `.step-button` is `position: absolute; top: 50%; transform: translateY(-50%)`, at
    `inset-inline-start` / `inset-inline-end: var(--space-1)`. Frame width
    `calc(var(--number-field-chars) * 1ch + 2 * var(--size-stepper-button) + 4 * var(--space-1) + 2 * var(--size-border))`
    (8 px narrower). Look, hover, disabled and forced colours unchanged.
  - `number-field.ts`: comment only ("− at the left end, + at the right end").
- **`shared/ui/icon-button/`** (the tooltip fix):
  - **Approach: CDK connected overlay with `usePopover: 'inline'`**, as `rm-select-field` and
    `rm-combobox-field` already do (ADR 0045). The tooltip renders in the top layer: no
    `overflow` ancestor clips it, it sits above an open modal `<dialog>`, and the CDK takes the
    first position that fits, pushes it inside the viewport when none fits, and follows scroll.
  - **Why**: `src/web` has no `browserslist`, so Angular 22's default (Baseline Widely
    Available) applies. CSS anchor positioning with `position-try-fallbacks` is outside it
    (Firefox shipped it only around 2026). A hand-made Popover API version is inside it but would
    repeat the measuring, flipping and scroll code the CDK gives us and we already ship.
  - `tooltip-positions.ts` (new, like `option-list-positions.ts`): `TOOLTIP_POSITIONS:
    ConnectedPosition[]` in order: below centred; below, left edges aligned; below, right edges
    aligned; then the same three above. `TOOLTIP_VIEWPORT_MARGIN_PX = 8` (`--space-2`). Offsets
    0: the gap comes from the hit area.
  - `icon-button.html`: `<ng-content />`; a permanent `<span class="visually-hidden"
    [id]="tooltipId">` with `tipText()` (the `aria-describedby` target at rest, as today); an
    `<ng-template [cdkConnectedOverlay]="{ origin: host, usePopover: 'inline', positions, push:
    true, viewportMargin }" [cdkConnectedOverlayOpen]="tipVisible()">` holding
    `<span #tip class="tooltip-hit-area" aria-hidden="true" (mouseleave)="onTipLeave($event)"><span class="tooltip">{{ tipText() }}</span></span>`.
    If the object form lacks `push` or `viewportMargin`, use the `cdkConnectedOverlayPush` /
    `cdkConnectedOverlayViewportMargin` inputs. The visible copy is `aria-hidden`, so the text is
    read once.
  - `icon-button.ts`: remove `tooltipAlign`; import `OverlayModule`. Show on `mouseenter` and
    `focus` (as today). Hide on `blur` and Escape (as today); on **click** (new: once the action
    is taken the tooltip gets out of the way, so it never covers the menu an overflow trigger
    opens below it); on button `mouseleave` **unless** `relatedTarget` is inside `#tip`;
    `onTipLeave` hides unless `relatedTarget` is the host. Hoverable without timers. Comment
    rewritten.
  - `icon-button.scss`: `:host` drops `position: relative`. `.tooltip-hit-area`: `display:
    block; padding-block: var(--space-1)` (transparent bridge from button to text); `display:
    none` under `(hover: none)`. `.tooltip` keeps fill, text, radius, padding, type and the
    forced-colours rule; drops `position`, `z-index`, `top`, `left`, `transform`, `.align-end`;
    gains `max-width: calc(100vw - 2 * var(--space-2))` so a long label wraps on 320 px.
- **Usages**: remove `tooltipAlign="end"` from `shared/ui/` `dialog`, `details-panel`,
  `overflow-menu`, `toast`, `number-field` (×2) and `features/projects/components/`
  `blueprint-table`, `document-row`, `plan-tree`, `project-header`, `project-table` (×2).
  `sidebar-nav` is fixed with no edit.
- **`project-form.component.ts`**: constant `DEFAULT_DURATION_WEEKS = 1` ("A new project starts
  at the shortest common plan length: one week.") next to `DURATION_STEP_WEEKS`; `duration`
  becomes
  `linkedSignal(() => this.mode() === 'create' ? String(DEFAULT_DURATION_WEEKS) : String(this.project()?.durationWeeks ?? ''))`.
  Draft, shape check and submit unchanged.

  **Why a constant, not `ProjectRules.minDurationWeeks`**: (1) rules can be `null` (loading or
  failed) and the box would open empty; (2) a `linkedSignal` reading `rules()` recomputes when
  they arrive and overwrites what the user typed; (3) default and minimum are different ideas.
  If the API minimum rises, − is disabled, + steps to it and the API reports the value on save.
  Before the rules load the box shows 1, the lower bound is the constant
  `DURATION_MIN_WEEKS_WITHOUT_RULES = 1` (− is disabled at 1, so a click cannot step to 0), + is
  enabled and the hint reads "Whole weeks, for example 12.". Once the rules arrive the bound is
  `minDurationWeeks`.

## 3. Contracts

No DTO, endpoint or model change. Duration shows the typed text, starting with
`DEFAULT_DURATION_WEEKS` (create) or `ProjectDetail.durationWeeks` via `ProjectFormSource`
(edit); bounds from `ProjectRules.minDurationWeeks` / `maxDurationWeeks`. Tooltip text is
`label` (plus `shortcut`), as today.

`IconButton`: `label: input.required<string>()`, `shortcut: input<string | null>(null)`;
**`tooltipAlign` removed**. New constants `TOOLTIP_POSITIONS`, `TOOLTIP_VIEWPORT_MARGIN_PX`.

## 4. Flow

1. Create project opens with Duration "1"; with rules loaded (min 1) − is disabled.
2. User points at +: "Increase duration (weeks)" opens below it, whole; near the dialog's edge
   it shifts sideways instead of being cut.
3. Two clicks on +: the tooltip closes on the first, the value reads 3, − is enabled.
4. Save sends `durationWeeks: 3`.

Failure: the user clears the box and saves; the API's message shows under the field and in the
summary, as today.

## 5. UX

Screens: Create/Edit project ([projects.md](../ux/projects.md#53-create-or-edit-project-dialog-on-projects-and-projectsprojectid)),
member form and skill rows ([resource-pool.md](../ux/resource-pool.md)), and every screen with
an icon button (dialogs, details panel, toasts, menus, project tables, plan tree).

```
Before                               After
[ 1           (−)(+) ]               [ (−)    1    (+) ]
                |se duration (weeks)|    [Increase duration (weeks)]
                 ^ clipped by dialog      top layer, kept on screen
```

- **Keyboard and focus**: Tab reaches the input only; arrows step; a click on − or + keeps focus
  in the input. Other icon buttons show the tooltip on focus; it never takes focus.
- **Screen reader**: "Duration (weeks), spin button, 1", then the hint. Icon buttons read name
  and description from the hidden span; the visible copy is `aria-hidden`.
- **WCAG 2.2 AA**: 1.4.13 hoverable (hit-area bridge), dismissable (Escape), persistent; 1.4.10
  (kept inside 320 px, long text wraps); targets 28 / 32 px (2.5.8); tooltip contrast 17.6:1 /
  16.4:1; forced colours Canvas/CanvasText with border. The tooltip is never the only name.
- **States**: no new data states. **Copy**: none new. **Tokens**: none new.
- **Docs changed**: design-system.md *Number field*, new *Icon button tooltip*, change log;
  redesign.md §5.3 tooltip rule; visual-direction.md fields row; projects.md wireframe and
  "Starts with (create)" = 1; resource-pool.md member form and skill rows.

## 6. Tests

- `icon-button.spec.ts` (jsdom; Popover stub in `test-setup.ts`):
  - closed: `aria-describedby` targets a span in the button with the label text;
  - `mouseenter` / `focus` open it; the tooltip is **outside** the button, in an open popover
    (`data-popover-open`), text = label (+ shortcut), `aria-hidden="true"`;
  - button → tooltip keeps it open, tooltip → button keeps it, either → elsewhere closes it;
    `blur`, Escape and click close it.
- `tooltip-positions.spec.ts`: order of `TOOLTIP_POSITIONS` (below centred, start, end, then
  above), margin 8.
- `number-field.spec.ts`: DOM order decrease, input, increase; existing specs green; the
  `.tooltip`-in-button lookup moves to the hidden description.
- `plan-tree`, `project-header`, `overflow-menu` specs: drop `align-end` assertions;
  `overflow-menu`: opening the menu closes the trigger's tooltip.
- `project-form.component.spec.ts`: create "1" before and after rules arrive; − disabled at 1 before the rules arrive; edit with 12
  shows "12"; the empty-box spec clears the box first. `projects-page`, `project-frame-page`:
  clear, then type, where they assert the sent duration.
- **Layout audit** (`.claude/tools/preview-shots/`):
  - `audit-app.mjs`: actions gain `hover: true` (pointer over `{ role, name }`, then settle).
  - `audit-checks.mjs`: pure **C12 Overlay fully visible**: each visible `.tooltip` lies inside
    the viewport, and `elementFromPoint` 1 px inside each corner hits the tooltip, so a clip or
    cover fails. Runs at every width, 320 px included; unit tests for pass, off-screen, covered.
  - `audit-fixtures.mjs`: `/projects#duration-tooltip` (Create project, hover "Increase duration
    (weeks)"), `/resource-pool#member-form-tooltip` (Add team member, hover its close button),
    `/projects#row-action-tooltip` (hover the last project row action); fixture tests.
  - Run `--routes projects,resource-pool,skills` plus the three fixtures: PASS.

## 7. Work breakdown

1. [developer · build-ui-component] `icon-button`: overlay tooltip, positions file, show/hide
   rules, SCSS, remove `tooltipAlign`; specs (AC4, AC5, AC6).
2. [developer · build-ui-component] Remove `tooltipAlign` from the 12 usages; fix the three
   specs (AC6).
3. [developer · build-ui-component] `number-field`: order, SCSS, comment, spec (AC1, AC2).
4. [developer · add-angular-feature] `project-form` default and page specs (AC3).
5. [devex-engineer · build-hook] Audit `hover` action, C12, fixtures, tool tests; parallel with
   1-4 (AC7).
6. [developer · write-frontend-tests] lint, `test:ci`, build, layout audit after 5; report under
   `Checks:` (AC7).

## 8. Risks and open questions

- **Q1 (user, decided)**: the create default stays the constant `DEFAULT_DURATION_WEEKS = 1`.
- **Q2 (user, decided)**: before the rules arrive, 1 is the lower bound: − is disabled at 1.
- Risk: the overflow menu list is still `position: absolute` and can be clipped in a scrolling
  dialog (ADR 0045 "Later"); out of scope.
- Risk: a disabled button (− at the minimum) may get no pointer events in some browsers, so no
  tooltip; unchanged from today, the hint states the limits.
- Risk: `chars` 2 fields become about 90 px; the skill row grid fits 98 px.
- Risk: page specs that sent an empty create duration now send 1; step 4.

## 9. ADRs written

None. ADR 0045 already set the top-layer overlay for floating UI (CDK `cdkConnectedOverlay`,
`usePopover: 'inline'`, CDK only in `shared/ui/`); tooltips reuse it with no new package or
dependency. The design-system change log records it.
