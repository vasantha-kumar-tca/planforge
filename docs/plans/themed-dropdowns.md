# Plan: Themed dropdowns and a searchable skill combobox

- **Status**: Approved, implemented (2026-12-08). Frontend only; no API change.
- **ADR**: [0045](../adr/0045-themed-dropdowns-on-angular-aria-and-cdk-overlay.md) (Proposed).
  Package evaluation: [angular-aria-and-cdk.md](../dependencies/angular-aria-and-cdk.md).
  Patterns: [design-system.md, Form field and Option list](../ux/design-system.md#option-list-select-and-combobox).

## 1. Goal

Every dropdown looks like ReqMapper, opened list included, in light, dark and forced colours.
The "Main skill name" field of the alias group dialog becomes a searchable combobox: typing
filters the pool's skills, the user picks one or keeps the new name typed (user decision: pick
or type). Validation and the error summary behave as today.

Acceptance criteria:

- **AC1** No native `<select>` or `<datalist>` remains; every dropdown uses `rm-select-field` and
  opens a themed *Option list*.
- **AC2** The main skill name is an `rm-combobox-field` offering the pool's skill names and
  aliases; picking fills the field, free text is kept and saved.
- **AC3** API field errors, `aria-invalid`, the error summary and its "focus the field" link work
  as today for both controls.
- **AC4** Keyboard and screen readers follow ARIA 1.2 (§5.3); focus uses `--shadow-focus-field`.
- **AC5** Lists inside dialogs are never clipped, flip above when needed, work at 320 px wide.
- **AC6** Call sites keep their bindings (`[(value)]`, `[value]`/`(valueChange)`, `options`,
  `placeholder`, `errors`, `focus()`).

## 2. Design

Backend (Domain, Contracts, Application, Infrastructure, Api, Agents): no change.

`src/web`:

- `@angular/aria` + `@angular/cdk` (ADR 0045): `ngCombobox`/`ngListbox`/`ngOption` give roles,
  keys and `aria-activedescendant`; `cdkConnectedOverlay` (`usePopover: 'inline'`) puts the list
  in the top layer, so a dialog body cannot clip it; it flips and follows scroll. Only
  `shared/ui/` imports them.
- `shared/ui/select-field/` **rebuilt**: select-only combobox (`div role="combobox"`) + listbox.
  Same public API.
- `shared/ui/combobox-field/` **new** `rm-combobox-field`: editable combobox, filters
  `suggestions`, keeps free text.
- `shared/ui/option-list/option-list-positions.ts` **new**: the two `ConnectedPosition`s
  (below-start, then above-start, `--space-1` gap) shared by both fields.
- `src/styles/_option-list.scss` **new**: mixins `option-list-panel` and `option` (one look).
- `shared/ui/field-shell/`: label gets `id = labelIdOf(fieldId)` (new exported helper); new input
  `labelFor = input(true)`; when false the label has no `for` (a `div` is not labelable) and emits
  new output `labelClicked`, which the select uses to focus its trigger.
- `shared/ui/text-field/`: remove `listId` (its only users move to the combobox).
- `shared/ui/testing/option-list.testing.ts` **new**: spec helpers `openOptionList(field)`,
  `optionLabels(field)`, `chooseOption(field, label)`; every call-site spec uses them.
- `styles.scss`: token `--size-option-list-max-height`; `[role='combobox']` joins
  `$text-field-selector`. `angular.json`: add `@angular/cdk/overlay-prebuilt.css` to `styles`.
- `features/resource-pool`: `alias-group-form` swaps `rm-text-field` + `<datalist>` for
  `rm-combobox-field` (main name; alias rows per D1). `skills-page` `poolSkillNames` drops exact
  duplicates, keeping first order (options are tracked by value).

Pattern: each `rm-` field is a facade over the headless directives; a library swap touches two
components. Filtering is display logic: case-insensitive, starts-with matches first, then
contains, each in input order.

### Call-site inventory (grep of `<select`, `rm-select-field`, `datalist`, `listId`)

| # | Template | Field(s) | Change |
|---|---|---|---|
| 1 | `projects/.../plan-filter-bar` (row; narrow: "Filters" dialog) | Assignee, Layer, Status | none |
| 2 | `projects/.../plan-versions-dialog` | Compare version, with version (`[(value)]`) | none |
| 3 | `resource-pool/.../skill-rows-editor` (team member dialog) | Proficiency per row | none |
| 4 | `resource-pool/.../alias-group-form` | Main skill name (text field + `<datalist>`) | to `rm-combobox-field` |
| 5 | same | Alias rows "Skill name" (same `<datalist>`) | to `rm-combobox-field` (D1) |
| - | `shared/ui/select-field/select-field.html` | the only raw `<select>` | replaced |

Other `autocomplete="off"` text fields have no suggestions and stay text fields.

## 3. Contracts

No endpoint or DTO change. Values shown:

- Select fields show `SelectOption.label` built by today's call sites (assignees and layers from
  the plan response, status labels, version labels, proficiency levels from the pool response).
- The combobox shows `PoolSkill.name` and `PoolSkill.aliases` from `GET /api/resource-pool/skills`
  (`PoolSkillsResponse`), already in `SkillAliasStore.skills()`.

```ts
// rm-select-field: unchanged public API
export interface SelectOption { readonly value: string; readonly label: string; }
fieldId = input.required<string>(); label = input.required<string>();
hint = input<string | null>(null); errors = input<readonly string[]>([]);
options = input.required<readonly SelectOption[]>(); placeholder = input<string | null>(null);
value = model('');            // emits only when the user commits a different option
focus(): void;                // focuses the trigger

// rm-combobox-field: new
fieldId, label, hint, errors   // as above
suggestions = input<readonly string[]>([]);   // unique values
value = model('');             // free text; emits on every keystroke and on pick
spellcheck = input(true);
noMatchText = input('No matches. What you typed is kept.');
focus(): void;                 // focuses the input

// field-shell additions
export function labelIdOf(fieldId: string): string;   // `${fieldId}-label`
labelFor = input(true); labelClicked = output<void>();
```

Behaviour change: the select emits `valueChange` only for a different value (as native `change`).

## 4. Flow

Main: user types "rea" in Main skill name → `value` "rea" → `editCanonicalName` (clears a stale
error as today) → list shows React, React Native → ArrowDown, Enter → `value` "React" → list
closes → Create group → `submitted` `{ canonicalName: "React", aliases }` → store → API.

Failure: the API returns 400 with `errors.canonicalName` → `nameErrors()` → combobox
`aria-invalid="true"`, error above the input via `field-shell` → summary focused → its link calls
`focus()` on the combobox input.

## 5. UX

### 5.1 Wireframes

```
Main skill name                         Assignee
Pick a pool skill or type a new name.   +------------------------+
+------------------------------+--+    | Priya Shah           v | <- focused: ring border + glow
| rea|                         |v |    +------------------------+
+------------------------------+--+    +------------------------+
+---------------------------------+    | All people             |
| React                 <active>  |    | Priya Shah           ✓ | <- selected: fill, 600, check
| React Native                    |    | Rahul Mehta  <active>  | <- inset ring + hover fill
+---------------------------------+    +------------------------+
(no match: one muted line "No pool skill matches. Your name is kept.")
```

Flip: a list without room below (last skill row in the team member dialog) opens above.
Narrow (< 600 px): dialogs are full screen; the list is as wide as the field (at most viewport
minus 32 px), options 44 px tall, max height shrinks to the room left.

### 5.2 States

| Control | Empty | Loading | Error | Populated |
|---|---|---|---|---|
| Select | no options, no placeholder: muted "Nothing to choose" | n/a (parent loads first) | field-shell errors | options, check on selected |
| Combobox | no `suggestions` (pool not loaded or empty): plain text field, no chevron | as empty | as select | matches or no-match line |

### 5.3 Keyboard (focus never leaves the control; `aria-activedescendant` marks the active option)

Select (APG select-only combobox):

| Key | Closed | Open |
|---|---|---|
| Down, Up, Enter, Space, Alt+Down | open, active = selected (or first) | Down/Up move one, no wrap; Enter, Space choose and close |
| Home / End | open on first / last | first / last |
| Printable characters | open and jump to the first match (type-ahead, 500 ms buffer) | type-ahead |
| Alt+Up | - | choose active, close |
| Escape | dialog behaviour as today | close, value unchanged; the event stops here so the dialog stays open |
| Tab, Shift+Tab | move on | close, value unchanged, move on |

Pointer: click trigger toggles; click option chooses; click outside closes unchanged; label
click focuses the trigger.

Combobox (APG editable combobox, list autocomplete, manual selection):

| Key | Behaviour |
|---|---|
| Typing | text is the value; list opens with matches (or the no-match line) |
| Down / Up | open if closed; move active down / up; the text is not changed until Enter |
| Enter | with an active option: fill it, close, no submit. Without: close and submit the form as today |
| Alt+Down / Alt+Up | open without moving / close |
| Escape | open: close, text kept, event stops (dialog stays). Closed: dialog behaviour as today. Never clears text |
| Home, End, Left, Right | caret in the text |
| Tab | close, keep typed text (does not take the active option) |

Chevron button: 24 × 24 px, `tabindex="-1"`, `aria-label="Show suggestions"`, opens the list
filtered by the current text. Click option: fill, close, focus stays in the input.

### 5.4 ARIA and WCAG 2.2 AA

- Select trigger: `role="combobox"`, `tabindex="0"`, `aria-labelledby` = label id,
  `aria-describedby` = hint, error ids, `aria-invalid`, `aria-expanded`, `aria-controls`,
  `aria-haspopup="listbox"`; its text is the chosen label. Listbox `aria-labelledby` = label id.
- Combobox: `<input role="combobox" aria-autocomplete="list" autocomplete="off">` with
  `<label for>`; a visually hidden `role="status"` in the component says "{n} suggestions" or
  `noMatchText` when the list opens or the count changes.
- Options: `role="option"`, `aria-selected`; selection shown by check icon and weight (1.4.1).
- Focus: border `--color-focus-ring` + `--shadow-focus-field` stay while open (2.4.7); active
  option has a 2 px inset ring 5.4:1 / 9.5:1 (1.4.11); forced colours rows in design system.
- Targets 40/44 px, chevron 24 px (2.5.8); nothing hover-only; text wraps (1.4.10, 1.4.12).

### 5.5 Copy

Alias dialog hint (main name): "Pick a pool skill or type a new name. The skills list and
planning show this name." `noMatchText`: "No pool skill matches. Your name is kept." Alias rows:
"No pool skill matches. The name is kept." Select empty line: "Nothing to choose".

## 6. Tests (Vitest DOM specs; layout audit per ADR 0036)

- `field-shell.spec`: label id; `labelFor=false` drops `for` and emits `labelClicked`.
- `select-field.spec`: name from the label; placeholder or selected label shown; every key in
  §5.3; Enter/Space emit once, none for the same value; Escape closes unchanged and a host
  `rm-dialog` emits no `cancelRequested`; Tab closes unchanged; `aria-expanded`, `-controls`,
  `-activedescendant`, `aria-selected` + check icon; errors set `aria-invalid`/`-describedby`;
  `focus()` and label click; `[(value)]` round trip; options changing while open; empty state.
- `combobox-field.spec`: per-keystroke emit; filter order; no-match line and status text; every
  key in §5.3, including Enter without an active option submitting the host form and a second
  Escape reaching the dialog; click option keeps focus; chevron; empty `suggestions` never opens;
  `aria-autocomplete="list"`; errors; `focus()`.
- Call sites, via `option-list.testing.ts`: `alias-group-form` (replaces the datalist test: pick
  submits the picked name, free text submits, error and summary link focus the field, editing
  clears the error), `skills-page` (store names, duplicates dropped), `plan-filter-bar` (each
  filter emits, row and narrow dialog), `plan-versions-dialog` (two-way, same-version error),
  `skill-rows-editor`, `team-member-form`, `resource-pool-page` (proficiency), `text-field` (drop
  `listId`).
- Layout audit: open every dropdown (alias dialog, team member dialog last row expecting a flip,
  filter bar row and narrow Filters dialog, versions dialog) at 1280 and 320 px, light and dark:
  list inside the viewport, option centre hit-tests to the option (not clipped), no serious or
  critical axe finding; one forced-colours screenshot.

## 7. Work breakdown (one developer brief; each step ships its tests)

1. [developer · build-ui-component] Install `@angular/aria` and `@angular/cdk` at the core minor
   (`npm install`); check the dependency note's condition 3 first and stop if they are preview.
   Add overlay CSS to `angular.json`, the token and selector to `styles.scss`, `_option-list.scss`,
   `option-list-positions.ts`, field-shell additions, `option-list.testing.ts`; a Popover API stub
   in the Vitest setup only if jsdom lacks it.
2. [developer · build-ui-component] Rebuild `rm-select-field` on the shared pieces; spec.
3. [developer · build-ui-component] Build `rm-combobox-field`; spec.
4. [developer · add-angular-feature] Alias dialog and skills page to the combobox (D1), remove the
   datalist and `TextField.listId`; update the call-site specs listed in §6.
5. [developer · write-frontend-tests] Extend the layout audit scenarios in §6; attach screenshots.
6. [developer · update-codebase-tour] Tour entry for the shared fields and the dependency note
   (ADR index row already added).

Size: M (1 new and 2 changed shared components, 1 feature change, ~10 specs).

## 8. Risks and open questions

- **D1 (user decision)**: the alias rows use the same skill datalist. Recommended: make them
  comboboxes too, so no browser suggestion popup remains in the dialog. If not, step 4 keeps
  `listId` and the datalist for alias rows, and AC1 excepts them.
- Angular Aria maturity: step 1 checks it; a missing key is added in the wrapper with a test.
- jsdom may lack the Popover API (stub); the layout audit is the real-browser check.
- A phone's on-screen keyboard shrinks the visual viewport, not the layout one; accepted for v1.
- Escape in a modal `<dialog>`: the field must `preventDefault` the keydown so the native
  `cancel` does not fire; tested.

## 9. ADRs written

- [0045. Themed dropdowns are built on Angular Aria and the CDK overlay](../adr/0045-themed-dropdowns-on-angular-aria-and-cdk-overlay.md) (Proposed)
