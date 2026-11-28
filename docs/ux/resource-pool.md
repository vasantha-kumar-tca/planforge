# UX spec: Resource pool

- **Status**: Approved (Gate 1, 2026-11-27)
- **Plan**: Day 1 Foundation (team members, ownership seam, LLM endpoints); contract in
  [the plan's §3](../plans/day1-foundation.md#3-contracts), decisions D10–D12 in §1
- **Module**: Resource Pool Manager ([blueprint, core module 1](../product/blueprint.md#core-modules), FR-1)
- **Design system**: [design-system.md](design-system.md)

Out of scope for this screen: the LLM endpoint status (API and logs only on Day 1), skill
aliases (Day 2) and projects.

**Decisions settled at gate 1 (2026-11-27)**:

- **A1 Duplicate member names are allowed** (user). The UI does not check for them; the API
  accepts them.
- **A2 Fractional weekly hours (37.5) are allowed** (user). The capacity field accepts decimals
  with a dot; 37.5 is saved and shown as returned.
- **Q1 The user role is the delivery manager** (user).
- **Q4 Cancel or Escape on a changed form closes it without asking** (user).
- **D10 The proficiency scale comes from the API** (`TeamMemberRulesResponse.minimumProficiency`
  / `maximumProficiency`); the UI holds no 1 or 5.
- **D11 Every `errors` key is camelCase in every segment** (`skills[1].proficiency`).
- **D12 Add appends, update replaces in place**; the next load shows the server's order.

**Decision after gate 1 (user, 2026-11-27)**:

- **D16 Weekly hours have at most two decimal places.** 37.5 and 37.25 save; 37.125 does not.
  The limit comes from the API (`TeamMemberRules.maximumWeeklyCapacityDecimalPlaces`, 2 today)
  and is shown in the hours hint. The UI does no precision check: the API returns
  `ResourcePool.WeeklyCapacityTooPrecise` under `errors.weeklyCapacityHours`, and a value that
  breaks the range rule too gets both messages, range first (§5.2). Hours are displayed without
  trailing zeros ("Hours display" in §5.1).

## 1. Users and jobs

- **User role**: the *delivery manager*, who keeps the team's members, skills and capacity up
  to date (settled, Q1). In demos, the delivery manager or a delivery lead presents ReqMapper.
- **Jobs to be done**:
  - "When I open ReqMapper for the first time, I want to see a realistic sample team, so I can
    demo planning without typing a team in." (AC 1)
  - "When someone joins the team, I want to add them with their skills and weekly hours, so
    planning can assign work to them." (AC 2)
  - "When a person's skills or hours change, I want to edit them, so plans use current
    capacity." (AC 3)
  - "When I enter something the pool cannot accept, I want to be told exactly which field is
    wrong and why, so I can fix it without guessing." (AC 4, 5, 6)
  - "When someone leaves the team, I want to remove them after confirming, so they are not
    planned by mistake." (AC 7)

## 2. Journey

```mermaid
flowchart LR
    Entry["Entry: app start (/ redirects) or nav link 'Resource pool'"] --> Load["Resource pool: loading"]
    Load -- "members + member rules loaded" --> HasMembers{{"Any members?"}}
    Load -- "request failed" --> LoadError["Error state: 'Could not load the resource pool'"]
    LoadError -- "Try again" --> Load
    HasMembers -- yes --> List["Resource pool: member list"]
    HasMembers -- no --> Empty["Resource pool: empty state"]

    List -- "Add team member" --> Form["Dialog: Add team member"]
    Empty -- "Add team member" --> Form
    List -- "Edit (row)" --> EditForm["Dialog: Edit member"]

    Form -- Save --> Saving{{"API accepts?"}}
    EditForm -- Save --> Saving
    Saving -- "201 / 200" --> Saved["List with the member + status 'Added / Saved'"]
    Saving -- "400 validation" --> FormErrors["Same dialog: error summary + field errors"]
    FormErrors -- "fix, Save" --> Saving
    Saving -- "404 (edit only)" --> Gone["Dialog: 'no longer exists', Close"]
    Gone -- Close --> Load
    Saving -- "network / 5xx" --> FormRetry["Same dialog: 'Could not save', changes kept"]
    FormRetry -- Save --> Saving
    Form -- "Cancel / Escape" --> List
    EditForm -- "Cancel / Escape" --> List
    Saved --> List

    List -- "Delete (row)" --> Confirm["Confirm dialog: 'Delete {name}?'"]
    Confirm -- Cancel --> List
    Confirm -- Delete --> Deleting{{"API accepts?"}}
    Deleting -- 204 --> Deleted["List without the member + status 'Deleted'"]
    Deleting -- "404" --> Load
    Deleting -- "network / 5xx" --> Confirm
    Deleted -- "members left" --> List
    Deleted -- "none left" --> Empty
```

This flow passes no workflow checkpoint and runs no agent step: every action is one short
request.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Resource pool | `/resource-pool` (lazy `features/resource-pool/resource-pool.routes.ts`; `''` redirects here) | `features/resource-pool/pages/resource-pool-page/` | list, add, edit and delete team members |

The add/edit form and the delete confirmation are **dialogs on this page, not routes** (reason
in §5.2). Document title: "Resource pool · ReqMapper".

## 4. Errors and recovery

Field messages from a `400` ValidationProblem are shown **exactly as the API sends them**; the
table gives the API text from plan §3.3 for reference. Messages in quotes without "API" are UI
copy.

| Situation (API status / case) | What the user sees | What they can do |
|---|---|---|
| `GET members` or `GET member-rules` fails (network, 5xx) | Error state: "Could not load the resource pool" + "The ReqMapper API did not respond. Check that it is running, then try again." | **Try again** reloads both. |
| `400` `errors.name` (API: "Enter a name." / "The name can have at most 100 characters.") | Message under **Name**; item in the error summary | Fix the name, Save. |
| `400` `errors.weeklyCapacityHours` (API: "Weekly capacity must be more than 0 and at most 60 hours.") (AC 4) | Message under **Weekly capacity (hours)**; summary item | Fix the hours, Save. Nothing was saved. |
| `400` `errors.weeklyCapacityHours` (API: "Weekly capacity can have at most 2 decimal places.", the number from the domain's limit) (D16) | Message under **Weekly capacity (hours)**; summary item | Round the hours (37.125 → 37.13 or 37.12), Save. Nothing was saved. |
| `400` `errors.weeklyCapacityHours` with both messages (a value such as 60.125, too large and too precise) (D16) | Both messages under **Weekly capacity (hours)**, each on its own line, in the API's order (range first); two summary items in the same order | Fix the hours, Save. |
| `400` `errors.skills` (API: "Add at least one skill." / "A member can have at most 30 skills.") (AC 5) | Message under the **Skills** legend, above the rows; summary item | Add or remove skill rows, Save. |
| `400` `errors["skills[i].name"]` (API: "Enter a skill name." / "A skill name can have at most 60 characters." / "' c# ' is the same skill as 'C#'.") (AC 5, 6) | Message under **Name** in skill row *i + 1*; summary item "Skill {i + 1}: {message}" | Fix or remove that row, Save. |
| `400` `errors["skills[i].proficiency"]` (API: "Proficiency must be from {min} to {max}.", with the domain's scale ends) (AC 5) | Message under **Proficiency** in skill row *i + 1*; summary item "Skill {i + 1}: {message}" | Choose a proficiency, Save. |
| `400` with an `errors` key the UI does not know | Summary item with the message as plain text (no link) | Read it, fix, Save. |
| `400` from the framework without `errors` (malformed JSON; not produced by `ToProblem()`, D11; if it has `errors` with keys such as `$.skills[0].proficiency`, the row above applies: summary only) | Summary heading + item "The request could not be read. Try Save again; if it keeps failing, reload the page." | Save again or reload. |
| `PUT` returns `404` (member deleted meanwhile) | In the dialog, instead of the form: "This team member no longer exists, so your changes were not saved." and one button **Close** | Close: the dialog closes and the pool reloads. |
| `POST` / `PUT` network failure or 5xx | Summary heading + item "Could not save the team member. Your changes are still here; try Save again. If it keeps failing, check that the ReqMapper API is running." | Save again, or Cancel. |
| `DELETE` returns `404` (already gone) | Confirm dialog closes; pool reloads; status "{name} was already removed from the resource pool." | Nothing needed. |
| `DELETE` network failure or 5xx | In the confirm dialog: "Could not delete {name}. Try again." | Delete again, or Cancel. |
| Input the API never sees (UI shape checks, §5.2) | Message under the field; summary item; no request is sent | Fix, Save. |

No ProblemDetails `title`, `detail`, status code or member ID is shown on screen (the API's
404 detail contains the ID).

## 5. Screens

### 5.1 Resource pool (`/resource-pool`, `pages/resource-pool-page/`)

**Wide (≥ 1024 px), populated**

```
+------------------------------------------------------------------------------+
| [Skip to main content]                                                        |
| ReqMapper        Nav: [Resource pool]                                         |
+------------------------------------------------------------------------------+
| h1 Resource pool                                         [Add team member]   |
| 9 team members                                                                |
| The people, skills and weekly hours that planning assigns work to.           |
| Skill chips show proficiency: {min} is the lowest, {max} the highest.        |
|                                                                               |
| (status region: "Added Mei Lin to the resource pool."  - only after an action)|
|                                                                               |
| +--------------------------------------------------------------------------+ |
| | h2 Aisha Khan      40 h per week   [React 4][TypeScript 4][Node.js 4]    | |
| |                                    [MongoDB 3][Angular 2]   [Edit][Delete]| |
| +--------------------------------------------------------------------------+ |
| | h2 Daniel Okafor   40 h per week   [Java 5][Spring Boot 4] ...  [Edit][Delete]|
| +--------------------------------------------------------------------------+ |
| | ... one row per member, in the order the API returns ...                 | |
| +--------------------------------------------------------------------------+ |
+------------------------------------------------------------------------------+
```

**Narrow (< 600 px), populated**

```
+------------------------------+
| ReqMapper   [Resource pool]  |
+------------------------------+
| h1 Resource pool             |
| 9 team members               |
| The people, skills and ...   |
| Skill chips show ...         |
| [      Add team member     ] |
| (status region)              |
| +--------------------------+ |
| | h2 Aisha Khan            | |
| | 40 h per week            | |
| | [React 4][TypeScript 4]  | |
| | [Node.js 4][MongoDB 3]   | |
| | [Angular 2]              | |
| | [  Edit  ] [  Delete  ]  | |
| +--------------------------+ |
| +--------------------------+ |
| | h2 Daniel Okafor ...     | |
+------------------------------+
```

**Regions** (reading order):

1. **App shell** (design system "App shell"): skip link, product name, nav with "Resource
   pool" as the current page.
2. **Page header**: `h1` "Resource pool" (`tabindex="-1"`, focus target after a reload); the
   member count; two intro lines (purpose, proficiency scale); the **Add team member** primary
   button. The count, intro and button are shown only in the populated state (the empty state
   has its own button; loading and error show none).
3. **Status region**: the page's persistent `role="status"` live region (design system "Status
   message"). It always exists; it holds the loading label or a success message, or is empty.
4. **Content**: one of loading, error, empty or the member list.
5. **Dialogs**: the add/edit dialog (§5.2) and the delete confirm dialog (§5.3), rendered by the
   page, closed by default.

**What each value is** (every value comes from the contract):

| On screen | Source |
|---|---|
| Member name (row heading, dialog titles, messages) | `TeamMember.name` |
| "40 h per week" | `TeamMember.weeklyCapacityHours`, formatted by the hours display rule below, followed by " h per week" |
| Skill chips, in entry order | `TeamMember.skills[]`: `MemberSkill.name` and `MemberSkill.proficiency` |
| "9 team members" | the number of members in the list the API returned (store `computed`, a list length; "1 team member" for one) |
| Row order | the order of `GET /api/resource-pool/members` (the API orders by name, case-insensitive, then ID). A member added in this session is appended at the end and an edited member stays in place (D12); the next load shows the server's order. |
| Capacity pre-fill, maximum and decimals limit (form) | `TeamMemberRules.defaultWeeklyCapacityHours`, `TeamMemberRules.maximumWeeklyCapacityHours`, `TeamMemberRules.maximumWeeklyCapacityDecimalPlaces` (D16) |
| Proficiency scale ends (intro line 2, form hint, select options) | `TeamMemberRules.minimumProficiency`, `TeamMemberRules.maximumProficiency` (D10) |

**Hours display** (a formatting rule, not a contract change; D16). The column is `numeric(5,2)`,
so the API may send `37.50` or `40.00`. Every hours value on screen (list row, form pre-fill,
hints) is shown in its shortest form: no trailing zeros after the decimal point, and no decimal
point when nothing follows it. A dot is the decimal separator; no thousands separator; no
rounding, so the value is the one the API stored.

| API sends | Shown in the list | Pre-filled in the form | In a hint |
|---|---|---|---|
| `40.00` / `40` | 40 h per week | 40 | 40 hours |
| `37.50` | 37.5 h per week | 37.5 | 37.5 hours |
| `37.25` | 37.25 h per week | 37.25 | 37.25 hours |

The value parsed from JSON is a TypeScript `number` (37.5); format it with one shared hours
formatter in `features/resource-pool/` (e.g. a pure function or pipe), not with a fixed number
of fraction digits (`toFixed(2)`, `DecimalPipe` with a minimum of 2 digits) and not with the
browser's locale (which could show "37,5"). The formatter changes only the text; the number sent
on Save is the number the user typed.

**Components**

| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `resource-pool-page` | page (smart), `pages/resource-pool-page/` | store: members (`TeamMember[]`), member count, member rules (`TeamMemberRules`), load status (`loading / loaded / failed`), save status and field errors (`ValidationProblem.errors`), form error, delete status and error, status message | none (no navigation); calls store methods `loadPool()`, `addMember(AddTeamMemberRequest)`, `updateMember(id, UpdateTeamMemberRequest)`, `deleteMember(id)`, `clearSaveErrors()` |
| `team-member-list` | presentational, `features/resource-pool/components/team-member-list/` | members (`TeamMember[]`) | `editRequested` (member `id`), `deleteRequested` (member `id`); exposes `focusAction(memberId, 'edit' \| 'delete')` so the page can return focus |
| `team-member-form` | presentational, `features/resource-pool/components/team-member-form/` | mode (`add \| edit`), member (`TeamMember \| null`, the values to start from in edit mode), member rules (`TeamMemberRules`), field errors (`Record<string, string[]>`, the API's `errors`), form error (`string \| null`), saving (boolean) | `submitted` (`AddTeamMemberRequest` in add mode, `UpdateTeamMemberRequest` in edit mode), `cancelled`, `fieldEdited` (the error key whose field changed, e.g. `skills[1].name`, so the page can clear that error) |
| `skill-rows-editor` | presentational, `features/resource-pool/components/skill-rows-editor/` | rows (two-way `model()`, each `{ name: string; proficiency: number \| null }`), proficiency range (`TeamMemberRules.minimumProficiency`, `maximumProficiency`, for the options), group errors (`errors.skills`), row errors (`errors["skills[i].name"]`, `errors["skills[i].proficiency"]`), local shape errors per row | `rowsChange` (via `model()`), `rowRemoved` (index), `rowAdded` |
| `rm-skill-chip` | presentational, `shared/ui/skill-chip/` | name (`MemberSkill.name`), proficiency (`MemberSkill.proficiency`) | none |
| `rm-dialog`, `rm-confirm-dialog`, `rm-error-summary`, `rm-text-field`, `rm-number-field`, `rm-select-field`, `rmButton`, `rm-status-message`, `rm-empty-state`, `rm-loading-state`, `rm-error-state` | presentational, `shared/ui/` | see the design system | see the design system |

The page owns which dialog is open and which element gets focus afterwards. The form owns only
its draft values while it is open. No component checks ranges, lengths or duplicates: the API
does (plan D2).

**States**

| State | When | What is shown |
|---|---|---|
| Loading | `GET members` and `GET member-rules` in flight (both are loaded together; the screen needs both) | Page header with `h1` only; loading state "Loading the resource pool…" in the status region |
| Error | either load request failed | Page header with `h1` only; error state: heading "Could not load the resource pool", message "The ReqMapper API did not respond. Check that it is running, then try again.", button "Try again" |
| Empty | loaded, zero members (e.g. the user deleted everyone; the samples are not added again) | Page header with `h1` only; empty state: heading "No team members yet", message "Add the people you plan with, with their skills and weekly hours.", primary button "Add team member" |
| Populated | loaded, one or more members (first start: the 9 sample members, AC 1) | The wireframe above |
| Populated + status | after a successful add, edit or delete | As populated, with the success message in the status region (copy below) |

**Interactions**

| Action | Visible result | Output / store method |
|---|---|---|
| Page opens | loading state, then populated, empty or error | `loadPool()` |
| Try again (error state) | loading state, then the result; focus moves to the `h1` when it settles | `loadPool()` |
| Add team member (header or empty state) | add dialog opens (§5.2); status message cleared | page opens the dialog; `clearSaveErrors()` |
| Edit (row) | edit dialog opens with that member's values; status message cleared | `editRequested(id)`; `clearSaveErrors()` |
| Delete (row) | confirm dialog opens (§5.3); status message cleared | `deleteRequested(id)` |
| Save succeeds (add) | dialog closes; the member appears at the end of the list; count updates; status "Added {name} to the resource pool." | `addMember(...)` → `201` |
| Save succeeds (edit) | dialog closes; the row shows the new values; status "Saved changes to {name}." | `updateMember(...)` → `200` |
| Delete succeeds | confirm closes; the row is gone; count updates; status "Deleted {name}."; empty state if none are left | `deleteMember(id)` → `204` |
| Delete gets `404` | confirm closes; the pool reloads; status "{name} was already removed from the resource pool." | `deleteMember(id)` → `404` → `loadPool()` |

`{name}` in the add and edit messages is the `name` of the API response; in the delete messages,
the name of the member as it was listed.

**Keyboard and focus**

- **Tab order**: skip link → nav "Resource pool" → Add team member → for each member, in list
  order: Edit, Delete. In the empty state: … → nav → Add team member (in the empty state). In the
  error state: … → nav → Try again.
- **Keys**: Enter or Space activate buttons. There are no custom keyboard shortcuts.
- **Focus after the add dialog closes** (saved or cancelled): the Add team member button that
  opened it (header or empty state; after the first add from the empty state, the empty state is
  gone, so focus goes to the header Add team member button).
- **Focus after the edit dialog closes** (saved or cancelled): that row's Edit button (found by
  member `id`, so it survives a name change).
- **Focus after the edit `404` Close**: the `h1`, once the pool has reloaded.
- **Focus after delete**: Cancel → that row's Delete button. Deleted → the Edit button of the
  row now in the same position (the next member); if it was the last row, the previous row's
  Edit button; if no members are left, the empty state's Add team member button. `404` → the
  `h1` after the reload.
- **Announced** (polite, through the status region): the loading label, every success message.
  The load error is announced by the error state's `role="alert"`.

**Responsive**

- **Wide (≥ 1024 px)**: content column centred, at most `--size-content-max`, padding
  `--space-6`. Header: `h1`, count and intro on the left, Add team member right-aligned on the
  `h1` line. Each member is one grid row: name (`minmax(12rem, 1fr)`), hours (`8rem`), skills
  (`3fr`, chips wrap), actions (`auto`, Edit and Delete side by side, compact buttons). Rows
  separated by `--color-border` dividers on a `--color-surface` panel.
- **Medium (600–1023 px)**: same header. Each member uses two grid lines: name, hours and actions
  on the first; the chip list spans the full width on the second.
- **Narrow (< 600 px)**: padding `--space-4`. Header stacks; Add team member is full width under
  the intro. Each member is a card (`--radius-md`, `--shadow-raised`, gap `--space-3`): name,
  hours, chips, then Edit and Delete sharing one row at equal width. Nothing scrolls sideways at
  320 px.

**Copy**

| Element | Text |
|---|---|
| Document title | Resource pool · ReqMapper |
| Nav link | Resource pool |
| Page heading | Resource pool |
| Count | {n} team members · 1 team member |
| Intro, line 1 | The people, skills and weekly hours that planning assigns work to. |
| Intro, line 2 | Skill chips show proficiency: {minimumProficiency} is the lowest, {maximumProficiency} the highest. |
| Primary button | Add team member |
| Row hours | {weeklyCapacityHours} h per week (hours display rule: "37.5 h per week", "40 h per week") |
| Row chip list label (visually hidden) | Skills |
| Chip accessible text | {skill}, proficiency {n} |
| Row buttons | Edit · Delete (accessible names "Edit {name}", "Delete {name}") |
| Loading | Loading the resource pool… |
| Load error heading | Could not load the resource pool |
| Load error message | The ReqMapper API did not respond. Check that it is running, then try again. |
| Load error button | Try again |
| Empty heading | No team members yet |
| Empty message | Add the people you plan with, with their skills and weekly hours. |
| Empty button | Add team member |
| Status after add | Added {name} to the resource pool. |
| Status after edit | Saved changes to {name}. |
| Status after delete | Deleted {name}. |
| Status after delete `404` | {name} was already removed from the resource pool. |

With two members of the same name (allowed, A1) their Edit and Delete buttons have the same
accessible names; each sits under its own heading and chips, so they are still told apart.

### 5.2 Add or edit team member (dialog on `/resource-pool`, opened by `resource-pool-page`)

**Why a dialog and not a page**: the form is short (name, hours, a few skill rows); a dialog
keeps the list in view, so in a demo the new or changed row is visible the moment the dialog
closes; focus can return exactly to the button that opened it; and edit needs no extra request
because the list already holds every field of the member (`GET members/{id}` is not used). The
cost, losing an unsaved draft on reload, is acceptable for a form this size. On narrow screens
the dialog is full screen, so space is not a reason for a page.

**Wide and medium**

```
+------------------------------------------------------------+
| h2 Add team member            (edit: "Edit {name}")        |
+------------------------------------------------------------+  <- body scrolls
| All fields are required.                                   |
|                                                            |
| +-- error summary (only after a failed Save) ------------+ |
| | (!) The team member was not saved                      | |
| |   - Weekly capacity must be more than 0 and at most    | |
| |     60 hours.                                          | |
| |   - Skill 2: ' c# ' is the same skill as 'C#'.         | |
| +--------------------------------------------------------+ |
|                                                            |
| Name                                                       |
| [______________________________________]                   |
|                                                            |
| Weekly capacity (hours)                                    |
| New members start at 40 hours. Up to 60 hours, with at     |
| most 2 decimal places, for example 37.5.                   |
| [ 40      ]                                                |
|                                                            |
| Skills (fieldset legend)                                   |
| Proficiency: {min} is the lowest, {max} the highest.       |
| (group error, e.g. "Add at least one skill.")              |
|  Skill 1 (row legend)                                      |
|  Name                          Proficiency                 |
|  [ C#                    ]     [ 4      v ]     [Remove]   |
|  Skill 2                                                   |
|  Name                          Proficiency                 |
|  Error: ' c# ' is the same...                              |
|  [  c#                   ]     [ 3      v ]     [Remove]   |
|  [Add skill]                                               |
+------------------------------------------------------------+
|                                     [Cancel]  [  Save  ]   |
+------------------------------------------------------------+
```

**Hours field with two API messages** (D16: 60.125 entered, maximum 60, 2 decimals)

```
| Weekly capacity (hours)                                    |
| Up to 60 hours, with at most 2 decimal places, for         |
| example 37.5.                                              |
| Error: Weekly capacity must be more than 0 and at most     |
|        60 hours.                                           |
| Error: Weekly capacity can have at most 2 decimal places.  |
| [ 60.125  ]   (invalid border)                             |
```

The error summary lists the same two messages as two items, in the same order, each moving focus
to the hours field.

**Narrow (< 600 px)**: full screen. Header and footer stay put; the body scrolls. Each skill row
stacks: Name full width; then Proficiency and Remove on one line. Cancel and Save share the
footer at equal width, Cancel first.

**Regions** (reading order): header (title); body: the "All fields are required." line, error
summary (when present), Name, Weekly capacity, Skills fieldset with its rows and Add skill;
footer: Cancel, Save.

**Fields**

| Field | Control | Starts with (add) | Starts with (edit) | Sent as |
|---|---|---|---|---|
| Name | text field, `autocomplete="off"`, `spellcheck="false"`, no `maxlength` (the API states the limit) | empty | `TeamMember.name` | `name`, as typed (the API trims) |
| Weekly capacity (hours) | number field (`<input type="text" inputmode="decimal">`, accepts decimals such as 37.5, A2; no `step`, see below) | `TeamMemberRules.defaultWeeklyCapacityHours`, hours display rule | `TeamMember.weeklyCapacityHours`, hours display rule ("37.5", "40") | `weeklyCapacityHours`, the typed number, unrounded (always sent, also in add mode) |
| Skill row *n*: Name | text field, `autocomplete="off"` | one empty row | `TeamMember.skills[n-1].name`, rows in entry order | `skills[n-1].name`, as typed (the API normalises) |
| Skill row *n*: Proficiency | select field: a first "Select" option, then one option per whole number from `TeamMemberRules.minimumProficiency` to `TeamMemberRules.maximumProficiency`, ascending (D10) | "Select" | `TeamMember.skills[n-1].proficiency` | `skills[n-1].proficiency` |

Every row is sent, including empty ones, so the API reports them ("Enter a skill name.") rather
than the UI dropping them silently. The proficiency options and the scale hint are built only
from the member-rules response; no template or TypeScript file holds a literal scale end.

**Decimal places (D16)**: the hours hint states the limit from
`TeamMemberRules.maximumWeeklyCapacityDecimalPlaces`; the UI holds no 2 and no 0.01. The UI does
not count decimals: 37.125 is sent, and the API's `WeeklyCapacityTooPrecise` message is shown
under the field. The field renders **no `step` attribute**: the design system's number field is
`type="text"` (no spinner, no wheel changes), where `step` is not a valid attribute and has no
effect, so a value derived for it would be dead code. If a later control does use `step`, it must
be `10^-maximumWeeklyCapacityDecimalPlaces` from the rules response, never a literal. With a limit
of 1 the hint says "1 decimal place" (singular); with 0 it says "whole hours only" and drops the
example.

**UI shape checks** (the only checks the UI makes; they stop the request because it cannot be
built, and they are not business rules):

| Field | Problem | Message |
|---|---|---|
| Weekly capacity | empty | Enter the weekly capacity in hours. |
| Weekly capacity | not a number (letters, two dots, a comma) | Enter the weekly capacity as a number, for example 37.5. |
| Skill row proficiency | still "Select" | Choose a proficiency. |

Everything else (empty name, capacity 0 or above the maximum, no skills, empty skill name,
duplicate skills, lengths, more than 30 skills) is sent and reported by the API (AC 4, 5, 6).

**Mapping API errors to fields** (keys from plan §3.4; the API's index *i* is the 0-based
position in the `skills` array that was sent, which is row *i + 1*):

| `errors` key | Shown under | Summary item |
|---|---|---|
| `name` | Name | {message} |
| `weeklyCapacityHours` | Weekly capacity (hours) | {message} |
| `skills` | Skills legend (group error) | {message} |
| `skills[i].name` | row *i + 1*, Name | Skill {i + 1}: {message} |
| `skills[i].proficiency` | row *i + 1*, Proficiency | Skill {i + 1}: {message} |
| anything else | nowhere else | {message}, plain text |

Several messages for one key are shown on separate lines under the field, in the order of the
API's array (for hours: range, then precision, D16), and each is its own summary item in that
order. The field keeps one error id; `aria-describedby` points at the hint and that one error
container, which holds every message. Summary items follow the form's order: Name, capacity,
skills group, then rows in order.

**Components**: see §5.1 (`team-member-form`, `skill-rows-editor`, `rm-dialog`,
`rm-error-summary`, the field components, `rmButton`).

**States**

| State | When | What is shown |
|---|---|---|
| Open, clean | dialog just opened | fields as in the table; no errors |
| Saving | request in flight | Save is busy ("Saving…", `aria-disabled`); fields stay editable but Save, Cancel and Escape are ignored until the answer |
| Invalid (UI shape checks) | Save pressed with a shape problem | error summary (heading "The team member was not saved") with the shape messages; messages under the fields; no request sent |
| Invalid (API `400`) | the API returned a ValidationProblem | error summary with every API message, mapped as above; messages under the fields; nothing was saved (AC 4, 5, 6) |
| Invalid, hours with two messages (D16) | `errors.weeklyCapacityHours` holds the range and the precision message | both messages under the hours field, range first, each with its own "Error:" prefix; two summary items in the same order (wireframe above) |
| Request failed | network failure, 5xx, or a `400` without `errors` | error summary with the one message from §4; the draft is kept |
| Member gone (edit, `404`) | the API returned `404` on `PUT` | the body is replaced by "This team member no longer exists, so your changes were not saved."; the footer has one primary button "Close" |
| Saved | `201` / `200` | dialog closes (see §5.1 for the result and focus) |

**Interactions**

| Action | Visible result | Output / store method |
|---|---|---|
| Type in a field that shows an error | that field's error disappears (its summary item stays until the next Save) | `fieldEdited(key)` → page clears that key |
| Add skill | a new empty row at the end; focus moves to its Name | `rowAdded` |
| Remove (row *n*) | the row disappears; rows after it are renumbered; **all** row errors from the API are cleared, because their indexes no longer match | `rowRemoved(n-1)` |
| Save (button or Enter in a text field; the form is a native `<form>`) | shape checks; if they pass, the request is sent | `submitted(request)` → `addMember` / `updateMember` |
| Cancel or Escape | dialog closes, the draft is discarded without a prompt (Q4) | `cancelled` |
| Close (member gone) | dialog closes, pool reloads | `cancelled` → `loadPool()` |

There is no client-side limit on the number of rows; the API reports more than 30.

**Keyboard and focus**

- **On open**: focus on Name (add and edit).
- **Tab order**: Name → Weekly capacity → for each row: Name, Proficiency, Remove → Add skill →
  Cancel → Save. If the error summary is shown, it comes first, then its items, then Name.
- **Keys**: Enter in any text field submits; arrow keys change the select (native); Escape
  cancels (ignored while saving).
- **After Add skill**: focus on the new row's Name.
- **After Remove row *n***: focus on the Name of the row that now has number *n*; if the last row
  was removed, the new last row's Name; if no rows are left, Add skill.
- **After a failed Save** (shape check, `400` or request failure): focus on the error summary,
  which is read out; its items move focus to their field.
- **Member gone**: focus on Close.
- **After close**: as in §5.1.

**Responsive**: see the two wireframes. Wide and medium: dialog `--size-dialog-md`; a skill row
is a grid `1fr 8rem auto` with `--space-3` gaps. Narrow: full screen, row stacks as described.

**Copy**

| Element | Text |
|---|---|
| Title (add) | Add team member |
| Title (edit) | Edit {name} (the name when the dialog opened) |
| Intro | All fields are required. |
| Name label | Name |
| Capacity label | Weekly capacity (hours) |
| Capacity hint (add) | New members start at {defaultWeeklyCapacityHours} hours. Up to {maximumWeeklyCapacityHours} hours, with at most {maximumWeeklyCapacityDecimalPlaces} decimal places, for example 37.5. |
| Capacity hint (edit) | Up to {maximumWeeklyCapacityHours} hours, with at most {maximumWeeklyCapacityDecimalPlaces} decimal places, for example 37.5. |
| Capacity hint variants | limit 1: "… with at most 1 decimal place, for example 37.5." · limit 0: "Up to {max} hours, whole hours only." (add mode keeps its first sentence) |
| Capacity API messages (shown verbatim, for reference) | Weekly capacity must be more than 0 and at most {max} hours. · Weekly capacity can have at most {decimals} decimal places. |
| Skills legend | Skills |
| Skills hint | Proficiency: {minimumProficiency} is the lowest, {maximumProficiency} the highest. |
| Row legend | Skill {n} |
| Row labels | Name · Proficiency |
| Proficiency placeholder option | Select |
| Remove button | Remove (accessible name "Remove skill {n}") |
| Add row button | Add skill |
| Buttons | Cancel · Save · busy: Saving… |
| Error summary heading | The team member was not saved |
| Error prefix (visually hidden, before each field error) | Error: |
| Shape messages | see "UI shape checks" |
| Request failed | Could not save the team member. Your changes are still here; try Save again. If it keeps failing, check that the ReqMapper API is running. |
| Malformed request | The request could not be read. Try Save again; if it keeps failing, reload the page. |
| Member gone | This team member no longer exists, so your changes were not saved. |
| Member gone button | Close |

### 5.3 Delete team member (confirm dialog on `/resource-pool`)

```
+------------------------------------------+
| h2 Delete Rahul Mehta?                   |
+------------------------------------------+
| Rahul Mehta will be removed from the     |
| resource pool. This cannot be undone.    |
|                                          |
| (error, only after a failure:            |
|  "Could not delete Rahul Mehta. Try      |
|   again.")                               |
+------------------------------------------+
|                    [Cancel]  [ Delete ]  |
+------------------------------------------+
```

Narrow: full screen, buttons at equal width.

**Components**: `rm-confirm-dialog` (shared), inputs from the page: heading, message, confirm
label "Delete", busy label "Deleting…", busy (delete in flight), error (delete error).
Outputs `confirmed` → `deleteMember(id)`, `cancelled` → close.

**States**

| State | When | What is shown |
|---|---|---|
| Open | Delete pressed on a row | the wireframe |
| Deleting | `DELETE` in flight | Delete busy ("Deleting…"); Cancel and Escape ignored |
| Failed | network failure or 5xx | the error line (`role="alert"`); both buttons active |
| Done | `204` or `404` | dialog closes (results and focus in §5.1) |

**Keyboard and focus**: on open, focus on **Cancel**. Tab: Cancel → Delete. Enter or Space
activates; Escape cancels. After a failure, focus stays on Delete. After close, see §5.1.

**Copy**

| Element | Text |
|---|---|
| Title | Delete {name}? |
| Message | {name} will be removed from the resource pool. This cannot be undone. |
| Buttons | Cancel · Delete · busy: Deleting… |
| Failure | Could not delete {name}. Try again. |

### 5.4 Accessibility notes (WCAG 2.2 AA)

- **Structure**: one `h1` per page; each member name is an `h2`; dialogs have `h2` titles.
  Landmarks: `header`, `nav aria-label="Main"`, `main`. The member list is a
  `<ul role="list">`; each chip list is a `<ul role="list">` labelled "Skills".
- **Labels**: every control has a visible `<label>`. Repeated labels in skill rows get context
  from the row's `<fieldset>` legend "Skill {n}" inside the "Skills" fieldset. Row buttons'
  accessible names start with their visible text (2.5.3).
- **Errors** (3.3.1, 3.3.3): each error is text next to its field, linked with
  `aria-describedby`, the field has `aria-invalid="true"`, and the summary lists all of them.
  The red border is never the only signal (1.4.1).
- **Contrast**: all pairs are from the design system's token table (text at least 6.3:1 here;
  borders of inputs 4.6:1).
- **Focus** (2.4.7, 2.4.11): the global `:focus-visible` ring on every control; dialog header and
  footer sit outside the scroll area, so no focused field is covered.
- **Target size** (2.5.8): standard buttons and inputs are 40 px high, row actions 32 px; the
  smallest target (Remove) is at least 32 × 32 px.
- **No hover-only content**: nothing appears on hover; chips are not interactive.
- **Status messages** (4.1.3): loading and success through the persistent `role="status"`
  region; load and delete failures through `role="alert"`; form failures by moving focus to the
  error summary.
- **Reflow and text spacing** (1.4.10, 1.4.12): the narrow layout works at 320 px; no fixed
  heights on text.
- **Motion**: honours `prefers-reduced-motion` (design system).
- **Language**: `<html lang="en">` is already set in `index.html`.

## 6. Acceptance checklist

Each item can be checked by reading templates, SCSS and TypeScript (`ux-review`) or by a
DOM-level test (test-engineer). Layout items are judged from code, not a rendered screen.

**Tokens and shared components**

- [ ] `styles.scss` declares every token in [design-system.md](design-system.md) with the
      listed value, the global `:focus-visible` rule, `.visually-hidden`, and the
      reduced-motion rule; no component SCSS contains a raw colour, and spacing uses
      `--space-*`.
- [ ] `shared/ui/` contains the components the design system lists for Day 1, each with inputs
      and outputs only (no injected services, no `HttpClient`).

**Resource pool page**

- [ ] Loading: "Loading the resource pool…" is rendered inside a `role="status"` element that
      exists before loading starts.
- [ ] Error: when either load request fails, the panel with `role="alert"`, heading "Could not
      load the resource pool", the message and "Try again" render; clicking Try again calls
      `loadPool()` again for both requests.
- [ ] Empty: with zero members, "No team members yet", the message and an "Add team member"
      button render; the header count and header button do not.
- [ ] Populated (AC 1): with the 9 seeded members, 9 list items render, each with an `h2` name,
      "{hours} h per week" from `weeklyCapacityHours`, and one chip per skill in entry order whose
      text includes ", proficiency {n}"; the count reads "9 team members".
- [ ] Every displayed value comes from `TeamMember`, `MemberSkill` or `TeamMemberRules` fields;
      no template or component computes hours, capacity limits or matches.
- [ ] The capacity hint shows `defaultWeeklyCapacityHours`, `maximumWeeklyCapacityHours` and
      `maximumWeeklyCapacityDecimalPlaces` from the member-rules response (D16); no TypeScript or
      template file under `features/resource-pool/` (outside specs) contains a literal default
      or maximum hours value, a literal decimal-places limit, or a literal step such as 0.01.
- [ ] Hours display (D16): a member with `weeklyCapacityHours` `40.00` shows "40 h per week" and
      one with `37.50` shows "37.5 h per week"; the edit dialog pre-fills "40" and "37.5". No
      hours value is formatted with a fixed number of fraction digits or the browser locale.
- [ ] Intro line 2 shows `minimumProficiency` and `maximumProficiency` from the member-rules
      response; no TypeScript or template file under `features/resource-pool/` (outside specs)
      contains a literal proficiency scale end.
- [ ] Two members with the same name (A1) render as two list items, each with its own `h2`,
      chips and Edit and Delete buttons.
- [ ] A member with `weeklyCapacityHours` 37.5 (A2) shows "37.5 h per week".
- [ ] Each row's Edit and Delete buttons have accessible names "Edit {name}" and "Delete {name}".
- [ ] Tab order on the page is skip link, nav, Add team member, then Edit and Delete per row.
- [ ] Layout: SCSS has the wide grid (name, hours, skills, actions), the medium two-line row, and
      the narrow stacked card below 600 px, with the header button full width on narrow.

**Add and edit dialog**

- [ ] The dialog is a native `<dialog>` opened with `showModal()`, labelled by its `h2` title;
      focus starts on Name.
- [ ] Add (AC 2): capacity starts at `defaultWeeklyCapacityHours`; saving a valid member sends
      `POST` with that value; on `201` the dialog closes, the member is listed, the status region
      reads "Added {name} to the resource pool." and focus is on the Add team member button.
- [ ] Edit (AC 3): the dialog starts with the member's name, hours and skills in order; on `200`
      the row shows the response values, the status reads "Saved changes to {name}." and focus is
      on that row's Edit button.
- [ ] Fractional hours (A2): typing 37.5 passes the shape checks and sends
      `weeklyCapacityHours: 37.5`; on success the row shows "37.5 h per week".
- [ ] Two decimals (D16): typing 37.25 sends `weeklyCapacityHours: 37.25`; on `200`/`201` the
      row shows "37.25 h per week".
- [ ] Too precise (D16): typing 37.125 passes the shape checks and is sent; the API message
      "Weekly capacity can have at most 2 decimal places." renders under "Weekly capacity
      (hours)" and in the summary; nothing is saved.
- [ ] Too large and too precise (D16): with `errors.weeklyCapacityHours` holding the range and
      the precision message, both render under the hours field on separate lines, range first,
      each with "Error:", and the summary has two items in the same order, both focusing the
      hours field.
- [ ] Rules-driven hint and step (D16): with rules giving 1 decimal place the hint reads "… at
      most 1 decimal place …"; the hours input has no `step` attribute (text input), and no
      step value is hard-coded anywhere.
- [ ] Duplicate name (A1): saving a member whose name matches an existing member sends the
      request with no UI warning; on `201` both members are listed.
- [ ] Proficiency options (D10): the select has "Select" followed by one option per whole number
      from `minimumProficiency` to `maximumProficiency`; with rules 1..3 it offers exactly
      Select, 1, 2, 3; the Skills hint uses the same two values.
- [ ] Add skill adds a row and focuses its Name; Remove removes the row, renumbers the legends,
      clears row errors from the API and moves focus as specified.
- [ ] Shape checks: empty capacity, non-numeric capacity and an unselected proficiency show
      their messages and send no request.
- [ ] Capacity 0 or 61 (AC 4): the API message renders under "Weekly capacity (hours)" and in
      the summary under "The team member was not saved"; the list is unchanged.
- [ ] Proficiency out of range, empty name, no skills (AC 5): `skills[i].proficiency`, `name` and
      `skills` messages render under the matching row field, Name and the Skills legend.
- [ ] Duplicate skill (AC 6): an error under key `skills[1].name` renders under row 2's Name and
      as "Skill 2: {message}" in the summary.
- [ ] An unknown `errors` key, a `400` without `errors`, and a network failure each render the
      specified summary text; the draft is kept.
- [ ] After any failed Save, focus is on the error summary; each linked item focuses its field.
- [ ] Every field with an error has `aria-invalid="true"` and `aria-describedby` pointing at its
      hint and error; each error text starts with visually hidden "Error:".
- [ ] While saving, Save shows "Saving…" with `aria-disabled="true"`, and Save, Cancel and Escape
      do nothing.
- [ ] Edit `404`: the "no longer exists" message and a Close button render; Close reloads the
      pool and focuses the `h1`.
- [ ] Cancel and Escape close the dialog without a request, also after fields were changed, with
      no "discard changes" prompt (Q4); focus returns to the trigger.
- [ ] Layout: the dialog's scroll container is the body only; SCSS makes it full screen below
      600 px and stacks the skill row there.

**Delete confirm dialog**

- [ ] Delete (AC 7): the dialog's title is "Delete {name}?", the message names the member,
      initial focus is on Cancel; Cancel keeps the member and returns focus to its Delete button.
- [ ] Confirm sends `DELETE`; on `204` the row is gone, the status reads "Deleted {name}.", and
      focus moves to the next row's Edit button (previous row, or the empty state's button, as
      specified).
- [ ] A network failure or 5xx shows "Could not delete {name}. Try again." in a `role="alert"`
      element and keeps the dialog open; a `404` closes it, reloads, and shows "{name} was
      already removed from the resource pool."

**Across the screen**

- [ ] The whole task (add, edit, delete, recover from errors) can be done with the keyboard
      alone; Escape closes both dialogs.
- [ ] Errors are shown as text (and the summary icon), never by colour alone.
- [ ] Every control has a label; success and loading are announced through the status region.
- [ ] All copy matches §5.1–5.3 exactly.

## 7. Open questions

None blocking. All gaps and questions were settled at gate 1 (2026-11-27); D16 was added after.

- **For the solution-architect (D16, plan §3.6)**: the plan says the hours field's `step` is
  `10^-maximumWeeklyCapacityDecimalPlaces` and "guides the spinner buttons". The design system's
  number field is `type="text" inputmode="decimal"`, which has no spinner and ignores `step`, so
  this spec renders no `step`. Please align §3.6 and the step-10 test ("a test with 1 gives
  `0.1`") with this, or say if the field should change; the decimals limit still drives the hint.

**Contract gaps (closed by the solution-architect)**

- **G1 Proficiency scale: closed by D10.** `GET /api/resource-pool/member-rules` returns
  `TeamMemberRulesResponse` (Angular `TeamMemberRules`) with `defaultWeeklyCapacityHours`,
  `maximumWeeklyCapacityHours`, `minimumProficiency` and `maximumProficiency`. The select
  options, the Skills hint and intro line 2 are built from the last two; the API message is
  "Proficiency must be from {min} to {max}."
- **G2 Error key casing: closed by D11.** `ToProblem()` camel-cases every path segment
  (`skills[1].proficiency`). The framework's malformed-JSON `400` does not go through it, so it
  is shown in the error summary only (§4).
- **G3 Row order: closed by D12.** Add appends the new member, update replaces it in place, and
  the next load shows the server's order (as in §5.1).

The screens use only `TeamMember`, `MemberSkill`, `TeamMemberRules`, `ProblemDetails` and
`ValidationProblem` from plan §3.6. `GET members/{id}` is not used by the UI. Name, skill-name
and skill-count limits are not needed in the UI because the API reports them.

**Questions for the user (answered)**

- **Q1 User role**: the delivery manager.
- **Q2 Duplicate member names**: allowed (A1).
- **Q3 Fractional weekly hours**: allowed, such as 37.5 (A2).
- **Q4 Discarding a draft**: Cancel and Escape close a changed form without asking.
