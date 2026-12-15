# UX spec: Resource pool

- **Status**: Approved (Gate 1, 2026-11-27)
- **Plan**: Day 1 Foundation (team members, ownership seam, LLM endpoints); contract in
  [the plan's §3](../plans/day1-foundation.md#3-contracts), decisions D10–D12 in §1
- **Module**: Resource Pool Manager ([blueprint, core module 1](../product/blueprint.md#core-modules), FR-1)
- **Design system**: [design-system.md](design-system.md)
- **Day 2 extension**: [§8 Skills panel and alias suggestions](#8-skills-panel-and-alias-suggestions-day-2),
  Status: Approved (Gate 1, 2026-11-28), plan [skill-aliases.md](../plans/skill-aliases.md)

- **Visual refresh (2026-11-30)**: Direction C "Drafting Table", approved by the user; token
  values, light and dark, are in [design-system.md](design-system.md). §5.1 and its checklist
  items changed: the member list is a data table at 600 px and up (names are row headers, not
  `h3`; below 600 px the `h3` cards of S1 remain). §5.2 and §5.3 (dialogs, forms) and §8
  (skills panel, alias suggestions) change only through the shared component styles and tokens:
  panels, buttons, fields, chips, dialogs, status message and states look as the design system
  now says. The skills list in §8 keeps the compact record-list pattern. Behaviour, copy,
  focus rules and ARIA there are unchanged.

- **Skills page and fit-to-screen panels (Draft, for Gate 1, 2026-11-30)**: the *Skills and
  aliases* section (§8) moves to its own page at `/skills`, specified in
  [skills.md](skills.md). This page now shows **team members only**. The Team members panel
  becomes a *Fit-to-screen panel* ([design system](design-system.md#fit-to-screen-panel)) on
  wide, tall windows; see "Fit-to-screen mode" in §5.1 and the new checklist items in §6.
  `/resource-pool` still works; the old fragment `#skills-aliases-heading` redirects to
  `/skills` (skills.md §3).

- **Toast (Draft, user request, 2026-12-03)**: success outcomes are shown as a *Toast*
  ([design system](design-system.md#toast)), no longer as a *Status message* line on the page.
  Same copy and the same moments as below; only where and how long the text is visible change.
  Wherever this spec (§5 and §8) says "status message", "status line" or "status '…'" for an
  outcome, read "toast". The page's persistent, visually hidden `role="status"` region stays
  and still announces each outcome, so a screen reader hears it once. "Status message cleared"
  in the interaction tables now means the page region is emptied; a visible toast is not
  closed by it and times out on its own. Errors stay inline (`role="alert"`), never a toast.

- **Years of experience (Draft, for Gate 1, 2026-12-10)**: the member form, the member list and
  the skill chip gain optional years of experience; specified in
  [§9](#9-years-of-experience-draft-gate-1-2026-12-10), plan
  [years-of-experience.md](../plans/years-of-experience.md). Where §9 differs from §5, §9 wins.

Out of scope for this screen: the LLM endpoint status (API and logs only on Day 1) and
projects. Skill aliases were added on Day 2 (§8).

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
| Resource pool | `/resource-pool` (lazy `features/resource-pool/resource-pool.routes.ts`; `''` redirects to `/projects`) | `features/resource-pool/pages/resource-pool-page/` | list, add, edit and delete team members |

| Skills (2026-11-30) | `/skills` | `features/resource-pool/pages/skills-page/` | alias suggestions, pool skill counts and alias groups ([skills.md](skills.md)) |

The add/edit form and the delete confirmation are **dialogs on this page, not routes** (reason
in §5.2). Document title: "Resource pool · ReqMapper".

**Route providers (2026-11-30)**: `RESOURCE_POOL_ROUTES` provides `ResourcePoolStatusStore` and
`ResourcePoolStore` only; `SkillAliasStore` moves to `SKILLS_ROUTES`. `ResourcePoolStore` no
longer reloads skills after a member change (Day 2 S4 is retired; the Skills page loads fresh
counts each time it opens). A route-level check on this route redirects
`/resource-pool#skills-aliases-heading` to `/skills`, replacing the history entry; any other
fragment is ignored (skills.md §3).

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

**Visual refresh (2026-11-30, Direction C "Drafting Table", approved).** From 600 px up the
member list is a **Data table** ([design-system.md](design-system.md#data-table)); below 600 px
it stays a stacked list. The page header puts `h1`, count and the Add button on one line. Values,
copy (except the hours cell, see "Copy"), states, focus rules and ARIA not named here are
unchanged. Token values come from the design system, in light and in dark.

**Wide (≥ 1024 px), populated**

```
+------------------------------------------------------------------------------------------+
| [Skip to main content]                                                                    |
| ReqMapper (serif)     [Resource pool]  Projects                          56 px bar        |
+------------------------------------------------------------------------------------------+
|                                                              (--space-6 page padding)    |
| h1 Resource pool (serif)  10 team members                          [Add team member]     |
| The people, skills and weekly hours that planning assigns work to.                       |
| Skill chips show proficiency: {min} is the lowest, {max} the highest.                    |
|                                                              (--space-6)                 |
| (status region: one line, "Added Mei Lin to the resource pool." - only after an action)  |
|                                                              (--space-6)                 |
| .--------------------------------------------------------------------------------.      |
| | h2 Team members                                                                |      |
| |--------------------------------------------------------------------------------|      |
| | Name            Hours per week   Skills                                  (hdr) |      | muted header, 12 px
| |--------------------------------------------------------------------------------|      |
| | Aisha Khan                  40   [React 4][TypeScript 4][Node.js 4]            |      | min 44 px
| |                                  [MongoDB 3][Angular 2]            Edit Delete |      |
| |--------------------------------------------------------------------------------|      |
| | Daniel Okafor               40   [Java 5][Spring Boot 4] ...       Edit Delete |      |
| | ... one row per member, in the order the API returns; 10 fit on a 1080p screen |      |
| '--------------------------------------------------------------------------------'      |
+------------------------------------------------------------------------------------------+
```

The `h2` "Team members" is the Day 2 heading (§8). The table frame has 12 px corners; first and
last cell are inset `--space-5`; "Edit" and "Delete" are quiet compact buttons.

**Medium (600–1023 px)**: the same table with narrower columns; the Skills cell wraps its
chips onto more lines.

**Narrow (< 600 px), populated** (stacked list; no table)

```
+------------------------------+
| ReqMapper   [Resource pool]  |
+------------------------------+
| h1 Resource pool             |
| 10 team members              |
| The people, skills and ...   |
| Skill chips show ...         |
| [      Add team member     ] |
| (status region)              |
| h2 Team members              |
| +--------------------------+ |
| | h3 Aisha Khan            | |
| | 40 h per week            | |
| | [React 4][TypeScript 4]  | |
| | [Node.js 4][MongoDB 3]   | |
| | [Angular 2]              | |
| | [  Edit  ] [  Delete  ]  | |
| +--------------------------+ |
| +--------------------------+ |
| | h3 Daniel Okafor ...     | |
+------------------------------+
```

**Regions** (reading order):

1. **App shell** (design system "App shell"): skip link, product name, nav with "Resource
   pool" as the current page.
2. **Page header**: `h1` "Resource pool" (`tabindex="-1"`, focus target after a reload) with the
   member count beside it and the **Add team member** primary button right-aligned on the same
   line (narrow: stacked, button full width); then two intro lines (purpose, proficiency scale).
   The count, intro and button are shown only in the populated state (the empty state
   has its own button; loading and error show none).
3. **Status region**: the page's persistent, visually hidden `role="status"` live region. It
   always exists; it holds the loading label or a success message, or is empty. The success
   message is also shown as a *Toast* (design system), which floats over the page and takes no
   space in this layout.
4. **Content**: one of loading, error, empty or the member list. Loading, error and empty are
   panels with left-aligned content (design system); the list is a data table at 600 px and up
   and a stacked list below.
5. **Dialogs**: the add/edit dialog (§5.2) and the delete confirm dialog (§5.3), rendered by the
   page, closed by default.

**What each value is** (every value comes from the contract):

| On screen | Source |
|---|---|
| Member name (table row header, narrow `h3`, dialog titles, messages) | `TeamMember.name` |
| Hours: "40" in the table (column header "Hours per week"); "40 h per week" in the narrow list | `TeamMember.weeklyCapacityHours`, formatted by the hours display rule below, with " h per week" added only in the narrow list |
| Skill chips, in entry order | `TeamMember.skills[]`: `MemberSkill.name` and `MemberSkill.proficiency` |
| "10 team members" | the number of members in the list the API returned (store `computed`, a list length; "1 team member" for one) |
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
| `team-member-list` | presentational, `features/resource-pool/components/team-member-list/` | members (`TeamMember[]`). Renders a data table at 600 px and up and a stacked list below, **one structure at a time** (never both in the DOM) | `editRequested` (member `id`), `deleteRequested` (member `id`); exposes `focusAction(memberId, 'edit' \| 'delete')` so the page can return focus, in either structure |
| `team-member-form` | presentational, `features/resource-pool/components/team-member-form/` | mode (`add \| edit`), member (`TeamMember \| null`, the values to start from in edit mode), member rules (`TeamMemberRules`), field errors (`Record<string, string[]>`, the API's `errors`), form error (`string \| null`), saving (boolean) | `submitted` (`AddTeamMemberRequest` in add mode, `UpdateTeamMemberRequest` in edit mode), `cancelled`, `fieldEdited` (the error key whose field changed, e.g. `skills[1].name`, so the page can clear that error) |
| `skill-rows-editor` | presentational, `features/resource-pool/components/skill-rows-editor/` | rows (two-way `model()`, each `{ name: string; proficiency: number \| null }`), proficiency range (`TeamMemberRules.minimumProficiency`, `maximumProficiency`, for the options), group errors (`errors.skills`), row errors (`errors["skills[i].name"]`, `errors["skills[i].proficiency"]`), local shape errors per row | `rowsChange` (via `model()`), `rowRemoved` (index), `rowAdded` |
| `rm-skill-chip` | presentational, `shared/ui/skill-chip/` | name (`MemberSkill.name`), proficiency (`MemberSkill.proficiency`) | none |
| `rm-dialog`, `rm-confirm-dialog`, `rm-error-summary`, `rm-text-field`, `rm-number-field`, `rm-select-field`, `rmButton`, `rm-empty-state`, `rm-loading-state`, `rm-error-state` | presentational, `shared/ui/` | see the design system | see the design system |
| `ToastService` | app singleton, `core/toast/` (shown by `rm-toast-host` in the app shell) | `ResourcePoolStatusStore.show(text)` also calls `show(text)` (kind `standard`) | none |

The page owns which dialog is open and which element gets focus afterwards. The form owns only
its draft values while it is open. No component checks ranges, lengths or duplicates: the API
does (plan D2).

**States**

| State | When | What is shown |
|---|---|---|
| Loading | `GET members` and `GET member-rules` in flight (both are loaded together; the screen needs both) | Page header with `h1` only; loading state "Loading the resource pool…" in the status region |
| Error | either load request failed | Page header with `h1` only; error state: heading "Could not load the resource pool", message "The ReqMapper API did not respond. Check that it is running, then try again.", button "Try again" |
| Empty | loaded, zero members (e.g. the user deleted everyone; the samples are not added again) | Page header with `h1` only; empty state: heading "No team members yet", message "Add the people you plan with, with their skills and weekly hours.", primary button "Add team member" |
| Populated | loaded, one or more members (first start: the 10 sample members, AC 1) | The wireframe above |
| Populated + status | after a successful add, edit or delete | As populated; the success message (copy below) is shown as a toast and written into the status region |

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

- **Tab order**: skip link → nav (Resource pool, Skills, Projects) → Add team member → Team
  members panel body (fit-to-screen mode only, and only while it overflows) → for each member,
  in list order: Edit, Delete. In the empty state: … → nav → Add team member (in the empty state). In the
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
  `--space-6`, bottom padding `--space-8`. Header: `h1` with the count beside it and Add team
  member right-aligned on the same line; the intro under it. The list is a `<table>` in a
  panel (`--radius-md`, `--shadow-raised`, 1 px `--color-border`) under the `h2` "Team members".
  Columns: Name (`minmax(12rem, 1fr)`, row header), Hours per week (`8rem`, right-aligned,
  `--font-numeric`), Skills (`3fr`, chips wrap with `--space-2` gaps), Actions (`auto`, quiet
  compact Edit and Delete side by side). Row minimum height `--size-row-height`; header row on
  `--color-surface-muted`.
- **Medium (600–1023 px)**: same header and table; padding `--space-5`; the Hours column
  narrows to `6rem` and the Skills column takes the rest, wrapping chips onto more lines.
- **Narrow (< 600 px)**: padding `--space-4`. Header stacks; Add team member is full width under
  the intro. No table: each member is a card (`--radius-md`, `--shadow-raised`, padding
  `--space-4`, `--space-4` between cards): `h3` name, "40 h per week", chips, then Edit and
  Delete (secondary compact buttons) sharing one row at equal width. Nothing scrolls sideways
  at 320 px.

**Fit-to-screen mode (2026-11-30, Draft for Gate 1)**

**Retired 2026-12-08** ([layout audit fixes](../plans/layout-audit-fixes.md), ADR 0035): the
page renders `rm-view`; its content area is the one scroll root, at every size. The Team
members `rm-fit-panel` is a plain panel (no `labelledBy`, no internal scroll, no focusable
region, no `reveal()`); the page grid, `--size-fit-content-min`, `--size-sticky-head-offset`
and the fit media query are gone. A new or edited row is scrolled into view with
`scrollIntoView({ block: 'nearest' })`; the `rm-view` content keeps `scroll-padding-top` for the
sticky table head. The `h2` names the panel. The text below is kept for history.

Applies only at wide widths (≥ 1024 px) **and** at least 640 px tall (the design system's
fit-to-screen media query); everything above stays the layout outside it.

```
+------------------------------------------------------------------------------------------+
| ReqMapper (serif)     [Resource pool]  Skills  Projects                       56 px bar   |
+------------------------------------------------------------------------------------------+
| h1 Resource pool  40 team members                                     [Add team member]   |
| The people, skills and weekly hours that planning assigns work to.                        |
| Skill chips show proficiency: 1 is the lowest, 5 the highest.                             |
| (no status line: success is a toast over the top of the sheet)                            |
| .--------------------------------------------------------------------------------------. |
| | h2 Team members                                                                      | |  <- header: stays
| |--------------------------------------------------------------------------------------| |
| | Name               Hours per week   Skills                                           | |  <- sticky thead
| | Rahul Mehta                     40  [C# 5] [Azure 4] [Angular 3]         Edit Delete | |
| | Priya Nair                    37.5  [Python 4] [SQL 3]                   Edit Delete | |  <- body scrolls
| | ...                                                                                  | |
| | Anita Rao                       40  [Java 4] [Spring 3]                  Edit Delete v |
| '--------------------------------------------------------------------------------------' |
|                                                             (--space-6 to the window edge)|
+------------------------------------------------------------------------------------------+
```

- **Layout**: the page is a grid filling `<main>`: rows page header, status region and status
  line (`auto`), then the panel row `minmax(var(--size-fit-content-min), 1fr)`. Bottom padding
  `--space-6` (not `--space-8`).
- **Team members panel** (`rm-fit-panel`, `labelledBy` `team-members-heading`): header holds the
  `h2` "Team members"; the body holds the table, the empty state or the error state. The
  table's `<thead>` is sticky inside the body (design system, *Data table*: in a fit-to-screen
  panel). The count stays in the page header, next to the `h1`, as today.
- **Long list** (40 members): the panel reaches `--space-6` above the window's bottom edge, the
  body scrolls, the panel header, page header, count and Add team member stay in view. The body
  becomes a focusable region named "Team members" while it overflows.
- **Short list, one member, empty or error**: the panel is as tall as its content; no scroll
  region, no empty box below the last row.
- **Loading**: the loading panel is as tall as its content (unchanged).
- **After Add team member saves**: the new row (appended, D12) is scrolled into view in the
  panel body with the panel's `reveal(element)`, while focus returns to Add team member as
  specified above. After an edit, the focused row's Edit button is scrolled into view by
  `focus()`.
- **Focus after delete or a dialog** moves to a row button; `focus()` scrolls it into view
  inside the body, clear of the sticky header (`scroll-padding-top`).
- **Narrow and medium, or shorter than 640 px**: page-scroll mode, exactly as above. No nested
  scrolling.
- **Implementation**: the page keeps its `<section aria-labelledby="team-members-heading">` and
  wraps the heading and content in `rm-fit-panel`. `<rm-skills-aliases-section />` is removed
  from the template.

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
| Table columns | Name · Hours per week · Skills · (visually hidden) Actions |
| Table caption (visually hidden) | Team members with weekly hours and skills |
| Row hours, table (medium and wide) | {weeklyCapacityHours}, shortest form: "40", "37.5" (unit is in the column header) |
| Row hours, narrow list | {weeklyCapacityHours} h per week (hours display rule: "37.5 h per week", "40 h per week") |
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
| [ −  40  + ]                                               |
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
| [ − 60.125 + ] (invalid border)                            |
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

- **Structure**: one `h1` per page; the member list sits under the `h2` "Team members"; dialogs
  have `h2` titles. At 600 px and up the members are a native `<table>` (visually hidden
  caption, `<th scope="col">` headers, member name as `<th scope="row">`, so a screen reader
  says "Aisha Khan, Hours per week, 40"); there is no per-member heading there. Below 600 px each
  member name is an `h3` (S1) in a `<ul role="list">`. Only one of the two is in the DOM.
  Landmarks: `header`, `nav aria-label="Main"`, `main`. Each chip list is a `<ul role="list">`
  labelled "Skills".
- **Labels**: every control has a visible `<label>`. Repeated labels in skill rows get context
  from the row's `<fieldset>` legend "Skill {n}" inside the "Skills" fieldset. Row buttons'
  accessible names start with their visible text (2.5.3).
- **Errors** (3.3.1, 3.3.3): each error is text next to its field, linked with
  `aria-describedby`, the field has `aria-invalid="true"`, and the summary lists all of them.
  The red border is never the only signal (1.4.1).
- **Contrast**: all pairs are from the design system's token table, in light and dark (body
  text 16.9:1 / 13.3:1; muted text and column headers 6.9:1 / 7.2:1 on `--color-surface`, 5.9:1 /
  6.3:1 on the header row; quiet-button text 8.0:1 / 7.6:1; input borders 4.5:1 / 4.3:1).
- **Focus** (2.4.7, 2.4.11): the global `:focus-visible` ring on every control; dialog header and
  footer sit outside the scroll area, so no focused field is covered.
- **Target size** (2.5.8): standard buttons and inputs are 40 px high, row actions 32 px (in a
  44 px row, so they never touch the hairlines); the smallest target (Remove) is at least
  32 × 32 px. Smallest text is 12 px (`--font-size-xs`).
- **No hover-only content**: nothing appears on hover; chips are not interactive.
- **Status messages** (4.1.3): loading and success through the persistent `role="status"`
  region (success is also shown as a toast, which is not itself a live region and never takes
  focus; design-system *Toast*); load and delete failures through `role="alert"`; form failures by moving focus to the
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
- [ ] Populated (AC 1), 600 px and up: with the 10 seeded members, a `<table>` renders with a
      visually hidden caption, `<th scope="col">` headers "Name", "Hours per week", "Skills" and
      a hidden "Actions", and 10 body rows; each row has the name as `<th scope="row">`, the
      `weeklyCapacityHours` value in its shortest form (no unit) in a right-aligned
      `--font-numeric` cell, and one chip per skill in entry order whose text includes ",
      proficiency {n}"; the count reads "10 team members". There is no per-member heading.
- [ ] Populated (AC 1), below 600 px: 10 list items render, each with an `h3` name (S1: the list
      sits under the `h2` "Team members"), "{hours} h per week" and the chips. Only one of table
      and list is in the DOM at a time.
- [ ] Every displayed value comes from `TeamMember`, `MemberSkill` or `TeamMemberRules` fields;
      no template or component computes hours, capacity limits or matches.
- [ ] The capacity hint shows `defaultWeeklyCapacityHours`, `maximumWeeklyCapacityHours` and
      `maximumWeeklyCapacityDecimalPlaces` from the member-rules response (D16); no TypeScript or
      template file under `features/resource-pool/` (outside specs) contains a literal default
      or maximum hours value, a literal decimal-places limit, or a literal step such as 0.01.
- [ ] Hours display (D16): a member with `weeklyCapacityHours` `40.00` shows "40" in the table
      cell ("40 h per week" in the narrow list) and one with `37.50` shows "37.5" ("37.5 h per
      week"); the edit dialog pre-fills "40" and "37.5". No
      hours value is formatted with a fixed number of fraction digits or the browser locale.
- [ ] Intro line 2 shows `minimumProficiency` and `maximumProficiency` from the member-rules
      response; no TypeScript or template file under `features/resource-pool/` (outside specs)
      contains a literal proficiency scale end.
- [ ] Two members with the same name (A1) render as two table rows (two list items with their own
      `h3` below 600 px), each with its own chips and Edit and Delete buttons.
- [ ] A member with `weeklyCapacityHours` 37.5 (A2) shows "37.5" in the table ("37.5 h per
      week" in the narrow list).
- [ ] Each row's Edit and Delete buttons have accessible names "Edit {name}" and "Delete {name}".
- [ ] Tab order on the page is skip link, nav, Add team member, then Edit and Delete per row
      (with the Team members panel body before the rows only while it overflows in
      fit-to-screen mode).
- [ ] (2026-11-30) The page renders no skills panel, no alias suggestions and no "Skills and
      aliases" heading; `RESOURCE_POOL_ROUTES` does not provide `SkillAliasStore`.
- [ ] (2026-12-08, replaces the fit-panel items) The Team members section uses a plain
      `rm-fit-panel` (no `labelledBy`); the `h2` in the panel header names it.
- [ ] (2026-12-08) The sticky `<thead>` sticks to the `rm-view` scroll root, which keeps
      `scroll-padding-top` for it; no element between the table and the root sets `overflow`
      except the panel's `overflow: clip`. No panel body has `overflow-y: auto`.
- [ ] (2026-12-08) After a successful add, the new row is scrolled into view with
      `scrollIntoView({ block: 'nearest' })` and focus still returns to Add team member.
- [ ] (2026-12-08) At every count (0, 1, 40) the panel body has no `tabindex` or
      `role="region"` and no fixed or minimum height.
- [ ] Layout: SCSS and template implement the table in a `--radius-md` panel with columns name,
      hours, skills, actions at 600 px and up (medium: narrower hours column, chips wrap), the
      stacked cards below 600 px, `h1`, count and the Add button on one line on wide and medium,
      and the header button full width on narrow. Row heights use `min-height` or `height` on
      `<tr>` with `--size-row-height`, never a fixed height on a text container.
- [ ] Row actions in the table are the quiet compact variant (32 px, inside a 44 px row); in the
      narrow cards they are secondary compact buttons.
- [ ] Numbers in the table are right-aligned and use `--font-numeric`; the smallest text on the
      page is `--font-size-xs` (12 px).
- [ ] Both colour modes: the page uses only colour tokens, with no `.dark` class and no per-mode
      references in components; focus rings stay visible on every surface in light and dark.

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

## 8. Skills panel and alias suggestions (Day 2)

- **Status**: Approved (Gate 1, 2026-11-28)
- **Note**: UX review changes, 2026-11-28
  - §8.5 Keyboard and focus, Announced: the section and page `role="status"` regions are always
    rendered, visually hidden, and hold text only; the visible loading panel sits outside them
    and has no role.
  - §8.5 Copy, card buttons: busy accessible names "Confirming alias group {name}" and
    "Rejecting alias group {name}".
- **Plan**: Day 2 skill alias groups and pool skill counts; contract in
  [the plan's §3](../plans/skill-aliases.md#3-contracts), settled user decisions in §7
- **Module**: Resource Pool Manager ([blueprint, core module 1](../product/blueprint.md#core-modules),
  FR-2, FR-3); rules in [ADR 0013](../adr/0013-confirmed-skill-aliases-for-matching.md), 503 with
  a `code` extension in [ADR 0023](../adr/0023-application-calls-on-demand-library-facades.md)

> **Moved to its own page (2026-11-30, Draft for Gate 1).** This section now lives on the
> Skills page at `/skills`, specified in [skills.md](skills.md). skills.md is the source of
> truth for placement, route, heading levels (`h1` Skills, `h2` panels, `h3` cards), focus
> targets that named the section heading, tab order, panel behaviour and the load error copy.
> Everything else here (flow, alias group form, delete confirm, errors, status messages,
> decisions U2 to U5 and S1 to S7, except S4 which is retired) still applies. Where this
> section says "on `/resource-pool`" or "rendered by `resource-pool-page`", read "on `/skills`,
> rendered by `skills-page`".

This section extends the Resource pool screen (§5.1). It adds a **Skills and aliases** section
to the same page: the alias suggestions to review, the skills panel with pool holder counts, and
a dialog to create or edit an alias group. Everything in §1–§7 stays as approved, except the
heading change settled as S1 (member names become `h3` under a new `h2` "Team members"; Day 1
checklist item "Populated (AC 1)" in §6 updated).

**Settled user decisions (plan §7, 2026-11-28)** that this design reflects:

- **U2 Rejected groups are stored but hidden.** The UI never lists a group whose `status` is
  `Rejected`.
- **U3 Suggesting again keeps pending suggestions.** Only skills in no Suggested or Confirmed
  group are sent (the API picks them); existing suggestion cards stay.
- **U4 Group totals only.** The skills panel shows one row per confirmed group (main name, its
  aliases by name, one holder count) and one row per ungrouped skill. It never shows a count per
  alias inside a group.
- **U5 A Confirmed group can be edited or deleted, not rejected.** A Suggested group offers
  Confirm, Edit and Reject.
- **Store reload.** After a group change the store reloads `GET /api/resource-pool/skills` and
  `GET /api/resource-pool/skill-alias-groups`, so counts and lists are the server's. After a Day 1
  team member change the section reloads `GET /skills`; groups are reloaded only after a group
  change (S4).

**Decisions settled in this section (2026-11-28)** are listed in §8.7: S1 to S7.

### 8.1 Users and jobs

- **User role**: the delivery manager (settled for this screen, Q1). In demos, the delivery
  manager or a delivery lead presents.
- **Jobs to be done**:
  - "When team members write the same skill in different words, I want the assistant to suggest
    which skills mean the same thing, so I do not have to spot them myself." (AC1)
  - "When a suggestion is right, I want to confirm it, so planning and the skill counts treat
    those skills as one." (AC2, AC4)
  - "When a suggestion is almost right, I want to edit it before I confirm it, so only the
    synonyms I agree with count." (AC7)
  - "When a suggestion is wrong, I want to reject it, so it stops appearing." (AC4)
  - "When no AI model is configured, I want to create a group by hand, so I can still fix false
    skill gaps." (AC6, AC10)
  - "When a group I confirmed turns out wrong, I want to edit or delete it, so the counts go back
    to what is true." (AC10)

### 8.2 Journey

```mermaid
flowchart TD
    Entry["Entry: /resource-pool (§5.1)"] --> Load["Skills and aliases: loading (GET skills + GET skill-alias-groups)"]
    Load -- "both loaded" --> Panel["Skills panel + suggestions to review"]
    Load -- "a request failed" --> LoadErr["Section error: 'Could not load skills and aliases'"]
    LoadErr -- "Try again" --> Load

    Panel -- "Suggest aliases" --> Suggesting["Suggesting… (POST suggestions)"]
    Suggesting -- "200, createdGroups > 0" --> NewCards["New suggestion cards + status message; counts unchanged"]
    Suggesting -- "200, createdGroups = 0" --> NoNew["Status: 'No new suggestions…'"]
    Suggesting -- "503 LlmNotConfigured" --> NotConf["Alert: no AI model + 'Create alias group'"]
    Suggesting -- "503 LlmUnavailable / InvalidModelResponse / network" --> SugErr["Alert + 'Try again'"]
    NotConf -- "Create alias group" --> Form
    SugErr -- "Try again" --> Suggesting
    NewCards --> Review
    NoNew --> Panel

    Review["Suggestion card (Suggested)"] -- Confirm --> Confirming{{"API accepts?"}}
    Confirming -- "200" --> Reload["Store reloads skills + groups; status 'Confirmed…'"]
    Confirming -- "409 overlap" --> CardErr["Card shows the API message; Edit or Reject"]
    Confirming -- "409 NotSuggested / 404" --> Stale["Reload + status: already handled / no longer exists"]
    CardErr -- Edit --> Form
    Review -- Edit --> Form["Dialog: alias group form"]
    Review -- Reject --> Rejecting{{"API accepts?"}}
    Rejecting -- "200" --> Reload
    Rejecting -- "409 / 404" --> Stale

    Panel -- "Create alias group" --> Form
    Panel -- "Edit (confirmed group row)" --> Form
    Panel -- "Delete (confirmed group row)" --> DelConfirm["Confirm dialog: 'Delete the alias group {name}?'"]
    DelConfirm -- Cancel --> Panel
    DelConfirm -- "Delete, 204" --> Reload
    DelConfirm -- "404" --> Stale
    DelConfirm -- "network / 5xx" --> DelConfirm

    Form -- "Save: 201 / 200" --> Reload
    Form -- "400 validation / 409 overlap" --> FormErr["Same dialog: error summary + field errors"]
    FormErr -- "fix, Save" --> Form
    Form -- "404" --> Gone["Dialog: 'This alias group no longer exists.' Close"]
    Gone -- Close --> Reload
    Form -- "Cancel / Escape" --> Panel
    Reload --> Panel
    Stale --> Panel
```

**Workflow checkpoints and agent steps.** No planning checkpoint is passed. "Suggest aliases"
runs one on-demand agent call inside one HTTP request (ADR 0023), usually a few seconds. The plan
does **not** support leaving and resuming it: the page shows progress while the request is open;
leaving the page cancels the request (the API forwards cancellation), and the user can suggest
again later. The user can keep working on the page while it runs (§8.5.2).

**What the user reviews**: each Suggested group (main name and aliases). They can confirm it,
change it first, or reject it. A suggestion has no effect on counts or planning until it is
confirmed (AC1, AC4).

### 8.3 Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Resource pool, Skills and aliases section | `/resource-pool` (unchanged lazy route) | `features/resource-pool/pages/resource-pool-page/` (unchanged page; it renders the new components) | review alias suggestions, see pool skill counts, create, edit and delete alias groups |

The alias group form and the delete confirmation are **dialogs on this page, not routes**, for
the reasons in §5.2 (short form, the counts stay in view so the demo shows the change at once,
exact focus return). No new route and no new nav link. Document title stays "Resource pool ·
ReqMapper".

**Page order** (DOM order = visual order): page header (§5.1) → page status region → section
**Skills and aliases** (`h2`) → section **Team members** (`h2`, the Day 1 member list, member names `h3`; S1).
The skills section comes first so the demo moment (count change) is near the top.

### 8.4 Errors and recovery

The 409, 404 and 503 messages below are the plan §3 texts. For 409 the UI shows the API's
message (ProblemDetails `detail`) **verbatim**, because it names the skills (S6, matching the
plan's §3 error table). For 503 the
UI chooses its text from `extensions.code` (ADR 0023), using the same words. Validation 400 field
messages are shown verbatim, as on Day 1. No status code, ID, `title` or code is shown on screen.

| Situation (API status / case) | What the user sees | What they can do |
|---|---|---|
| `GET skills` or `GET skill-alias-groups` fails (network, 5xx) | Section error state: "Could not load skills and aliases" + "The ReqMapper API did not respond. Check that it is running, then try again." The member list (Day 1) still works. | **Try again** reloads both. |
| Reload after a change fails | The change was saved (its status message stays); the section shows the same error state | **Try again**. |
| `POST suggestions` → 503 `SkillAliases.LlmNotConfigured` (AC6) | Alert in the suggestions region: heading "Suggestions are not available", message "Suggestions need an AI model, and none is configured. You can still create groups by hand." | **Create alias group** opens the form. Counts and manual groups keep working. |
| `POST suggestions` → 503 `SkillAliases.LlmUnavailable` | Alert: heading "No suggestions this time", message "The AI model did not respond. Try again later." | **Try again** suggests again. |
| `POST suggestions` → 503 `SkillAliases.InvalidModelResponse` | Alert: heading "No suggestions this time", message "The AI model gave an answer that could not be used. Try again." | **Try again**. |
| `POST suggestions` → network failure, other 5xx, or 503 without a known `code` | Alert: heading "No suggestions this time", message "The ReqMapper API did not respond. Check that it is running, then try again." | **Try again**. |
| `POST suggestions` → 200 with no `createdGroups` (zero suggestions, or fewer than two ungrouped skills so no LLM call) | Status message from §8.5.2 copy ("No new suggestions …") | Create a group by hand, or add members and suggest later. |
| `POST …/confirm` → 409 `SkillAliases.SkillAlreadyInConfirmedGroup` (AC5) | Under that suggestion card: "Error: 'C#' is already in the confirmed group '.NET'." (API text) | **Edit** the suggestion to remove the skill, then Confirm; or **Reject** it; or edit the confirmed group. |
| `POST …/confirm` or `…/reject` → 409 `SkillAliases.NotSuggested` | Store reloads; status "This suggestion was already handled. The list is up to date." | Nothing needed. |
| `POST …/confirm` or `…/reject` → 404 `SkillAliases.GroupNotFound` | Store reloads; status "This alias group no longer exists." | Nothing needed. |
| `POST …/confirm` or `…/reject` → network / 5xx | Under that card: "Error: Could not confirm the suggestion {name}. Try again." (or "reject") | The same button again. |
| Form `POST` / `PUT` → 400 validation (`canonicalName`, `aliases`, `aliases[i]`: empty name, too long, too many aliases, duplicate or alias equal to the main name) | Messages under the matching field; error summary "The alias group was not saved" | Fix, Save. Nothing was saved. |
| Form `POST` / `PUT` → 409 `SkillAliases.SkillAlreadyInConfirmedGroup` (AC5) | Error summary item with the API text, plain (no link, no field) | Remove that skill from the form, or edit the other group; Save again. |
| Form `PUT` → 409 `SkillAliases.RejectedGroupNotEditable` (stale page only; Rejected groups are hidden) | Error summary item "A rejected group cannot be edited." (API text) | Cancel; the store reloads on close. |
| Form `PUT` → 404 `SkillAliases.GroupNotFound` | Dialog body replaced by "This alias group no longer exists, so your changes were not saved." and one button **Close** | Close: dialog closes, store reloads. |
| Form `POST` / `PUT` → network / 5xx, or 400 without `errors` | Summary item "Could not save the alias group. Your changes are still here; try Save again. If it keeps failing, check that the ReqMapper API is running." | Save again, or Cancel. |
| `DELETE` → 404 | Confirm closes; store reloads; status "The alias group {name} was already deleted." | Nothing needed. |
| `DELETE` → network / 5xx | In the confirm dialog: "Could not delete the alias group {name}. Try again." | Delete again, or Cancel. |

### 8.5 Screens

#### 8.5.1 Skills and aliases section (on `/resource-pool`, rendered by `resource-pool-page`)

**Wide (≥ 1024 px), populated, demo state before confirming**

```
+------------------------------------------------------------------------------+
| h1 Resource pool  (Day 1 header, count, intro)            [Add team member]  |
| (page status region: "Confirmed the alias group .NET. Skill counts ...")     |
|                                                                              |
| h2 Skills and aliases                [Suggest aliases] [Create alias group]  |
| Skills that mean the same thing count as one once you confirm them as an     |
| alias group. Planning uses confirmed groups only.                            |
| (section status region: "Asking the AI model for alias suggestions…")        |
|                                                                              |
| +-- h3 Alias suggestions to review ----+ +-- h3 Skills in the pool --------+ |
| | 1 suggestion                         | | Holders count every team member | |
| | +----------------------------------+ | | with the skill, at any level.   | |
| | | h4 .NET                          | | | .NET                  1 holder  | |
| | | Same skill as: C#, ASP.NET Core  | | | Angular              3 holders  | |
| | | [Confirm] [Edit] [Reject]        | | | ASP.NET Core          1 holder  | |
| | | (error line, only after a 409)   | | | Azure                3 holders  | |
| | +----------------------------------+ | | C#                   3 holders  | |
| +--------------------------------------+ | ...one row per ungrouped skill  | |
|                                          +---------------------------------+ |
|                                                                              |
| h2 Team members  (Day 1 member list, member names as h3, S1)                 |
+------------------------------------------------------------------------------+
```

**Wide, after confirming ".NET ≈ C#, ASP.NET Core" (the demo moment, AC2)**

```
| +-- h3 Alias suggestions to review ----+ +-- h3 Skills in the pool --------+ |
| | No suggestions to review.            | | .NET                 3 holders  | |
| | Choose Suggest aliases to ask the    | | Alias group. Also counts:       | |
| | assistant which skills mean the      | |   C#, ASP.NET Core              | |
| | same thing.                          | |              [Edit] [Delete]    | |
| +--------------------------------------+ | Angular              3 holders  | |
|                                          | Azure                3 holders  | |
|                                          | ...  (no C# or ASP.NET Core row)| |
|                                          +---------------------------------+ |
```

**Narrow (< 600 px)**

```
+------------------------------+
| h2 Skills and aliases        |
| Skills that mean the same... |
| [     Suggest aliases      ] |
| [    Create alias group    ] |
| (section status region)      |
| h3 Alias suggestions to      |
|    review                    |
| +--------------------------+ |
| | h4 .NET                  | |
| | Same skill as: C#,       | |
| | ASP.NET Core             | |
| | [Confirm][ Edit ][Reject]| |
| +--------------------------+ |
| h3 Skills in the pool        |
| Holders count every ...      |
| .NET              3 holders  |
| Alias group. Also counts:    |
| C#, ASP.NET Core             |
| [   Edit   ] [  Delete  ]    |
| -------------------------    |
| Angular           3 holders  |
| ...                          |
| h2 Team members ...          |
+------------------------------+
```

**Regions** (reading order):

1. **Section header**: `h2` "Skills and aliases" (`id` for `aria-labelledby` on the `<section>`),
   intro line, then the two section actions **Suggest aliases** (primary) and **Create alias
   group** (secondary). The page header's Add team member stays the page's main action; inside
   the section, Suggest aliases is the main action.
2. **Section status region**: a persistent `role="status"` container, empty by default; it stays rendered, visually hidden, while empty. It holds
   the section loading label and the suggesting progress label. Success messages go to the
   **page** status region (§5.1), so there is one place for outcomes.
3. **Alias suggestions to review** (`h3`, `tabindex="-1"`): a count line, the suggestion cards,
   or its empty text, or the suggestion alert (§8.4).
4. **Skills in the pool** (`h3`, `tabindex="-1"`): a one-line explanation, then the skills list
   (Record list, compact variant, design system).

**What each value is** (every value comes from the contract):

| On screen | Source |
|---|---|
| Suggestion card heading | `SkillAliasGroup.canonicalName`, for groups with `status` `Suggested` |
| "Same skill as: C#, ASP.NET Core" | `SkillAliasGroup.aliases`, in API order, joined with ", " |
| Suggestion order | the order of `GET /skill-alias-groups`, filtered to `Suggested` (U2: `Rejected` is never shown; `Confirmed` groups appear in the skills list instead) |
| "1 suggestion" / "{n} suggestions" | number of shown suggestion cards (a list length) |
| Skills list row name | `PoolSkill.name` (confirmed group: its main name; ungrouped: the API's display name) |
| "Alias group. Also counts: C#, ASP.NET Core" | `PoolSkill.aliases`, shown only when `PoolSkill.aliasGroupId` is not `null` |
| "3 holders" | `PoolSkill.holderCount` (the API counts; the UI never adds counts of aliases, U4) |
| Row order | the order of `PoolSkillsResponse.skills`; the UI does not sort (AC9) |
| Edit and Delete on a row | shown only when `PoolSkill.aliasGroupId` is not `null`; they act on the group with that `id` from the groups list |
| Suggest result message | `SkillAliasSuggestionsResponse.createdGroups` (length), `consideredSkillCount`, `discardedGroupCount` |

Skill names are shown exactly as the API returns them; the UI does no trimming, case change or
matching (AC8). Holder names (Rahul, Tomás, Priya) are not in `PoolSkill`, so the panel shows
counts only; the member list below shows who has which skill.

**Components**

| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `resource-pool-page` | page (smart), existing | adds from the store: pool skills (`PoolSkill[]`), suggested groups (`SkillAliasGroup[]`, store `computed` filtering `status === 'Suggested'`), alias load status (`loading / loaded / failed`), suggest status (`idle / suggesting / failed`) and suggest error code, per-group action busy and error, alias form field errors and form error, alias group gone flag, delete busy and error | calls `loadSkillsAndAliasGroups()`, `suggestAliases()`, `confirmAliasGroup(id)`, `rejectAliasGroup(id)`, `createAliasGroup(SkillAliasGroupRequest)`, `updateAliasGroup(id, SkillAliasGroupRequest)`, `deleteAliasGroup(id)`, `clearAliasGroupErrors()` |
| `alias-suggestions` | presentational, `features/resource-pool/components/alias-suggestions/` | groups (`SkillAliasGroup[]`, Suggested only), suggesting (boolean), suggest error (`{ heading, message, action: 'retry' \| 'create' } \| null`, chosen by the page from `extensions.code`), busy card (`busyCard`: `{ groupId, action: 'confirm' \| 'reject' } \| null`; the busy button's accessible name includes the action and the group name: "Confirming alias group {name}" / "Rejecting alias group {name}"), card errors (`Record<groupId, string>`) | `confirmRequested` (group `id`), `editRequested` (group `id`), `rejectRequested` (group `id`), `retryRequested`, `createRequested`; exposes `focusCardAction(groupId, 'confirm')` and `focusHeading()` |
| `skills-panel` | presentational, `features/resource-pool/components/skills-panel/` | skills (`PoolSkill[]`) | `editGroupRequested` (`aliasGroupId`), `deleteGroupRequested` (`aliasGroupId`); exposes `focusRowAction(aliasGroupId, 'edit' \| 'delete')` and `focusHeading()` |
| `alias-group-form` | presentational, `features/resource-pool/components/alias-group-form/` (§8.5.3) | mode (`create \| edit`), group (`SkillAliasGroup \| null`), pool skill names (`string[]` from `PoolSkill.name` and `PoolSkill.aliases`, for the suggestion list), field errors (`Record<string, string[]>`), form error (`string \| null`), group gone (boolean), saving (boolean) | `submitted` (`SkillAliasGroupRequest`), `cancelled`, `fieldEdited` (error key) |
| `rm-confirm-dialog`, `rm-dialog`, `rm-error-summary`, `rm-text-field`, `rmButton`, `rm-empty-state`, `rm-loading-state`, `rm-error-state` | presentational, `shared/ui/` (all built on Day 1; success now shows through `ToastService`, see the Toast note at the top) | see the design system | see the design system |

The page decides which dialog is open, maps `extensions.code` to the alert copy, and moves focus.
The components only display and emit. No component counts holders, compares skill names,
checks overlap or limits; the API does.

**States: whole section**

| State | When | What is shown |
|---|---|---|
| Loading | first load: `GET skills` and `GET skill-alias-groups` in flight (loaded together, separately from the Day 1 member load) | Section header without the two actions; loading state "Loading skills and aliases…" in the section status region |
| Error | either request failed | Section header without actions; error state "Could not load skills and aliases" (§8.4) with Try again |
| Empty | loaded, `skills` is empty (no team members, or members with no skills) | Header with both actions; suggestions region empty text; skills list replaced by empty state heading "No skills yet", message "Skills appear here when team members have them." |
| Populated | loaded, one or more skills | The wireframes above |
| Reloading after a change | store reloads after a successful change | The current rows stay visible (no spinner, no flicker); they are replaced when the reload returns; the status message announces the change |

**States: alias suggestions region**

| State | When | What is shown |
|---|---|---|
| None to review | loaded, no `Suggested` groups | Count line hidden; text "No suggestions to review." + "Choose Suggest aliases to ask the assistant which skills mean the same thing." |
| Suggesting | `POST suggestions` in flight | Suggest aliases busy ("Suggesting…", `aria-disabled`); section status region "Asking the AI model for alias suggestions… This can take a few seconds." with the loading spinner; existing cards stay and stay usable (U3) |
| Suggestions | one or more `Suggested` groups | count line + one card per group |
| Suggested, new | after a 200 with `createdGroups` | the new cards appear in API order after the reload; page status message (copy table) |
| Zero suggestions | 200 with empty `createdGroups` (also when fewer than two skills were left to compare and no LLM call was made) | unchanged region; page status message "No new suggestions …" (copy table) |
| Not configured | 503 `SkillAliases.LlmNotConfigured` | error state in the region with heading, message and a **Create alias group** button (§8.4); existing cards stay below it |
| Suggest failed | 503 `LlmUnavailable`, `InvalidModelResponse`, unknown code, network | error state with heading, message and **Try again** (§8.4); existing cards stay below it |
| Card busy | Confirm or Reject in flight for that card | the pressed button busy ("Confirming…" / "Rejecting…"); the card's other buttons ignore activation until the answer |
| Card error | confirm 409 overlap, or network failure on confirm or reject | inline alert under the card's buttons (design system "Inline alert"); the card stays |

The suggestion alert is cleared when Suggest aliases is pressed again, when Create alias group is
pressed, or when the section reloads.

**States: skills list**

| Row kind | When | What is shown |
|---|---|---|
| Confirmed group row | `aliasGroupId` not `null` | name, "Alias group. Also counts: {aliases}", "{holderCount} holders", Edit and Delete |
| Ungrouped skill row | `aliasGroupId` is `null` | name and "{holderCount} holders"; no actions (a skill in a Suggested group is still shown here, uncounted with its suggestion, AC4) |

**Interactions**

| Action | Visible result | Output / store method |
|---|---|---|
| Page opens | section loading, then populated, empty or error (independent of the member list) | `loadSkillsAndAliasGroups()` |
| Try again (section error) | loading, then the result; focus on the `h2` "Skills and aliases" when it settles | `loadSkillsAndAliasGroups()` |
| Suggest aliases | busy button and progress label; on 200 the store reloads, new cards appear, status message; counts unchanged (AC1) | `suggestAliases()` → reload |
| Try again (suggest alert) | as Suggest aliases | `retryRequested` → `suggestAliases()` |
| Create alias group (header or not-configured alert) | form dialog in create mode | `createRequested` or button → page opens dialog; `clearAliasGroupErrors()` |
| Confirm (card) | button busy; on 200 the store reloads; the card is gone; the group appears in the skills list with its total (".NET 3 holders"); the alias rows are gone; status "Confirmed the alias group .NET. Skill counts are updated." (AC2) | `confirmRequested(id)` → `confirmAliasGroup(id)` |
| Edit (card) | form dialog in edit mode with that suggestion's values; saving keeps it Suggested (AC7) | `editRequested(id)` |
| Reject (card) | no confirmation dialog (S7); button busy; on 200 the store reloads; the card is gone (U2); status "Rejected the suggestion {name}. It will not be suggested again." | `rejectRequested(id)` → `rejectAliasGroup(id)` |
| Edit (confirmed group row) | form dialog in edit mode | `editGroupRequested(aliasGroupId)` |
| Delete (confirmed group row) | confirm dialog (§8.5.4) | `deleteGroupRequested(aliasGroupId)` |
| A team member is added, edited or deleted (Day 1) | after a member change the section reloads `GET /skills`, so counts stay current; groups are reloaded only after a group change | Day 1 store methods → reload skills only (S4) |

Every new action clears the page status message first (Day 1 rule).

**Keyboard and focus**

- **Tab order on the page**: skip link → nav → Add team member → Suggest aliases → Create alias
  group → (suggestion alert button, when shown) → for each suggestion card: Confirm, Edit,
  Reject → for each confirmed group row in the skills list: Edit, Delete → the Day 1 member
  rows (Edit, Delete).
- **Keys**: Enter or Space activate buttons. No custom shortcuts. No arrow-key navigation inside
  lists (rows are not focusable; their buttons are).
- **After Suggest aliases**: focus stays on the button; the outcome is announced through the page
  status region (success) or the alert (`role="alert"`, failure).
- **After Confirm or Reject succeeds** (once the reload has removed the card): focus on the
  Confirm button of the card now in the same position; if it was the last card, the previous
  card's Confirm; if no cards are left, the `h3` "Alias suggestions to review".
- **After Confirm or Reject fails** (409, network): focus stays on the pressed button; the inline
  alert is announced.
- **After 409 NotSuggested or 404 on a card**: as after success (the card is gone after reload).
- **After the form dialog closes** (saved or cancelled): the button that opened it: the card's
  Edit, the group row's Edit (found by group `id`), or Create alias group. If that element is
  gone after the reload (for example a suggestion edited by another tab), the `h3` of its region.
  From the not-configured alert, focus returns to the section's Create alias group button (the
  alert may be cleared).
- **After a failed reload, or when an action finishes while the section is in its error state**:
  focus moves to the `h2` "Skills and aliases".
- **Try again on the suggest alert**: focus moves to the header "Suggest aliases" button (the
  alert is replaced). If the retry fails, focus stays on that button.
- **After the group-gone Close**: the `h3` "Skills in the pool", once the store has reloaded.
- **After delete**: Cancel → that row's Delete. Deleted or 404 → the `h3` "Skills in the pool"
  after the reload (the next row may have no buttons).
- **Announced**: section loading and suggesting labels (section `role="status"`); every success
  and "already handled" message (page `role="status"`); load and suggest failures (`role="alert"`
  of the error state); card errors (`role="alert"` of the inline alert). The section and page
  `role="status"` regions are always rendered, visually hidden, and hold text only; the visible
  loading panel sits outside them and has no role.

**Responsive**

- **Wide (≥ 1024 px)**: section header like the page header: `h2` and intro on the left, the two
  actions right-aligned on the `h2` line. Below, a two-column grid
  (`minmax(0, 1fr) minmax(0, 1fr)`, gap `--space-5`): left the suggestions region, right the
  skills panel, so a confirm on the left changes the count on the right in view. Both regions are
  `--color-surface` panels with `--radius-md`, padding `--space-5`. Skills list row: grid
  `minmax(0, 1fr) auto auto` (name with alias line, holders, actions), `--color-border` dividers.
- **Medium (600–1023 px)**: same header; the two regions stack, suggestions first. Skills rows
  keep the one-line grid.
- **Narrow (< 600 px)**: padding `--space-4`. Header stacks; both actions full width, Suggest
  aliases first. Suggestion card: heading, aliases, then Confirm, Edit and Reject sharing one row
  at equal width. Skills row: name and holders on one line, alias line below, Edit and Delete
  sharing one row at equal width. Alias names wrap; nothing scrolls sideways at 320 px.

**Copy**

| Element | Text |
|---|---|
| Section heading | Skills and aliases |
| Section intro | Skills that mean the same thing count as one once you confirm them as an alias group. Planning uses confirmed groups only. |
| Section actions | Suggest aliases (busy: Suggesting…) · Create alias group |
| Section loading | Loading skills and aliases… |
| Section load error | heading "Could not load skills and aliases"; message "The ReqMapper API did not respond. Check that it is running, then try again."; button "Try again" |
| Suggestions heading | Alias suggestions to review |
| Suggestions count | 1 suggestion · {n} suggestions |
| No suggestions | No suggestions to review. Choose Suggest aliases to ask the assistant which skills mean the same thing. |
| Suggesting progress | Asking the AI model for alias suggestions… This can take a few seconds. |
| Card aliases line | Same skill as: {aliases, comma-separated} |
| Card buttons | Confirm (busy: Confirming…) · Edit · Reject (busy: Rejecting…); accessible names "Confirm alias group {name}", "Edit alias group {name}", "Reject alias group {name}"; busy accessible names "Confirming alias group {name}" and "Rejecting alias group {name}" |
| Card errors | the API's 409 text verbatim · "Could not confirm the suggestion {name}. Try again." · "Could not reject the suggestion {name}. Try again." |
| Not configured alert | heading "Suggestions are not available"; message "Suggestions need an AI model, and none is configured. You can still create groups by hand."; button "Create alias group" |
| Unavailable alert | heading "No suggestions this time"; message "The AI model did not respond. Try again later."; button "Try again" |
| Invalid response alert | heading "No suggestions this time"; message "The AI model gave an answer that could not be used. Try again."; button "Try again" |
| Suggest request failed | heading "No suggestions this time"; message "The ReqMapper API did not respond. Check that it is running, then try again."; button "Try again" |
| Skills heading | Skills in the pool |
| Skills explanation | Holders count every team member with the skill, at any proficiency. A confirmed alias group is counted once, with all its aliases. |
| Skills list label (visually hidden, via the `h3`) | Skills in the pool |
| Row holders | 1 holder · {n} holders · 0 holders |
| Group row alias line | Alias group. Also counts: {aliases, comma-separated} |
| Group row buttons | Edit · Delete; accessible names "Edit alias group {name}", "Delete alias group {name}" |
| Skills empty | heading "No skills yet"; message "Skills appear here when team members have them." |
| Status: suggested | The assistant suggested 1 alias group. Review it under Alias suggestions to review. · The assistant suggested {n} alias groups. Review them under Alias suggestions to review. |
| Status: none, `consideredSkillCount` 0 | No new suggestions. Every skill is already in a confirmed group or waiting for your review. |
| Status: none, `consideredSkillCount` 1 or more | No new suggestions for the 1 skill not yet in a group. · No new suggestions for the {consideredSkillCount} skills not yet in a group. |
| Status suffix when `discardedGroupCount` > 0 | " 1 suggestion was left out because it repeated or overlapped an existing group." · " {n} suggestions were left out because they repeated or overlapped existing groups." (one general sentence for every cause, S5) |
| Status: confirmed | Confirmed the alias group {name}. Skill counts are updated. |
| Status: rejected | Rejected the suggestion {name}. It will not be suggested again. |
| Status: created | Created the alias group {name}. Skill counts are updated. |
| Status: edited (suggestion) | Saved changes to the suggestion {name}. |
| Status: edited (confirmed group) | Saved changes to the alias group {name}. Skill counts are updated. |
| Status: deleted | Deleted the alias group {name}. Its skills are counted separately again. |
| Status: already handled | This suggestion was already handled. The list is up to date. |
| Status: gone | This alias group no longer exists. |
| Status: delete 404 | The alias group {name} was already deleted. |

`{name}` is the `canonicalName` of the API response where there is one (confirm, reject, create,
edit), otherwise the name as it was listed.

#### 8.5.2 Suggestion run, step by step (the demo)

1. Seeded team (§5.1): the skills list shows `.NET` 1 holder (Priya Nair), `ASP.NET Core`
   1 holder, `C#` 3 holders, as `PoolSkill.holderCount` returns them.
2. **Suggest aliases**: button busy, progress label announced. Pending suggestions stay and are
   not sent again (U3).
3. 200: the store reloads; a card ".NET · Same skill as: C#, ASP.NET Core" appears; status "The
   assistant suggested 1 alias group. …". Counts are unchanged (AC1).
4. Optional **Edit**: change the main name or aliases, Save; the card shows the edited values and
   is still Suggested (AC7).
5. **Confirm**: on 200 the store reloads `GET /skills` and the groups; the skills list shows
   `.NET` 3 holders (Rahul Mehta, Tomás García, Priya Nair) with "Also counts: C#, ASP.NET Core";
   the `C#` and `ASP.NET Core` rows are gone; status "Confirmed the alias group .NET. Skill counts
   are updated." (AC2).
6. Without an AI model, step 2 shows the not-configured alert; **Create alias group** with main
   name `.NET` and aliases `C#`, `ASP.NET Core` gives the same result as step 5 (AC6, AC10).

If the model names the group `C#` instead of `.NET`, the presenter uses Edit before Confirm.

#### 8.5.3 Alias group form (dialog on `/resource-pool`, opened by `resource-pool-page`)

**Wide and medium** (`--size-dialog-md`)

```
+------------------------------------------------------------+
| h2 Create alias group   (edit: "Edit suggestion {name}" /  |
|                          "Edit alias group {name}")        |
+------------------------------------------------------------+  <- body scrolls
| Create: A group you create here is confirmed at once and   |
| counts straight away.                                      |
| Edit suggestion: Saving keeps it as a suggestion. Confirm  |
| it afterwards to make it count.                            |
|                                                            |
| +-- error summary (only after a failed Save) ------------+ |
| | (!) The alias group was not saved                      | |
| |   - 'C#' is already in the confirmed group '.NET'.     | |
| |   - Alias 2: <API message>                             | |
| +--------------------------------------------------------+ |
|                                                            |
| Main skill name                                            |
| The name the skills list and planning show for the group.  |
| [ .NET                                 ]                   |
|                                                            |
| Same skill as (fieldset legend)                            |
| Skill names that mean the same as the main name.           |
| (group error, e.g. too many aliases)                       |
|  Alias 1 (row legend)                                      |
|  Skill name                                                |
|  [ C#                              ]          [Remove]     |
|  Alias 2                                                   |
|  Skill name                                                |
|  Error: <API message, e.g. duplicate>                      |
|  [ ASP.NET Core                    ]          [Remove]     |
|  [Add alias]                                               |
+------------------------------------------------------------+
|                       [Cancel]  [Create group | Save]      |
+------------------------------------------------------------+
```

**Narrow (< 600 px)**: full screen (dialog pattern). Each alias row: Skill name full width, then
Remove on its own line, left-aligned. Cancel and the primary button share the footer at equal
width, Cancel first.

**Regions** (reading order): header (title); body: intro line, error summary (when present),
Main skill name, the "Same skill as" fieldset with alias rows and Add alias; footer: Cancel,
primary button.

**Fields**

| Field | Control | Starts with (create) | Starts with (edit) | Sent as |
|---|---|---|---|---|
| Main skill name | text field, `autocomplete="off"`, `spellcheck="false"`, `list` = the pool skill names `<datalist>` | empty | `SkillAliasGroup.canonicalName` | `canonicalName`, as typed |
| Alias row *n*: Skill name | text field, same attributes and `<datalist>` | one empty row | `SkillAliasGroup.aliases[n-1]`, in order | `aliases[n-1]`, as typed |

The `<datalist>` lists `PoolSkill.name` and every entry of `PoolSkill.aliases` from the loaded
skills, so the user can pick an existing spelling (recognition over recall); free text is still
allowed, because a main name may be new (plan §2). Every row is sent, including empty ones, so the
API reports them. The UI makes **no** checks: no trimming, no duplicate check, no limit on rows,
no overlap check. The API reports too many aliases, duplicates and overlap, and the form shows
that error as returned. It states no alias limit anywhere, in hints or copy (S3).

**Mapping API errors to fields** (keys camelCase, plan §3; index *i* is 0-based, row *i + 1*):

| `errors` key / case | Shown under | Summary item |
|---|---|---|
| `canonicalName` | Main skill name | {message} |
| `aliases` | "Same skill as" legend (group error) | {message} |
| `aliases[i]` | alias row *i + 1*, Skill name | Alias {i + 1}: {message} |
| any other key | nowhere else | {message}, plain text |
| 409 `SkillAlreadyInConfirmedGroup` or `RejectedGroupNotEditable` | nowhere else (no field key) | the API text, plain text |

Several messages for one key are shown on separate lines in the API's order. Summary order: Main
skill name, aliases group, rows in order, other items, then a 409 item.

**States**

| State | When | What is shown |
|---|---|---|
| Open, clean | just opened | fields as in the table, no errors |
| Saving | request in flight | primary button busy ("Saving…", `aria-disabled`); Save, Cancel and Escape ignored until the answer |
| Invalid (400) | ValidationProblem | error summary and field messages; nothing saved (AC5 limits and duplicates) |
| Conflict (409) | overlap with a confirmed group, or a rejected group | error summary with the API text; draft kept (AC5) |
| Request failed | network, 5xx, 400 without `errors` | summary with the §8.4 message; draft kept |
| Group gone (404 on edit) | `PUT` returned 404 | body replaced by "This alias group no longer exists, so your changes were not saved."; footer has one primary button "Close" |
| Saved | 201 / 200 | dialog closes; store reloads; status message (§8.5.1) |

**Interactions**

| Action | Visible result | Output / store method |
|---|---|---|
| Type in a field with an error | its error disappears (summary stays until the next Save) | `fieldEdited(key)` → page clears that key |
| Add alias | new empty row at the end; focus on its Skill name | internal (rows `model()`) |
| Remove (row *n*) | row removed, rows renumbered, all row errors from the API cleared | internal |
| Save / Create group (button, or Enter in a text field; native `<form>`) | request sent | `submitted(request)` → `createAliasGroup` (create) / `updateAliasGroup(id, …)` (edit) |
| Cancel or Escape | dialog closes, draft discarded without a prompt (Q4 rule) | `cancelled` |
| Close (group gone) | dialog closes, store reloads | `cancelled` → `loadSkillsAndAliasGroups()` |

**Keyboard and focus**

- **On open**: focus on Main skill name.
- **Tab order**: (error summary and its items, when shown) → Main skill name → per row: Skill
  name, Remove → Add alias → Cancel → primary button.
- **Keys**: Enter in a text field submits (when the datalist popup is open, the browser uses Enter
  to pick an option first); Escape cancels (ignored while saving; when the datalist popup is open,
  the first Escape closes the popup, native behaviour).
- **After Add alias**: the new row's Skill name. **After Remove row *n***: the Skill name of the
  row now numbered *n*; else the new last row; if none are left, Add alias.
- **After a failed Save**: focus on the error summary; items with a field move focus to it.
- **Group gone**: focus on Close. **After close**: §8.5.1.

**Copy**

| Element | Text |
|---|---|
| Title | Create alias group · Edit suggestion {canonicalName} · Edit alias group {canonicalName} (the name when the dialog opened) |
| Intro (create) | A group you create here is confirmed at once and counts straight away. |
| Intro (edit suggestion) | Saving keeps it as a suggestion. Confirm it afterwards to make it count. |
| Intro (edit confirmed group) | Changes count straight away. |
| Main name label and hint | Main skill name · The name the skills list and planning show for the group. |
| Aliases legend and hint | Same skill as · Skill names that mean the same as the main name. |
| Row legend, label | Alias {n} · Skill name |
| Remove button | Remove (accessible name "Remove alias {n}") |
| Add row button | Add alias |
| Buttons | Cancel · Create group (create) / Save (edit) · busy: Saving… |
| Error summary heading | The alias group was not saved |
| Error prefix (visually hidden) | Error: |
| Request failed | Could not save the alias group. Your changes are still here; try Save again. If it keeps failing, check that the ReqMapper API is running. |
| Group gone | This alias group no longer exists, so your changes were not saved. |
| Group gone button | Close |

#### 8.5.4 Delete alias group (confirm dialog on `/resource-pool`)

```
+------------------------------------------+
| h2 Delete the alias group .NET?          |
+------------------------------------------+
| C# and ASP.NET Core will be counted as   |
| separate skills again. Team members keep |
| their skills.                            |
| (error, only after a failure)            |
+------------------------------------------+
|                    [Cancel]  [ Delete ]  |
+------------------------------------------+
```

`rm-confirm-dialog` (shared), as in §5.3: confirm label "Delete", busy label "Deleting…", initial
focus on **Cancel**, Escape cancels, failure in `role="alert"` and focus stays on Delete.

| Element | Text |
|---|---|
| Title | Delete the alias group {canonicalName}? |
| Message | {aliases, joined with ", " and a final " and "} will be counted as separate skills again. Team members keep their skills. |
| Buttons | Cancel · Delete · busy: Deleting… |
| Failure | Could not delete the alias group {canonicalName}. Try again. |

| State | When | What is shown |
|---|---|---|
| Open | Delete pressed on a group row | the wireframe |
| Deleting | `DELETE` in flight | Delete busy; Cancel and Escape ignored |
| Failed | network / 5xx | error line; both buttons active |
| Done | 204 or 404 | dialog closes; store reloads; status and focus as in §8.5.1 (AC10: counts fall back) |

#### 8.5.5 Accessibility notes (WCAG 2.2 AA)

- **Structure**: `h1` Resource pool → `h2` Skills and aliases → `h3` Alias suggestions to review
  (cards `h4`) and `h3` Skills in the pool → `h2` Team members (S1). Error and empty states sit
  under these headings: the load-failed error state ("Could not load skills and aliases") is an
  `h3`; "No skills yet" and the suggest alert are `h4`, under the `h3` "Skills in the pool" and
  "Alias suggestions to review" respectively. The Team members error and empty states are `h3`. The section is a
  `<section aria-labelledby>` its `h2`. Cards and skills rows are `<ul role="list">` items; each
  list is labelled by its `h3` (`aria-labelledby`).
- **Labels**: every text field has a visible `<label>`; repeated "Skill name" labels get context
  from the row's `<fieldset>` legend "Alias {n}" inside the "Same skill as" fieldset. Row and card
  buttons have accessible names that start with their visible text (2.5.3).
- **Colour never the only signal** (1.4.1): a confirmed group is identified by the visible text
  "Alias group. Also counts: …"; a suggestion by its region heading; errors by text with
  "Error:". No status colour is introduced.
- **Contrast**: only existing token pairs (text ≥ 7.5:1 on `--color-surface` for muted text;
  danger text 6.5:1; borders 4.6:1).
- **Focus** (2.4.7, 2.4.11): global focus ring; dialog header and footer outside the scroll area;
  focus is never moved to an element removed by a reload (rules in §8.5.1).
- **Target size** (2.5.8): section actions 40 px high; card and row actions compact (32 px);
  Remove at least 32 × 32 px.
- **Status messages** (4.1.3): progress through the section `role="status"`, outcomes through
  the page `role="status"`, failures through `role="alert"`. Both status containers exist from
  the first render and stay rendered, visually hidden, while empty.
- **No hover-only content**: alias names are always visible text; nothing appears on hover.
- **Reflow** (1.4.10): narrow layout works at 320 px; long alias lists wrap.
- **Motion**: the suggesting spinner stops under `prefers-reduced-motion`; its text says what is
  happening.

### 8.6 Acceptance checklist (Day 2)

Each item can be checked by reading templates, SCSS and TypeScript (`ux-review`) or by a
DOM-level test (test-engineer). Layout items are judged from code. AC numbers are the plan's
(§5 table).

**Skills panel**

- [ ] Loading: "Loading skills and aliases…" renders inside a section `role="status"` element
      that exists before loading starts; the member list loads independently.
- [ ] Error: when `GET skills` or `GET skill-alias-groups` fails, an `role="alert"` panel with
      "Could not load skills and aliases", the message and "Try again" renders; Try again calls
      `loadSkillsAndAliasGroups()`; the member list still renders.
- [ ] Empty: with `skills: []`, "No skills yet" and its message render; Suggest aliases and Create
      alias group are present.
- [ ] Group totals (U4): a `PoolSkill` with `aliasGroupId` renders one row with its `name`,
      "Alias group. Also counts: {aliases}", "{holderCount} holders", Edit and Delete; a skill
      with `aliasGroupId: null` renders name and holders only. No per-alias count renders.
- [ ] AC2 (demo): with the seeded data after confirming ".NET ≈ C#, ASP.NET Core", the list shows
      ".NET" with "3 holders" and no separate "C#" or "ASP.NET Core" row; before confirming, ".NET"
      shows "1 holder".
- [ ] AC9: rows render in the order of `PoolSkillsResponse.skills`; no component sorts, filters or
      sums skills.
- [ ] AC8: skill names render exactly as returned; no file under `features/resource-pool/`
      (outside specs) trims, lower-cases or compares skill names.
- [ ] Holder counts come only from `PoolSkill.holderCount`; no template or TypeScript computes a
      count.

**Alias suggestions**

- [ ] U2 / AC4: groups with `status` `Rejected` never render; `Confirmed` groups render only in
      the skills panel; one card per `Suggested` group, in API order.
- [ ] AC4: a Suggested group changes no row of the skills panel (rows come only from
      `GET /skills`).
- [ ] No suggestions: the "No suggestions to review." text renders.
- [ ] AC1: Suggest aliases sends `POST /api/resource-pool/skill-alias-groups/suggestions`; while
      in flight it shows "Suggesting…" with `aria-disabled="true"` and the progress label renders in
      the section status region; on 200 the store reloads skills and groups, new cards render and
      the status message names the number of suggestions; counts are unchanged.
- [ ] U3: existing cards stay rendered and usable while suggesting and after a new run.
- [ ] Zero suggestions: with `createdGroups: []`, the status reads the
      `consideredSkillCount` 0 text or the "for the {n} skills" text; with
      `discardedGroupCount` > 0 the suffix is added.
- [ ] AC6: a 503 with `code` `SkillAliases.LlmNotConfigured` renders "Suggestions are not
      available", the plan's message and a "Create alias group" button that opens the form; the
      skills panel and manual create still work.
- [ ] 503 `LlmUnavailable`, `InvalidModelResponse`, an unknown code and a network failure each
      render their heading, message and "Try again"; the text is chosen from `extensions.code`,
      not from `detail`.
- [ ] Confirm, Edit and Reject render on every card with accessible names "{Verb} alias group
      {name}"; Confirm and Reject show their busy labels while in flight.
- [ ] AC5: a 409 `SkillAlreadyInConfirmedGroup` on confirm renders the API text in an inline alert
      (`role="alert"`, "Error:" prefix) under that card; the card stays.
- [ ] 409 `NotSuggested` and 404 on confirm or reject reload the store and show their status text.
- [ ] Focus after a successful Confirm or Reject moves to the next card's Confirm, the previous
      card's Confirm, or the suggestions `h3`, as specified.

**Alias group form**

- [ ] Native `<dialog>` with `showModal()`, labelled by its `h2`; focus starts on Main skill name.
- [ ] Create (AC10): one empty alias row; "Create group" sends `POST` with `canonicalName` and
      `aliases` as typed; on 201 the dialog closes, the store reloads, the group row shows its
      total, status "Created the alias group {name}. Skill counts are updated.", focus on Create
      alias group.
- [ ] Edit suggestion (AC7): starts with the group's values; Save sends `PUT`; the card shows the
      edited values and stays a suggestion; a later Confirm keeps them.
- [ ] Edit confirmed group (AC10): Save sends `PUT`; counts update after the reload; focus returns
      to that row's Edit.
- [ ] `errors.canonicalName`, `errors.aliases` and `errors["aliases[i]"]` render under Main skill
      name, the "Same skill as" legend and row *i + 1* ("Alias {i + 1}: …" in the summary).
- [ ] AC5: a 409 overlap on create or edit renders the API text as a plain summary item; the draft
      is kept.
- [ ] Too many aliases (more than 20) and duplicates are reported only by the API; no file under
      `features/resource-pool/` (outside specs) contains the literal 20 or a duplicate check.
- [ ] 404 on edit renders "This alias group no longer exists, so your changes were not saved." and
      Close; Close reloads and focuses "Skills in the pool".
- [ ] While saving, the primary button shows "Saving…" with `aria-disabled="true"`; Cancel and
      Escape do nothing.
- [ ] Every field with an error has `aria-invalid="true"` and `aria-describedby` its hint and
      error; after a failed Save focus is on the error summary.
- [ ] Add alias and Remove behave and move focus as specified; Remove clears API row errors.

**Delete confirm**

- [ ] Title "Delete the alias group {name}?", message naming the aliases, focus on Cancel; Cancel
      returns focus to the row's Delete.
- [ ] AC10: Delete sends `DELETE`; on 204 the store reloads, the alias rows are back as ungrouped
      rows, status "Deleted the alias group {name}. …", focus on "Skills in the pool".
- [ ] Network / 5xx shows the failure in `role="alert"`; 404 closes, reloads and shows "The alias
      group {name} was already deleted."

**Across the section**

- [ ] Store: after every successful create, update, delete, confirm, reject and suggest, the store
      calls `GET /skills` and `GET /skill-alias-groups` again. After a member change the section
      reloads `GET /skills`; groups are reloaded only after a group change.
- [ ] The whole task (suggest, review, confirm, edit, reject, create, delete, recover) can be done
      with the keyboard alone, in the tab order of §8.5.1.
- [ ] Every status (confirmed group, error, not configured) is shown as text; no new colour token.
- [ ] Layout: SCSS has the wide two-column grid (suggestions left, skills right), stacked regions
      below 1024 px, full-width section actions and equal-width card and row buttons below 600 px;
      the form dialog is full screen below 600 px.
- [ ] All copy matches §8.4 and §8.5 exactly.

AC3 (proficiency through a group) has no UI of its own: the panel counts at any proficiency, and
the Day 4 planning screens show its effect.

### 8.7 Decisions settled (2026-11-28)

No open questions remain for §8.

- **S1 Heading outline** (user). The Day 1 member list sits in a `section` with the `h2` "Team
  members"; member names become `h3`. This changes the Day 1 checklist item "Populated (AC 1)"
  in §6 (`h2` name to `h3` name). The other Day 1 mentions of member `h2` (§5.1 wireframes,
  §5.4 "Structure", the same-name checklist item) now say `h3` too; frontend-dev builds to this
  decision.
- **S2 Edit then confirm** (user). Editing a suggestion is Save only; it stays Suggested. The
  card's Confirm is a separate click. There is no "Save and confirm" button.
- **S3 Alias limit** (scrum-master, from the plan contract). The form shows no 20-alias limit;
  the API error is shown as returned.
- **S4 Reload after member changes** (user). After a member change the section reloads
  `GET /skills`; groups are reloaded only after a group change. Skill counts stay current.
- **S5 Discarded count wording** (scrum-master). `discardedGroupCount` uses one general sentence
  for every cause, as specified in the copy table.
- **S6 409 text** (scrum-master, from the plan contract). 409 messages are shown verbatim from
  ProblemDetails `detail`, matching the plan's §3 error table.
- **S7 Reject without confirmation** (user). Reject has no confirmation dialog. It acts at once;
  the status says the suggestion will not be suggested again, and the same group can still be
  created by hand.

## 9. Years of experience (Draft, Gate 1, 2026-12-10)

Backlog item "Years of experience in matching"; contract in the
[plan §3](../plans/years-of-experience.md#3-contracts); allocator rule in
[ADR 0058](../adr/0058-years-of-experience-as-an-allocator-tie-break.md). Same user (delivery
manager, Q1), same page, same dialog; no new route, state or store method.

**Job**: "When I know how long someone has worked, overall and in a skill, I want to record it, so
that planning gives tied work to the less experienced person and keeps veterans free." Blank
means "not recorded" and is always allowed.

### 9.1 Member list changes (§5.1)

**Wide and medium (table)**: a new column after Hours per week.

```
| Name            Hours per week   Years   Skills                                    (hdr) |
|----------------------------------------------------------------------------------------|
| Priya Nair                  40       7   [.NET 4 · 6 yrs][C# 4 · 6 yrs]                 |
|                                          [Azure 3 · 3 yrs][SQL Server 3]   Edit Delete  |
| Arjun Rao                   40       —   [.NET 4][C# 4][Azure 3]            Edit Delete  |
```

**Narrow (cards)**: one line under the hours line.

```
| h3 Priya Nair             |
| 40 h per week             |
| 7 years of experience     |      (or "Experience not recorded")
| [.NET 4 · 6 yrs][C# 4 ... |
```

| On screen | Source |
|---|---|
| Years cell / narrow line | `TeamMember.yearsOfExperience` (`number \| null`) |
| Chip years segment | `MemberSkill.yearsOfExperience` (`number \| null`); no segment when `null` |
| Form hints, stepper bounds | `TeamMemberRules.minimumYearsOfExperience`, `TeamMemberRules.maximumYearsOfExperience` |

- **Not recorded** in the table: an em dash "—" with `aria-hidden="true"` plus visually hidden
  text "Not recorded", so a screen reader never says "dash". The dash is muted text
  (`--color-text-muted`); the meaning is in the text, not the colour.
- **Column**: header "Years", right-aligned, `--font-numeric`, width `5rem` (wide) and `4rem`
  (medium). Values are whole numbers shown as sent.
- **Skill chip** (shared pattern change, [design system](design-system.md#skill-chip)): optional
  `years` input. Visible "· {n} yrs" ("1 yr") after the proficiency badge, in
  `--color-text-muted`; accessible text "{skill}, proficiency {p}, {n} years" ("1 year").
  `null` renders the chip exactly as today.
- **Intro line 3** (populated state only): "Years of experience break ties in planning: of
  equally qualified people, the one with fewer years gets the task. A dash means not recorded."

### 9.2 Form changes (§5.2)

```
| Fields marked (optional) can be left blank.                 |
| Name                                                         |
| [______________________________________]                     |
| Weekly capacity (hours)                                      |
| [ −  40  + ]                                                 |
| Total years of experience (optional)                         |
| Whole years from 0 to 50. Leave blank if not known.          |
| Error: Years of experience must be a whole number from 0 ... |
| [ −  8  + ]                                                  |
| Skills (legend)                                              |
| Proficiency: 1 is the lowest, 5 the highest. Years in a      |
| skill cannot be more than the total years.                   |
|  Skill 1                                                     |
|  Name                 Proficiency   Years (optional)         |
|  [ .NET          ]    [ 4    v ]    [ −  5  + ]    [Remove]  |
|  Error: Years in this skill cannot be more than the ...      |
|  [Add skill]                                                 |
```

| Field | Control | Starts with (add / edit) | Sent as |
|---|---|---|---|
| Total years of experience (optional) | `rm-number-field`, `inputMode="numeric"`, `chars` 2, `min` = `minimumYearsOfExperience`, `max` = `maximumYearsOfExperience`, `step` 1 | empty / `TeamMember.yearsOfExperience` (`null` → empty) | `yearsOfExperience`: the whole number typed, or `null` when blank (always sent) |
| Skill row *n*: Years (optional) | same control, inside the row after Proficiency | empty / `skills[n-1].yearsOfExperience` | `skills[n-1].yearsOfExperience`, number or `null` |

**UI shape checks** (added to §5.2's table; blank is valid):

| Field | Problem | Message |
|---|---|---|
| Total years, skill years | not a whole number ("5.5", "five", "1e2") | Enter whole years, for example 5. |

"-1" and "51" are whole numbers, so they are sent and the API reports the range (AC 4). The UI
does not compare a skill's years with the total: the API does (AC 3).

**API errors** (shown verbatim; text from the plan's §3):

| `errors` key | Shown under | Summary item |
|---|---|---|
| `yearsOfExperience` | Total years of experience | {message} |
| `skills[i].yearsOfExperience` | row *i + 1*, Years | Skill {i + 1}: {message} |

Summary order: Name, capacity, total years, Skills group, then per row Name, Proficiency, Years.
Editing the total does not clear a row's "more than the total" error; it clears on the next Save
(same rule as every field: only the edited field's error is cleared).

**Keyboard and focus**: Name → Weekly capacity → Total years of experience → per row: Name,
Proficiency, Years, Remove → Add skill → Cancel → Save. Stepper buttons stay out of the tab order
(shared number field); ArrowUp/ArrowDown step by 1 within the rules' bounds. On an empty field
the first step follows the shared number field's rule. A summary item moves focus to its field.

**Responsive**: wide and medium, a row is a grid `1fr 8rem 7rem auto` (Name, Proficiency, Years,
Remove) with `--space-3` gaps. Narrow (< 600 px): Name full width; Proficiency and Years share the
next line at equal width; Remove on its own line, start-aligned. Nothing scrolls sideways at
320 px.

**Accessibility**: each Years field has a visible label inside the row fieldset ("Skill {n}"
legend gives context); hint and error are linked by `aria-describedby` (shared field shell);
"(optional)" is part of the visible label, so required/optional is never colour or a symbol
alone; stepper targets stay at least 24 px (2.5.8).

### 9.3 Copy

| Element | Text |
|---|---|
| Form intro (replaces "All fields are required.") | Fields marked (optional) can be left blank. |
| Total label | Total years of experience (optional) |
| Total hint | Whole years from {minimumYearsOfExperience} to {maximumYearsOfExperience}. Leave blank if not known. |
| Skills hint (appended sentence) | Years in a skill cannot be more than the total years. |
| Row label | Years (optional) |
| Shape message | Enter whole years, for example 5. |
| API range message (reference) | Years of experience must be a whole number from 0 to {max}. |
| API skill-above-total message (reference) | Years in this skill cannot be more than the member's total years of experience ({total}). |
| Table header | Years |
| Table caption (hidden) | Team members with weekly hours, years of experience and skills |
| Not recorded (table) | — (hidden text "Not recorded") |
| Narrow line | {n} years of experience · 1 year of experience · Experience not recorded |
| Chip | visible "· {n} yrs" / "· 1 yr"; hidden ", {n} years" / ", 1 year" |
| Intro line 3 | Years of experience break ties in planning: of equally qualified people, the one with fewer years gets the task. A dash means not recorded. |

### 9.4 Acceptance checklist (§9)

- [ ] Form: Total years field after Weekly capacity and a Years field in every skill row, each with
      the "(optional)" label; hints from `TeamMemberRules`, no literal 0 or 50 in
      `features/resource-pool/` or `shared/` (outside specs).
- [ ] Form: blank years are sent as `null`; "8" is sent as `8`; "5.5" shows the shape message and
      sends nothing; "-1" and "51" are sent.
- [ ] Form: `errors.yearsOfExperience` and `errors["skills[i].yearsOfExperience"]` show under
      their fields and in the summary in the order above; edit mode pre-fills both from the member.
- [ ] Form: tab order as in §9.2; Remove row clears row errors including years.
- [ ] List: table has the "Years" column (right-aligned, `--font-numeric`); `null` renders the
      hidden "Not recorded" text and an `aria-hidden` dash; the narrow card shows the years line.
- [ ] Chip: `years` input renders "· {n} yrs" and accessible ", {n} years"; `null` renders today's
      chip; singular "1 yr" / "1 year".
- [ ] Layout: row grid and narrow stacking as in §9.2; nothing scrolls sideways at 320 px; the
      layout audit passes on the Resource pool page and dialog.
