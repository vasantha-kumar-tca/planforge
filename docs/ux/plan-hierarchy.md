# UX spec: Plan tab as an epic → story → task hierarchy

- **Status**: Draft for Gate 1 (2026-12-02). **Redesign v2 (2026-12-03, draft)**: details move
  from the side panel into a modal dialog, epics and stories lose their people lists, the tree
  gets new columns per width. Where this file and [Redesign v2](#redesign-v2-plan-tab-details-dialog-and-tree)
  disagree, Redesign v2 wins; superseded parts carry a "Superseded by v2" note.
- **Plan**: Plan hierarchy (epics, stories, tasks); contract in the backend plan's §3, written in
  parallel by solution-architect. §9 lists every field these screens need, for reconciliation.
- **Module**: Guided Planning Wizard, checkpoint 2 (the plan).
- **Builds on**: [redesign.md](redesign.md) §4 (layout, one scroll root, details panel), §5
  (visual rules), §6.5 (run states, copy and action bar of the Plan tab, which stay). Visual
  direction: [D · Meridian Violet](visual-directions/redesign-d-meridian-violet.html), font
  Source Sans 3 only. No new HTML preview: every surface reuses a pattern the preview already
  shows, except the bar chart, which §10 specifies.

## 1. Users and jobs

| Role | Job | Source |
|---|---|---|
| Delivery manager | Read the plan as epics and stories, see who owns and who does the work, find unassigned work and skill gaps, fix an estimate | [Blueprint](../product/blueprint.md) §2, §7; redesign.md §1 |

- "When I walk a sponsor through the plan, I want to see it as epics and stories with hours and
  owners, so I can explain scope and staffing at the right level."
- "When I prepare staffing, I want to filter to unassigned work or skill gaps, so I can see what
  needs a person or a hire."
- "When someone asks 'how loaded is Asha?', I want to filter to her and see her tasks and load
  against capacity, so I can answer in the meeting."
- "When an estimate is wrong, I want to change it on the task and see the epic and story totals
  update, so the plan stays honest."

Open question 1 (§8): whether a solution architect also uses this tab. The design has no
role-based UI, so it works either way.

## 2. Journey

```mermaid
flowchart LR
    B["Blueprint tab: Approve blueprint"] --> R["Plan tab: run panel (live progress)"]
    R -->|PlanReady| T["Plan · Breakdown view (tree grid)"]
    T -->|row, Enter| P["Details panel: epic, story or task"]
    P -->|Edit estimate| E["Inline estimate editor (task row)"]
    E -->|Save: new plan version| T
    T -->|filters| T
    T -->|view switch| C["Plan · Charts view"]
    C -->|view switch| T
    T -->|Start new run| B
```

Checkpoint 2: the user reviews plan version 1 here. The one change in this item is an estimate
edit on a task; every save creates a new plan version and the API recomputes allocation and all
roll-ups (`POST estimate-changes`). Reassigning, changing a story owner and re-planning are not in
this item.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Plan · Breakdown | `/projects/:projectId/plan` | `PlanTabPageComponent` (existing) | Tree grid of epics, stories, tasks with roll-ups |
| Plan · Charts | `/projects/:projectId/plan?view=charts` | same page | Hours by epic, people load, hours by layer, hours by skill |

One routed page; the view and the filters are query parameters, so Back, reload and a shared
link restore them: `view` (`charts`; absent = Breakdown), `q`, `assignee` (member ID), `layer`,
`status` (`unassigned` or `skillGap`). Changing a filter replaces the URL (`replaceUrl`), so Back
leaves the tab instead of stepping through every keystroke. Switching the view pushes a history
entry.

## 4. Errors and recovery

| Situation (API status / case) | What the user sees | What they can do |
|---|---|---|
| Run states before `PlanReady` (running, failed, legacy, no run) | As redesign.md §6.5 | As §6.5 |
| `GET plan-versions/latest` network or 5xx | Error state h3 "Could not load the plan", "The ReqMapper API did not respond. Check that it is running, then try again." | **Try again** |
| `404 Plans.NoPlanYet` while the run is `PlanReady` | Error state h3 "The plan could not be found.", "Refresh status to check the run." | **Refresh status** |
| Filter request fails (network, 5xx) | The previous result stays. The filter controls go back to the last applied values. Inline alert: "Could not apply the filters." | **Try again** (re-applies the requested filters) |
| Filter request `400` (for example a person deleted since the link was shared) | Filters are cleared and the whole plan loads. Inline alert: "These filters are no longer valid, so they were cleared." | Choose filters again |
| `POST estimate-changes` `400` | The API's message under the Hours field; focus stays in the field | Correct the value, Save |
| `POST estimate-changes` `409 Plans.VersionStale` | Latest version reloads. Alert: "The plan changed while you were editing. Your change was not saved. The latest version is shown." | Edit again |
| `POST estimate-changes` `404` task | Latest version reloads. Alert: "This task is no longer in the plan. The latest plan is shown." | Carry on |
| `POST estimate-changes` `404` project | Alert: "This project no longer exists. Your change was not saved." + link "Back to projects" (takes focus) | Back to projects |
| `POST estimate-changes` network or 5xx | "Could not save the estimate. Your value is still here. Try again." under the field | Save again |

## 5. Screens

### 5.1 Plan · Breakdown (`/projects/:projectId/plan`, `pages/plan-tab-page/`)

Wide, 1440 px, panel open on a story:

```
+ sidebar +-----------------------------------------------------------------------------------------+
|         | ← Projects  TalentFlow AI   16 weeks · 1 document                                  ✎    |
|         | (Documents 1) (Blueprint) [Plan]                                                         |
|         |-----------------------------------------------------------------------------------------|
|         | Plan  4 epics · 12 stories · 48 tasks · ⚠ 3 unassigned · ⚠ 2 skill gaps · 820 h estimated |
|         |                                                          [Breakdown | Charts]           |
|         | [Search ________] [Assignee: All people v] [Layer: All layers v] [Status: Any status v]    |
|         |   Clear filters                                                                          |
|         |-----------------------------------------------------------------------------------------|
|         | .content [data-scroll-root]                                   | Story details        [x] |
|         | Name                     Layer   People        Tasks Hours Status       |               |
|         | v E1 Candidate intake            Asha, Ben, Chen  14  260 h ⚠ 1 skill gap | S1.2 Upload CV |
|         |   v S1.1 Job posting API         Owner · Asha      5   96 h             | Epic           |
|         |       T1 Posting endpoint Backend Asha 24 h        24 h              ✎ ⋯| E1 Candidate…  |
|         |       T2 Posting form     Frontend Ben 16 h        16 h              ✎ ⋯| Owner  Ben     |
|         |   > S1.2 Upload CV  (selected) Owner · Ben       4   72 h ⚠ 1 skill gap | Tasks  4       |
|         | > E2 Interview scheduling        Dev, Asha       12  210 h ⚠ 2 unassigned| Hours  72 h …  |
|         |                                                                 |---------------|
|         |-----------------------------------------------------------------------------------------|
|         |   (below the tree, same scroll root)                                                     |
|         | People                                                                                   |
|         | Person            Hours             Utilisation                                          |
|         | Asha Rao          212 of 256 h      83%                                                  |
|         |-----------------------------------------------------------------------------------------|
|         | Plan actions                                                         [Start new run]     |
+---------+-----------------------------------------------------------------------------------------+
```

**Regions**, in reading order:

1. Project frame (header, route tabs): unchanged (redesign.md §6.2).
2. **Summary row** (fixed, outside the scroll root, L2). Line 1: h2 "Plan", the summary line, and
   at the end the **view switch** "Breakdown | Charts". Line 2: the **filter bar**. The filters
   sit here, not in the scroll root, so they never scroll away. "Expand all" and "Collapse all"
   are **not** here: they sit in the tree toolbar above the tree (§T1, 2026-12-08).
3. Error slot (fixed): inline alert per §4.
4. **Scroll root** (`.content[data-scroll-root]`, the one scroll area): the tree grid, with its
   sticky header row, then the **People table** below it, as built (h3 "People": Person, Hours
   "{assignedHours} of {availableHours} h", Utilisation "{utilisationPercent}%" or "No available
   hours" when `utilisationPercent` is null). It is not a second scroll area. The "Over capacity"
   text stays deferred: the API sends no over-capacity flag in this item. The table always shows
   the **whole plan** (`members[]`), even with filters on. The People load chart in the Charts
   view (§5.2) follows the filters and does not replace this table.
5. **Details panel** (redesign.md L3): a column from 1200 px, a sheet below. One panel; its title
   follows the selected row type. **Superseded by v2 (§V2.2)**: the details dialog replaces the
   panel at every width; the scroll root takes the full width.
6. Action bar (fixed): "Start new run", unchanged.

**Tree grid**

- Element: `<table role="treegrid" aria-label="Plan breakdown">` with `aria-describedby`
  pointing at the summary line. Rows are `role="row"` with `aria-level` (1 epic, 2 story, 3 task),
  `aria-setsize`, `aria-posinset`, and `aria-expanded` on epic and story rows. The first cell of a
  row is `role="rowheader"`, the others `role="gridcell"`. Explicit roles stay when rows become
  grid rows below 600 px.
- Columns, left to right. **Superseded by v2 (§V2.4)**: column set, widths, the People column
  and the epic and story cell content change; the ellipsis rule goes.

| Column | Epic row | Story row | Task row | Shown at |
|---|---|---|---|---|
| Name (row header) | chevron, id, title (weight 600) | chevron, id, title | id, title | all |
| Layer | empty | empty | `layer` | ≥ 1440 px |
| People | `people[].memberName` joined with ", " | "Owner · {owner.memberName}", or "No owner" | "{memberName} {hours} h" joined with ", ", or the unassigned reason text | ≥ 600 px |
| Tasks (right) | `rollup.taskCount` | `rollup.taskCount` | empty | ≥ 1440 px |
| Hours (right) | `rollup.estimatedHours` "{n} h" | `rollup.estimatedHours` "{n} h" | `estimatedHours` "{n} h" (inline editor here) | all |
| Status | gap chip from the roll-up counts (below) | same | "⚠ Skill gap", "⚠ Unassigned" or "Split" (as built) | all |
| Actions | More | More | pencil "Edit estimate for {id} {title}" and More | ≥ 600 px |

- **Status on epic and story rows**: one `rm-status-chip` (tone `gap`, ⚠ icon), shown only when a
  count is above 0. Text: "{skillGapTaskCount} skill gap(s)", "{unassignedTaskCount} unassigned",
  or both joined: "1 skill gap, 2 unassigned". Counts come from `rollup`; the UI only chooses the
  plural word. Column width 12 rem; the full text is also in the details panel.
- **Levels are not shown by colour.** Each level indents the Name cell by `--size-tree-indent`
  (24 px; 16 px below 600 px), carries its id ("E1", "S1.2", "T7", muted; the id is the key, from the API)
  and, for epics, weight 600. One row height (`--size-row-height`, 56 px) for every level.
- **Chevron**: a 32 × 32 icon button in the Name cell of epic and story rows, icon `chevron-right`
  when collapsed and `chevron-down` when expanded, accessible name "Expand {id} {title}" or
  "Collapse {id} {title}", `tabindex="-1"` (reached by arrow keys in cell mode, see Keyboard). A
  pointer click toggles only; it does not select the row.
- **Name click** (the rest of the row): selects the row and opens its details panel (same row-link
  button pattern as the built task table, `aria-expanded` and `aria-controls` the panel).
- **Context rows**: when filters are on, an epic or story kept only because a descendant matches
  is a context row: its name is in `--color-text-muted`, its People, Tasks, Hours and Status
  cells stay (with the filtered roll-ups, §5.4), and it carries visually hidden text
  "(context)" after the title. A row that matches is shown normally. The API says which rows are
  context (`isContext`); the UI decides no match.
- **Order**: as the API sends it. No column sorting in this item.

**Expand and collapse defaults**

- First load of a plan: epics expanded, stories collapsed. The user sees every epic and its
  stories, each with roll-ups and gap chips, on one or two screens.
- With any filter on: every epic and story in the filtered result is expanded, so every match is
  visible. The user can still collapse rows.
- Clearing the filters restores the expansion the user had before the first filter was applied.
- The expansion set is kept in the page's state for the session (per project), keyed by epic and
  story ID, and survives a new plan version after a save. Rows that no longer exist are dropped.
- "Expand all" expands every epic and story; "Collapse all" collapses every epic (stories keep
  their own state for when the epic opens again). Both are quiet text buttons in the tree toolbar
  (§T1) at every width; there is no "More view actions" menu any more.

**Components**

| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `plan-tab-page` | page (smart) | `PlanStore` (plan version, filters, chart series, loading and saving state), `PlanningRunStore`; query params | navigation, `replaceUrl` for filters |
| `plan-summary` | presentational, `features/projects/components/` (changed) | totals (`totals.*`), filtered count (`filter.matchedTaskCount`), `reloading` | none |
| `plan-view-switch` → shared `segmented-control` | presentational, `shared/ui/` (new pattern, §10) | options, current (`view`) | `changed` (view) |
| `plan-filter-bar` | presentational, `features/projects/components/` (new) | options (`filterOptions.people`, `filterOptions.layers`), applied values (`filter.*`), `busy`, `compact` (below 1200 px) | `filtersChanged` (partial filter), `cleared` (`expandAll` and `collapseAll` moved to `plan-tree-toolbar`, §T1). The compact "Filters ({n})" dialog (shared `Dialog`) is part of this component; there is no separate `plan-filters-dialog` component |
| `plan-tree-grid` | presentational, `features/projects/components/` (new; replaces `task-table` only) | rows (view model flattened from `epics[].stories[]`, looking each story's `taskIds` up in `tasks[]`, with level, id, title, roll-ups, `isContext`), expanded IDs, selected ID, editing task ID, `saving`, field error, `policy.maxTaskHours`, panel ID, `reloading` | `toggled` (epic or story ID), `detailsRequested` (node ID and type), `editStarted` (task ID), `editCancelled`, `estimateSaved` (`EstimateChangeRequest`) |
| `people-table` | presentational, `features/projects/components/` (existing, kept as built) | members (`members[]`: `memberName`, `assignedHours`, `availableHours`, `utilisationPercent`), `reloading` | none |
| `epic-details` | presentational (new) | epic (`epicId`, `title`, `description`, `rollup`, `people[]`, story count `stories.length`) | none |
| `story-details` | presentational (new) | story (`storyId`, `title`, `description`, `owner`, `rollup`, `people[]`), parent epic (`epicId`, `title`) | `epicRequested` (epic ID) |
| `task-details` | presentational (changed) | task (as built) plus parent story and epic (`storyId`, `epicId`, `title`) | `storyRequested`, `epicRequested` |
| `DetailsPanel`, `EmptyState`, `ErrorState`, `SkeletonRows`, `ActionBar`, `StatusChip`, `OverflowMenu`, `IconButton` | shared (existing) | as today | as today |

The page maps the API tree to row view models (flattening and visibility by the expansion set) in
a `computed()` in the store; that is presentation, not business logic. No component adds hours
or counts.

**States**

| State | When | What is shown |
|---|---|---|
| Run not plan-ready | Run states | Unchanged, redesign.md §6.5 (no filter bar, no view switch) |
| Loading | First read of the plan | Summary row shows h2 only; 6 skeleton rows at row height, label "Loading the plan…"; filter bar not shown |
| Updating | A filter change or a save is in flight | Rows stay, the grid has `aria-busy="true"`, the summary adds "Updating the plan…"; filters stay enabled (the latest request wins); the pencils and More are unavailable during a save |
| Error | §4 | Error state or inline alert per §4 |
| Empty plan | The plan has no epics | h3 "This plan has no tasks." and "Use Start new run below."; no filter bar; the People table still shows (or its own empty text "No people in the resource pool. Add people, then use Start new run.") |
| No match | Filters on, `filter.matchedTaskCount` is 0 | Summary keeps the plan totals and adds "Showing 0 of {taskCount} tasks". Body: empty state h3 "No tasks match these filters." and the button **Clear filters and show the whole plan**. The filter bar's own **Clear filters** button stays too (both do the same). Focus stays in the control the user changed; the live region announces the result |
| Populated | Plan read | The layout above: tree grid, then the People table |

The People table shows `members[]` as built; its states follow redesign.md §6.5 (empty text
above). The No match state replaces the tree body only; the People table stays.

**Interactions**

| User action | Visible result | Output / store method |
|---|---|---|
| Click a chevron, or Right/Left on a row | Row expands or collapses | `toggled` → page expansion set |
| Click a row name, or Enter on a row | Row selected (fill plus 3 px inset accent bar), panel opens with the type's details | `detailsRequested` → page `select(node)` |
| Pencil, More › Edit estimate, or panel footer Edit estimate (task) | Panel closes (if open); inline editor opens in the task's Hours cell | `editStarted` → `PlanStore.startEdit(taskId)` |
| Save in the editor | "Saving…"; the API returns the new version; every roll-up, chip, chart and the summary refresh from it | `estimateSaved` → `PlanStore.changeEstimate(taskId, hours, filters)` |
| Type in Search | After 300 ms without typing, the filtered plan loads | `filtersChanged` → `PlanStore.applyFilters()` |
| Change Assignee, Layer or Status | The filtered plan loads at once | same |
| Clear filters | All filters reset; the whole plan loads; previous expansion returns | `cleared` → `PlanStore.clearFilters()` |
| Expand all, Collapse all (tree toolbar, §T1) | All epics and stories expand, or all epics collapse | `expandAll`, `collapseAll` from `plan-tree-toolbar` → page → `PlanTreeStore` |
| View switch (Breakdown or Charts) | The details panel closes; the other view shows with the same filters. The switch pushes a history entry (`?view=charts`); filter changes use `replaceUrl` | `changed` → router `?view=charts` |
| Story or epic link in a details panel | That row is selected and its panel shows; its ancestors expand | `storyRequested`, `epicRequested` → page `select` |
| More › Open details (epic, story, task) | Same as Enter | menu item |
| Start new run | As built | `PlanningRunStore.startNewRun()` |

**Keyboard and focus** (WAI-ARIA APG treegrid, row-first navigation)

- Tab order: route tabs → view switch → Search → Assignee → Layer → Status → Clear filters (when
  shown) → (Gaps and risks, Suggestions) → Expand all → Collapse all (tree toolbar, §T1) →
  **tree grid (one tab stop)** →
  People table (static, no tab stop) → details panel (when a column) → Start new run.
- The grid uses a roving `tabindex`: exactly one row or cell has `tabindex="0"`. Tab enters the
  grid on the last focused row (the first row by default) and the next Tab leaves the grid.
- Row mode (a row has focus):
  - Down / Up: next / previous visible row. Home / End: first / last visible row.
  - Right: on a collapsed epic or story, expand; on an expanded one, move to its first child;
    on a task row, move into cell mode on the first focusable cell.
  - Left: on an expanded epic or story, collapse; otherwise move to the parent row.
  - Enter: open the row's details panel (focus moves to the panel's h3).
  - F2 on a task row: open the estimate editor (the same as the pencil). Listed in the grid's
    `aria-keyshortcuts="F2"` and in the pencil's tooltip "Edit estimate (F2)".
- Cell mode (a control inside a row has focus): Right / Left move across the row's focusable
  controls (chevron, name button, pencil, More); Escape or Left from the first control returns to
  row mode. Enter or Space activates the control. Ctrl+Right from row mode on an epic or story
  also enters cell mode, so their chevron and More are reachable.
- While the estimate editor is open, grid navigation pauses: Tab moves Hours field → Save →
  Cancel; Enter saves; Escape cancels and focus returns to the pencil.
- After a save: focus returns to the task row's pencil. If the task no longer matches the filters
  (for example it was unassigned and is now assigned, with Status = Unassigned), focus goes to its
  story row (a context row now, or gone: then its epic row; then the grid's first row), and the
  announcement adds "{id} no longer matches the filters."
- Panel: opening focuses its h3; Close or Escape returns focus to the row (row mode). Opening a
  story or epic from a panel link keeps focus in the panel (on the new h3).
- After "Clear filters" in the no-match state focus moves to the Search field.
- Live region (polite, one per page): "{n} tasks match." or "No tasks match these filters." after
  a filter result arrives; "Estimate saved. Now plan version {n}. Assignments were recalculated."
  after a save. Expanding and collapsing are not announced (`aria-expanded` changes are read).
- Focus is never hidden: `scroll-padding-top` on the scroll root equals the sticky header height
  plus 8 px (L6); a focused row scrolls into view with `block: nearest`.

**Responsive** (**superseded by v2, §V2.4 and §V2.5**: no panel column or sheet; tree columns
and the two-line row breakpoint change)

- **≥ 1920 px**: as 1440, panel 28 rem; Name column takes the free width, other columns keep
  their widths (Layer 9 rem, People 16 rem, Tasks 5 rem, Hours 6 rem, Status 12 rem, actions
  5.75 rem).
- **1440–1919 px**: all columns; panel a column.
- **1200–1439 px**: Layer and Tasks hidden (both in the panel); panel a column; filter bar
  inline.
- **1024–1199 px**: panel a right sheet; filter bar compact: Search, "Filters ({n})" (opens the
  filters dialog with Assignee, Layer, Status) and "Clear filters" when any is on. (No "More view
  actions" menu since §T1.)
- **600–1023 px**: as 1024–1199 with the rail sidebar. People column 11 rem.
- **< 600 px (390 px)**: see the wireframe below. Rows become two-line list rows
  (`--size-row-height-two-line`, 68 px): line 1 is the chevron (24 px visible, 32 px target), id
  and title, and the hours at the right; line 2, indented with the title, is the People text and
  the Status chip. Layer, Tasks and the actions column are hidden. Tapping a row opens the bottom
  sheet; **Edit estimate is in the task sheet's footer**. The summary is compact below 600 px, a 2 × 2 grid (B21):
  tasks, unassigned, skill gaps, hours; the epic and story counts are dropped at this width. The
  view switch sits in the summary row on its own line. The filter bar is below it: **Search stays
  in the filter bar at all widths** (the dialog holds Assignee, Layer and Status only), then
  "Filters ({n})" (and no ⋯ since §T1).

```
390 px
+------------------------------------+
| ☰  ReqMapper                       |
| ←  TalentFlow AI                ✎  |
| (Docs 1)(Blueprint)[Plan]          |
|------------------------------------|
| 48 tasks          ⚠ 3 unassigned   |
| ⚠ 2 skill gaps    820 h            |
| [Breakdown|Charts]                 |
| [Search ______] [Filters (1)] ⋯    |
|------------------------------------|
| v E1 Candidate intake       260 h  |
|   Asha, Ben, Chen  ⚠ 1 skill gap   |
|   > S1.1 Job posting API     96 h  |
|     Owner · Asha                   |
|   > S1.2 Upload CV           72 h  |
|     Owner · Ben    ⚠ 1 skill gap   |
| > E2 Interview scheduling   210 h  |
|   Dev, Asha     ⚠ 2 unassigned     |
|------------------------------------|
|                    [Start new run] |
+------------------------------------+
```

**Copy**

- h2 "Plan"; grid label "Plan breakdown"; columns "Name", "Layer", "People", "Tasks", "Hours",
  "Status", actions "Actions" (visually hidden).
- Summary: "{epicCount} epics · {storyCount} stories · {taskCount} tasks · ⚠ {unassignedTaskCount}
  unassigned · ⚠ {skillGapTaskCount} skill gaps · {estimatedHours} h estimated"; segments with a
  0 count for unassigned and skill gaps are left out; singular forms "1 epic", "1 story", "1 task",
  "1 skill gap". With filters on, it adds "· Showing {matchedTaskCount} of {taskCount} tasks".
- View switch: group label "Plan view"; options "Breakdown", "Charts".
- Filters: "Search" (placeholder none; hint for screen readers "Task, story or epic name or key"),
  "Assignee" (first option "All people"), "Layer" ("All layers"), "Status" ("Any status",
  "Unassigned", "Skill gap"), "Clear filters", "Filters" / "Filters ({n})" (n = number of filters
  on, counted by the UI from its own controls), dialog title "Filters", dialog button "Done".
- "Expand all", "Collapse all" (names and heading: §T1; "More view actions" is gone).
- Story People cell: "Owner · {name}", "No owner" (a story with no assigned task); deleted
  member: "Former member".
- Unassigned and skill gaps are separate counts; each task is exactly one of Assigned,
  Unassigned or Skill gap. "Unassigned" hours and counts exclude skill-gap tasks, so the two
  never add the same task twice.
- Row menus: epic and story "Open details"; task "Open details", "Edit estimate".
- Chevron: "Expand {id} {title}", "Collapse {id} {title}".
- No match: "No tasks match these filters." + "Clear filters and show the whole plan" (the filter
  bar keeps "Clear filters").
- Errors and save messages: §4.

### 5.2 Plan · Charts (`/projects/:projectId/plan?view=charts`, same page)

1440 px:

```
| Plan  4 epics · 12 stories · 48 tasks · ⚠ 3 unassigned · ⚠ 2 skill gaps · 820 h   [Breakdown|Charts] |
| [Search ____] [Assignee v] [Layer v] [Status v]  Clear filters                                     |
|----------------------------------------------------------------------------------------------------|
| .content [data-scroll-root]                                                                        |
| Hours by epic                     [Table view] | People load                        [Table view]     |
| ■ Assigned  ■ Unassigned  ▨ Skill gap          | ■ Assigned  │ Available                            |
| E1 Candidate intake                            | Asha Rao                                            |
| ████████████████▒▒▒▨▨▨              260 h      | ███████████████████│░░░░    212 of 256 h · 83%      |
| E2 Interview scheduling                        | Ben Ode                                             |
| ██████████████▒▒▒▒                  210 h      | █████████│░░░░░░░░░░        96 of 256 h · 38%       |
|------------------------------------------------+-----------------------------------------------------|
| Hours by layer                    [Table view] | Hours by skill                     [Table view]     |
| Backend  ██████████████▨▨            340 h     | Angular  ███████████              180 h             |
| Frontend █████████▒▒                 220 h     | .NET     ████████████▨▨           210 h             |
|----------------------------------------------------------------------------------------------------|
|                                                                              [Start new run]       |
```

**Regions**: summary row with the same view switch and filter bar (no Expand or Collapse
actions); the scroll root holds four charts in a grid: two columns from 1440 px, one column
below. No details panel in this view. Action bar unchanged.

**The four charts** (each a `<figure>` with a `<figcaption>` holding an h3, in this order):

1. **Hours by epic**: one horizontal stacked bar per epic, in API order. Segments: Assigned
   (`assignedHours`), Unassigned (`unassignedHours`), Skill gap (`skillGapHours`). Label above the
   bar: "{key} {label}" (`key` is the epic id, `label` the title); value after the bar: "{totalHours} h".
2. **People load**: one bar per person, in API order. The bar is `assignedHours`; a 2 px capacity
   marker sits at `availableHours`; the value text is "{assignedHours} of {availableHours} h ·
   {utilisationPercent}%", or "{assignedHours} h · No available hours" when
   `utilisationPercent` is null. "Over capacity" text is deferred with redesign §6.5: the API
   sends no flag in this item. **This chart does not replace the People table**,
   which stays on the Breakdown view (§5.1). Its table view has the columns Person, Assigned,
   Available and Utilisation.
3. **Hours by layer**: stacked bars per `layer`, segments as chart 1.
4. **Hours by skill**: stacked bars per required skill (`label`), segments as chart 1.

- **Driven by the filters**: the API returns the four series for the matching tasks only (§9.4).
  People load with an Assignee filter shows that person's hours from the matching tasks against
  their full available hours, as the API computes it. The People table in the Breakdown view is
  not part of the series and shows `members[]` as built.
- **Scale**: each chart's bars share one scale; a bar's length is its API value divided by the
  largest API value shown in that chart (`totalHours`, or for People load the larger of
  `assignedHours` and `availableHours`). This is drawing, not a plan number; the UI adds no
  hours.
- **Not colour alone**: every segment has a legend entry with text; Skill gap segments also
  carry a diagonal hatch; segments are separated by a 2 px `--color-surface` gap; the bar's total
  is printed as text; the table view has every number. Zero-hour segments are not drawn and not
  in the legend for that bar.
- **Accessible alternative**: each figure has a toggle button **"Table view"**
  (`aria-pressed`). Pressed: the bars are replaced by a data table (caption = the chart title,
  row header = the bar label, number columns right-aligned with `tabular-nums`: Assigned,
  Unassigned, Skill gap, Total, all "{n} h"). Not pressed: the bars are `aria-hidden="true"` and
  the same table is in the DOM **visually hidden**, so screen-reader users always get the table
  without pressing anything. Focus stays on the toggle after it is pressed. The choice is kept per
  chart for the session.
- **Implementation**: plain elements sized from API numbers, no chart package (none is approved;
  adding one needs an ADR). Reduced motion: no grow animation at all (bars render at their size).

**Components**

| Component | Kind | Inputs | Outputs |
|---|---|---|---|
| `hours-bar-chart` | presentational, `shared/ui/` (new pattern "Bar chart with table view", §10) | title, heading level, bars (label, segments `{assigned, unassigned, skillGap}`, total, all API numbers), legend labels, table view state | `tableViewChanged` (boolean) |
| `people-load-chart` | presentational, `features/projects/components/` (new; uses the shared bar and table parts) | people (`charts.peopleLoad[]`), table view state | `tableViewChanged` |

**States**

| State | When | What is shown |
|---|---|---|
| Loading | First read | The existing skeleton rows (shared `SkeletonRows`) labelled "Loading the charts…" |
| Updating | Filter change or save in flight | Bars stay; each figure `aria-busy="true"`; summary adds "Updating the plan…" |
| Error | §4 | Same alerts and error state as Breakdown |
| Empty plan | No tasks | "This plan has no tasks." + "Use Start new run below." (once, not per chart) |
| No match | `filter.matchedTaskCount` is 0 | One empty state for the view: "No tasks match these filters." + **Clear filters and show the whole plan**; the filter bar's **Clear filters** stays too |
| No people | `charts.peopleLoad` is empty | In the People load figure only: "No people in the resource pool. Add people, then use Start new run." |
| Populated | Data | Four charts |

**Interactions**: Table view toggles per chart; filters and the view switch as §5.1. Bars are not
interactive (no hover-only data: every value is printed or in the table).

**Keyboard and focus**: Tab order: view switch → filters → each chart's "Table view" toggle in
reading order → Start new run. In table view the tables are not focusable (static data). Switching
views keeps focus on the view switch and resets the scroll root to the top. The same live region
announces filter results.

**Responsive**: ≥ 1440 px two columns (each chart at most 48 rem wide); < 1440 px one column.
Below 600 px every bar label sits above its bar (as at all widths) and the value wraps under the
bar when it does not fit; bar height `--size-chart-bar` (24 px) at all widths.

**Copy**: "Hours by epic", "People load", "Hours by layer", "Hours by skill"; legend "Assigned",
"Unassigned", "Skill gap"; People legend "Assigned", "Available"; toggle "Table view"; table
columns "Epic" / "Person" / "Layer" / "Skill", "Assigned", "Unassigned", "Skill gap", "Total",
and for People "Assigned", "Available", "Utilisation"; "Loading the charts…".

### 5.3 Details panel by row type

> **Superseded by v2 (§V2.2, §V2.3).** The content moves into the details dialog; the epic People
> list and the story Assignees list are removed. Kept here for the history of the decision.

One panel (shared `DetailsPanel`), redesign.md L3. Head: h2 title by type. Body: h3 "{id}
{title}" (takes focus on open), then a definition list. Footer: only for tasks.

| | Epic | Story | Task |
|---|---|---|---|
| Panel title (h2) | "Epic details" | "Story details" | "Task details" (as built) |
| Under the h3 | `description` when the API sends it | `description` when sent | none |
| Facts | Stories `stories.length`; Tasks `rollup.taskCount`; Hours "{estimatedHours} h estimated · {assignedHours} h assigned · {unassignedHours} h unassigned · {skillGapHours} h skill gap"; Unassigned `rollup.unassignedTaskCount` (⚠ when > 0; excludes skill gaps); Skill gaps `rollup.skillGapTaskCount` (⚠ when > 0); People: list "{memberName} · {assignedHours} h" plus ", owns {ownedStoryCount} stories" when above 0, from `people[]` | Epic: button-link "{epic id} {epic title}"; Owner `owner.memberName` or "No owner"; Tasks; Hours (as epic); Unassigned; Skill gaps; Assignees: list "{memberName} · {assignedHours} h" from `people[]` | As built (Layer, Skill, Hours, Assignees, Unassigned because, Depends on), plus Story and Epic button-links first |
| Footer | none | none | **Edit estimate** (as built) |

- Story owner hint under the Owner fact: "Owner is the person with the most assigned hours in
  this story." Shown as plain text; the API picks the owner (most hours, then more tasks, then
  lowest member ID) and the UI shows `owner` as sent. "No owner" has the hint "No task in this
  story is assigned."
- The epic and story links in the panel select that row (expanding its ancestors) and show its
  panel; focus moves to the new h3.
- Gap facts use the ⚠ icon and the words, never colour alone.
- Skill-gap advice stays deferred (redesign §6.5).

### 5.4 Roll-ups and filters (behaviour rules for frontend-dev)

- Every number in a row, the panel, the summary and the charts is an API field. The UI never
  sums, counts tasks, or decides a match; it only flattens the tree it gets, hides collapsed
  rows, and formats ("{n} h", plurals).
- With filters on, roll-ups on rows and in the panel are **for the matching tasks** (the API
  returns them that way, §9.3), and so do the charts; the summary keeps the whole-plan totals and
  adds "Showing n of m tasks" (decided by the product owner).
- Filters combine with AND. Search matches the id or title of an epic, story or task. Assignee
  matches task assignees only, not story owners (decided). Layer matches task layer. Status
  "Unassigned" matches `unassignedReason` = `InsufficientCapacity`, `PinnedMemberNotQualified` or
  `PinnedMemberOverCapacity`; "Skill gap" matches `NoQualifiedMember`. These are request
  parameters; the API applies them. A task with a pin reason is `Unassigned` in the summary count too.
- An epic or story whose id or title matches Search is shown as a normal row with **all** of its
  tasks (the API takes them in), so its roll-ups are not empty.

## 6. Acceptance checklist

- [ ] Breakdown: every state in §5.1 States renders with the specified copy; run states are
      unchanged from redesign.md §6.5.
- [ ] Breakdown: the grid is `role="treegrid"` with `aria-level`, `aria-setsize`,
      `aria-posinset`, and `aria-expanded` on epic and story rows; one tab stop; Up, Down, Home,
      End, Right, Left, Enter, F2 and Escape behave as in §5.1 Keyboard.
- [ ] Breakdown: default expansion is epics open, stories closed; any filter expands every row in
      the result; Clear filters restores the previous expansion.
- [ ] Breakdown: a context row is muted and has hidden "(context)" text; a match is normal.
- [ ] Breakdown: levels differ by indentation, id prefix and (epic) weight, not by colour; every
      gap shows ⚠ and words.
- [ ] ~~Breakdown: every row has the same height at each width~~ (**superseded by v2, §V2.7**:
      row heights are minimums, rows grow when text wraps); the header stays opaque mid-scroll
      (redesign §5.3).
- [ ] Breakdown: after a save, every roll-up, chip, chart and the summary show the new version's
      numbers, and focus follows §5.1 (pencil, or story row with the "no longer matches" note).
- [ ] Breakdown: no template or component computes hours, counts or matches (checked in `.ts`
      and `.html`).
- [ ] Filters: URL query parameters restore view and filters on reload; filter changes use
      `replaceUrl`; a failed filter request restores the last applied values with the §4 alert.
- [ ] Filters: "No tasks match these filters." + "Clear filters and show the whole plan" (the
      bar's "Clear filters" stays); results are announced politely.
- [ ] View switch: switching Breakdown and Charts closes the details panel and pushes history
      (`?view=charts`); filter changes use `replaceUrl`.
- [ ] Charts: four figures, each with a "Table view" toggle (`aria-pressed`) and a visually hidden
      table when not pressed; bars `aria-hidden`; legend text; hatch on Skill gap; 2 px gaps.
- [ ] Breakdown: the People table (Person, Hours, Utilisation) stays under the tree grid in the
      same scroll root, with its empty text, and always shows the whole plan (`members[]`), also
      with filters on; no "Over capacity" text in this item.
- [ ] Charts: the People load chart follows the filters; it is an addition, and the People table
      is not removed from the Breakdown view.
- [ ] Search: a search match on an epic or story shows all of its tasks.
- [ ] Counts: unassigned and skill-gap counts and hours are shown separately; a story with no
      assigned task shows "No owner".
- [ ] Charts: no chart package added; no animation under `prefers-reduced-motion`.
- [ ] ~~Panel: the title is h2 "{Epic|Story|Task} details" and the h3 is the row's id and title;
      only the task panel has a footer (Edit estimate).~~ **Superseded by v2 (§V2.7)**: see the
      details dialog items there.
- [ ] Layout: one `data-scroll-root` at 390, 1280, 1920 and 2560 px; summary row and filter bar
      are outside it; the columns and the compact filter bar switch at the widths in §5.1
      Responsive. Judged by `ux-review` from the templates and SCSS and by audit C1–C12.
- [ ] 390 px: two-line rows, Edit estimate in the full-screen details dialog footer (v2), view switch on its own line
      in the compact summary row, Search in the filter bar (not in the Filters dialog), 24 px
      minimum targets (chevron target 32 px).

## 7. Design-system changes (for `design-system.md`, proposed)

New tokens (values are aliases of existing D tokens; contrast against `--color-surface` from
redesign.md §9.1 or calculated here):

| Token | Light | Dark | Use | Contrast on surface (need 3:1, graphic) |
|---|---|---|---|---|
| `--color-chart-assigned` | `var(--color-primary)` `#7C3AED` | `#C4B5FD` | Assigned segment, People bar | 5.69 / 9.91 |
| `--color-chart-unassigned` | `var(--color-border-strong)` `#77718C` | `#7A7390` | Unassigned segment | 4.64 / 4.08 |
| `--color-chart-gap` | `var(--color-status-gap)` `#9A3412` | `#FDBA74` | Skill gap segment (with hatch) | 7.31 / 10.85 (calculated) |
| `--color-chart-track` | `var(--color-surface-muted)` | same | bar track (decorative) | n/a |
| `--color-chart-capacity` | `var(--color-text)` | same | People capacity marker | 17.58 / 15.58 |
| `--size-tree-indent` | 24 px (16 px below 600 px) | | indent per tree level | |
| `--size-chart-bar` | 24 px | | bar height | |

New icons (same 16 px, 1.6 stroke set): `chevron-right`, `chevron-down`, `filter`, `search`.

New patterns: **Tree grid** (§5.1: roles, roving focus, row and cell mode, context rows,
expansion), **Segmented control** (a `role="group"` of buttons with `aria-pressed`, pill track
as the route tabs, 40 px controls), **Filter bar** (inline from 1200 px, compact "Filters (n)"
dialog below), **Bar chart with table view** (§5.2). The built `task-table` retires when this
ships; `people-table` stays.

## 8. Decisions and open questions

Decided by the product owner (Gate 1, 2026-12-02):

- **People views.** Both stay: the People table under the tree in Breakdown, the People load
  chart in Charts.
- **Unassigned vs Skill gap.** Disjoint; each task is exactly one of Assigned, Unassigned or
  Skill gap; unassigned hours exclude skill-gap hours.
- **Filtered roll-ups.** Rows and charts count matching tasks only; the summary keeps whole-plan
  totals plus "Showing n of m tasks".
- **Assignee filter.** Matches task assignees only.
- **Search on an epic or story.** A match on its id or title shows all of its tasks.
- **People table and filters.** The People table always shows the whole plan; the People load
  chart in Charts follows the filters.
- **Story owner.** Derived from task assignments (most hours, then more tasks, then lowest
  member ID); a story with no assigned task shows "No owner".
- **Charts as a second view**, with shared filters.

Open:

1. **Role.** Does a solution architect also use the Plan tab? Recommendation: no role-specific
   UI; keep it the delivery manager's screen.

## 9. Data the UI needs

Reconciled with the approved backend plan (§3.3 and §3.5); its names are used.
"Roll-up" = the block in §9.3.

### 9.1 Requests

- `GET /api/projects/{projectId}/plan-versions/latest?q=&assignee=&layer=&status=` and the same
  parameters on `GET plan-versions/{versionId}`. `assignee` = member ID; `status` =
  `unassigned` | `skillGap`. All optional; absent = no filter. Invalid value → `400` (§4).
- `POST plan-versions/{versionId}/estimate-changes` with the same query parameters, so the
  `201` response already carries the filtered tree and charts for the new version. Body unchanged
  (`EstimateChangeRequest`).
- One response holds tree, totals, filter echo, filter options and chart series (one round trip
  per filter change). If the architect splits charts out, the UI needs both to share the version
  ID and filters.

### 9.2 `PlanVersionResponse` additions (existing fields stay: `versionId`, `number`, `policy`, …)

| Field | Type | Used for |
|---|---|---|
| `epics[]` | list, API order | tree level 1 |
| `epics[].epicId` ("E1", the id is the key), `.title` | string | Name cell, panel h3 |
| `epics[].description` | string or null | epic panel |
| `epics[].isContext` | bool | context row (filters on) |
| `epics[].rollup` | §9.3 | row, panel |
| `epics[].people[]` | `{ memberId, memberName \| null, assignedHours, ownedStoryCount }` | People cell, epic panel |
| `epics[].stories[]` | list, API order | tree level 2 |
| `stories[].storyId` ("S{epic}.{n}", for example "S1.2"; the id is the key), `.title` | string | Name cell, panel |
| `stories[].description` | string or null | story panel |
| `stories[].owner` | `{ memberId, memberName \| null, storyHours }` or null (null = no assigned task) | "Owner · {name}" or "No owner" |
| `stories[].isContext` | bool | context row |
| `stories[].rollup` | §9.3 | row, panel |
| `stories[].people[]` | `{ memberId, memberName \| null, assignedHours }` | story panel Assignees |
| `stories[].taskIds[]` | the story's matching task IDs in `T` order, looked up in the plan-wide `tasks[]` (not nested) | tree level 3 |
| `tasks[]` (existing, whole plan) | `PlanTask` (`taskId`, `title`, `layer`, `skillName`, `minimumProficiency`, `estimatedHours`, `dependsOn`, `assignments`, `unassignedReason`), plus `storyId`, `epicId`, `status` (`Assigned`, `Unassigned`, `SkillGap`) | task row, task panel |
| `members[]` (existing, whole plan) | `memberName`, `assignedHours`, `availableHours`, `utilisationPercent` | People table in Breakdown (stays) |
| `totals` (whole plan, unfiltered) | adds `epicCount`, `storyCount`, `taskCount`, `skillGapTaskCount`; `unassignedTaskCount` excludes skill-gap tasks | summary line |
| `filter` | `{ q, assignee, layer, status, matchedTaskCount }` | echo of applied filters; "Showing n of m"; no-match state |
| `filterOptions` | `{ people: [{ memberId, memberName }], layers: [string] }` (whole plan, unfiltered) | filter selects |
| `charts` | §9.4 | Charts view |

There is no separate `key` field: `epicId`, `storyId` and `taskId` ("T7") are the keys shown, and
are unique within a version.

### 9.3 Roll-up block (epic and story; filtered when filters are on)

`{ taskCount, estimatedHours, assignedHours, unassignedHours, skillGapHours, unassignedTaskCount,
skillGapTaskCount }` where `assignedHours + unassignedHours + skillGapHours = estimatedHours`
(the API guarantees it; the UI does not check). Unassigned = `InsufficientCapacity`, skill gap =
`NoQualifiedMember`; each task is in exactly one group, so `unassignedHours` excludes
`skillGapHours` (§8).

### 9.4 Chart series (filtered)

- `charts.hoursByEpic[]`, `hoursByLayer[]` and `hoursBySkill[]` share one row shape: `{ key,
  label, assignedHours, unassignedHours, skillGapHours, totalHours }`. Epic: `key` = epic id,
  `label` = title. Layer: both = the layer. Skill: `key` = skill key, `label` = skill name.
- `charts.peopleLoad[]`: `{ memberId, memberName | null, assignedHours, availableHours,
  utilisationPercent | null }`. It follows the filters; `members[]` (whole plan) feeds the People
  table. `isOverCapacity` is deferred: the field is not sent in this item.
- Order, from the API: epics in id order, people by `assignedHours` highest first, layers and
  skills by `totalHours` highest first.

### 9.5 Errors

`404 Plans.NoPlanYet`, `404 Plans.VersionNotFound`, `409 Plans.VersionStale` (unchanged), `400`
for invalid filter values (with field errors naming the parameter).

Old flat plans are never read (product-owner decision), so they have no error path in the UI.

## Day 5b: plan commentary and pins

- **Status**: Draft for Gate 1 (2026-12-02).
- **Plan**: [day5b-matcher-suggestions.md](../plans/day5b-matcher-suggestions.md) §1–§4; contract
  in its §3.2. This section replaces the addendum to `planning-run.md` §5.8 that the plan's §6
  step 0 asked for, fitted to the tree grid above.
- **User role**: the delivery manager of §1. Jobs:
  - "When I show the plan, I want to read why each task went to whom, so I can answer 'why Asha?'
    without opening the allocator."
  - "When the Resource Matcher finds a better fit, I want to see what changes in hours before I
    apply it, so I only accept changes I can explain."
  - "When I know a task must go to one person, I want to pin it to them, so every later version
    keeps that choice, and I can see honestly when it does not fit."
- **Decided by the product owner**: (1) commentary is requested automatically, once per new plan
  version, and stored; (2) pins are whole-task only; pinning a person who does not qualify is
  allowed and shown as "not qualified"; (3) suggestions the C# checker rejects are listed collapsed,
  each with its reason. Applying a suggestion, pinning and unpinning each create a new plan
  version, as an estimate save does.
- **Rule for every value below**: hours, assignments, pins, reasons and the before/after numbers
  come from API fields. The UI looks names and titles up by ID in the same response (`tasks[]`,
  `members[]`) and never adds, compares or decides a fit.

### 5b.1 Journey

```mermaid
flowchart LR
    V["Plan tab shows version n (Breakdown or Charts)"] --> L["Suggestions region: Writing explanations…"]
    L -->|200| R["Ready: explanations in task panels, suggestions, rejected list"]
    L -->|503| U["Unavailable: plan still usable; Try again (not when no model is configured)"]
    U -->|Try again| L
    R -->|Apply SG1| N["Version n+1 saved; region loads its own commentary"]
    V -->|More › Pin to a person / panel footer| D["Pin dialog: choose a person"]
    D -->|Pin| N
    V -->|More › Unpin / panel footer| N
    N --> L
```

### 5b.2 Where it sits

- **Suggestions region**: the first thing inside the scroll root (`.content[data-scroll-root]`),
  above the tree grid in Breakdown and above the four charts in Charts. It is the same component in
  both views and keeps its expanded state when the view switches. It scrolls with the content; the
  summary row, filter bar and action bar stay fixed as before (L2). The tree's sticky header sticks
  at `top: 0` once the region has scrolled away, so `scroll-padding-top` is unchanged.
- It is **not filtered**: commentary belongs to the whole plan version, like the People table. With
  any filter on, the region's intro adds "Suggestions cover the whole plan, not only the filtered
  tasks."
- **Explanations** are not in the region. Each task's explanation is in its task details panel
  (§5b.6), so the tree stays one row per task and the panel stays the single place for detail.
- **Below 600 px** the region collapses to one 48 px row at the top of the scroll root; tapping it
  opens the suggestions in the bottom sheet (shared `DetailsPanel`, title "Suggestions"). One panel
  at a time: opening it closes a task sheet and the other way round.

Wide, 1440 px, Breakdown, commentary ready:

```
| Plan  4 epics · 12 stories · 48 tasks · ⚠ 3 unassigned · ⚠ 2 skill gaps · 820 h   [Breakdown|Charts] |
| [Search ____] [Assignee v] [Layer v] [Status v]                                                      |
|------------------------------------------------------------------------------------------------------|
| .content [data-scroll-root]                                                                          |
| v Suggestions (2)                                                                                    |
|   Checked against capacity and skills. Text written by the Resource Matcher (AI).                    |
|   ------------------------------------------------------------------------------------------------   |
|   SG2 Pin T9 to Chen so that T11 can be assigned to Dev.                                   [Apply]   |
|       Change   T9 Interview slots API: Dev 24 h → Chen, whole task                                   |
|       Hours    Chen 120 → 144 h of 256 h  ·  Dev 230 → 206 h of 256 h                                |
|       Assigns  T11 Reminder emails (was unassigned)                                                   |
|   ------------------------------------------------------------------------------------------------   |
|   SG3 …                                                                                    [Apply]   |
|   ------------------------------------------------------------------------------------------------   |
|   > Rejected suggestions (1)                                                                         |
|------------------------------------------------------------------------------------------------------|
| Name                      Layer    People                 Tasks  Hours  Status                       |
| v E1 Candidate intake              Asha, Ben, Chen         14   260 h  ⚠ 1 skill gap                 |
|   v S1.1 Job posting API           Owner · Asha             5    96 h                                |
|       T2 Posting form     Frontend ⌖ Ben 16 h                     16 h  Pinned                    ✎ ⋯ |
|       T3 Posting search   Backend  ⌖ Pinned to Chen · not qualified 12 h  ⚠ Unassigned          ✎ ⋯ |
```

(⌖ stands for the `pin` icon.)

Rejected list expanded:

```
|   v Rejected suggestions (1)                                                                       |
|     Not applied: a suggested person does not have the skill the task needs.                        |
|     Change   T7 Resume parser → Chen, whole task                                                   |
|     Suggested  "Chen could take T7 to free Asha."                                                  |
```

390 px:

```
+------------------------------------+
| 48 tasks          ⚠ 3 unassigned   |
| ⚠ 2 skill gaps    820 h            |
| [Breakdown|Charts] [Filters (1)] ⋯ |
|------------------------------------|
| Suggestions (2)                  > |   <- one 48 px row, opens the sheet
|------------------------------------|
| v E1 Candidate intake       260 h  |
|   Asha, Ben, Chen  ⚠ 1 skill gap   |
|       T2 Posting form        16 h  |
|       ⌖ Ben 16 h   Pinned          |
|------------------------------------|
|                    [Start new run] |
+------------------------------------+

Bottom sheet
+------------------------------------+
| Suggestions                    [x] |
|------------------------------------|
| Checked against capacity and       |
| skills. Text written by the        |
| Resource Matcher (AI).             |
| SG2 Pin T9 to Chen so that T11     |
|     can be assigned to Dev.        |
|     Change  T9 Interview slots API:|
|       Dev 24 h → Chen, whole task  |
|     Hours  Chen 120 → 144 h of     |
|       256 h                        |
|       Dev 230 → 206 h of 256 h     |
|     Assigns  T11 Reminder emails   |
|                          [Apply]   |
|------------------------------------|
| > Rejected suggestions (1)         |
+------------------------------------+
```

### 5b.3 Suggestions region (`allocation-commentary`)

**Anatomy** (`<section aria-labelledby>` with an h3, no border or card: grouped by whitespace and
one `--color-divider` line under the region, §5.7):

1. **Heading**: h3 holding a disclosure button "Suggestions ({n})" (`aria-expanded`,
   `aria-controls` the body; `chevron` icon, rotated when open). `n` is
   `commentary.suggestions.length`; "(n)" is left out while loading or unavailable. Expanded by
   default from 600 px; the choice is kept for the session per project.
2. **Intro** (muted, size 1): "Checked against capacity and skills. Text written by the Resource
   Matcher (AI)." Plus the filter sentence when filters are on (§5b.2).
3. **Suggestion list**: `<ul>` of rows, one per `commentary.suggestions[]` in API order, separated
   by `--color-border` hairlines. No cards.
4. **Rejected list**: a disclosure "Rejected suggestions ({n})", collapsed by default, shown only
   when `commentary.rejected` is not empty (§5b.4).

The apply confirmation is not part of the region: it is a standard, timed *Toast* (§5b.8; user
decision 2026-12-03). The built `confirmation` input and its `.confirmation` line in the region
are removed.

**Suggestion row** (a grid: ID column 3 rem, text column `minmax(0, 64rem)`, Apply column `auto`;
text left, Apply top-aligned with line 1):

| Line | Content | Source |
|---|---|---|
| 1 | `suggestionId` (muted) and the reason text | `suggestionId`, `reason` (plain text, never HTML) |
| Change | One line per pin: "{taskId} {task title}: {current assignees} → {memberName}, whole task". Current assignees are "{memberName} {hours} h" joined with ", " from the task's `assignments`, or "unassigned" | `pins[].taskId`, `pins[].memberName`; title and `assignments` looked up in `tasks[]` |
| Hours | One item per `hoursChanges[]`: "{memberName} {fromHours} → {toHours} h of {availableHours} h", joined with " · " | `hoursChanges[]`; `availableHours` looked up in `members[]` by `memberId` |
| Assigns | "{taskId} {title} (was unassigned)" joined with ", "; the line is left out when the list is empty | `newlyAssignedTaskIds[]`, titles from `tasks[]` |
| Moves | "{taskId} {title}: {current assignees} → {new assignee}" joined with "; ". These are tasks the suggestion does not pin whose person changes. The line is left out when the list is empty. The new assignee is not in the suggestion, so it is shown only when the contract gives it (see §5b.11); until then the line reads "{taskId} {title} (person changes)" | `movedTaskIds[]`, titles and current `assignments` from `tasks[]` |

- The line labels ("Change", "Hours", "Assigns", "Moves") are a `<dl>` term column in muted text, 6 rem
  wide, so values line up.
- Every arrow is `aria-hidden` with visually hidden text: "from 120 to 144 h of 256 h" and
  "Dev 24 h to Chen". Numbers use `tabular-nums`.
- A deleted member's name is "Former member" (as everywhere); a task missing from `tasks[]` shows
  its ID only.
- **Apply**: secondary button, control height, visible text "Apply", accessible name "Apply
  suggestion {suggestionId}" (starts with the visible word, WCAG 2.5.3) and `aria-describedby` the
  reason text. Busy: "Applying…" with `aria-disabled`. While any plan write is in flight (estimate
  save, pin, unpin, apply) every Apply, pencil, More and pin button is `aria-disabled` (one write at a
  time; the button that started it shows the busy text).
- No confirm dialog: applying is reversible (unpin), and it is the one action of the row.
- Text columns cap at 64 rem so a reason stays a readable line at 2560 px; the Apply column sits
  right after the text column, not at the far edge.

**States**

| State | When (`CommentaryViewState` and data) | Region shows |
|---|---|---|
| Hidden | Plan has no tasks, or the run is not plan-ready | Nothing |
| Loading | `idle` or `loading` (the store sends `POST commentary` as soon as a version with `commentary.status = NotRequested` is shown) | h3 "Suggestions" (no count), then the shared Processing status kind running: "Writing explanations and suggestions…". The tree, charts and People table are fully usable |
| Ready, suggestions | `ready`, `suggestions` not empty | Intro, rows, rejected disclosure when any |
| Ready, none accepted, none rejected | `ready`, both lists empty | "No suggestions. The Resource Matcher found no change that fits better. Open a task to read why it went to whom." |
| Ready, only rejected | `ready`, `suggestions` empty, `rejected` not empty | "No suggestion passed the capacity and skill checks." then the rejected disclosure |
| Unavailable, failed | `unavailable` with `commentaryUnavailableReason = 'Failed'`, after `503 Plans.CommentaryLlmUnavailable` or `Plans.CommentaryInvalid`, or a network error | "Explanations and suggestions are unavailable right now. The plan is complete without them." + **Try again** (secondary) |
| Unavailable, not configured | `unavailable` with `commentaryUnavailableReason = 'NotConfigured'`, after `503 Plans.CommentaryLlmNotConfigured` | "No language model is configured, so there are no explanations or suggestions. The plan is complete without them." No button (retrying cannot help) |
| Applying | Apply pressed | The row's Apply shows "Applying…"; other controls `aria-disabled` |
| Apply failed | Network or 5xx | Inline alert under that row: "Could not apply the suggestion. Try again."; focus stays on Apply |

- Unavailable is never an error state for the page: no `role="alert"`, no danger colour; the text
  is muted with the `warning` icon, because the plan itself is fine.
- A commentary response for a version that is no longer shown (the user pinned meanwhile) is
  dropped by the store; the region follows the shown version only.

### 5b.4 Rejected suggestions

- Disclosure button "Rejected suggestions ({n})", `aria-expanded`, collapsed by default and on every
  new version. When open, a `<ul>` of rows, each with:
  1. "Not applied: {reason copy}" (weight 600; the text, not a colour, says it was refused),
  2. "Change" line: "{taskId} {task title} → {memberName}, whole task" per pin ("Unknown person"
     when `memberName` is null; the bare `taskId` when the task is not in `tasks[]`),
     and, when `affectedTaskId` is set, the reason copy below names that task (see the table),
  3. "Suggested" line: the matcher's text in quotation marks, muted.
- No Apply button and no other control in a rejected row.

**Rejection reason copy** (by `rejectionReason`):

`rejected[].affectedTaskId` (`string?`) is the task that failed or would be left unassigned; it is
null for `NoChange`. `{task}` below is "{affectedTaskId} {title}" (the bare ID when the task is not
in `tasks[]`). When it is null, the generic copy is used.

| `rejectionReason` | "Not applied: …" (with `affectedTaskId`) | Generic (null) |
|---|---|---|
| `UnknownTask` | "it names a task that is not in this plan: {affectedTaskId}." | "it names a task that is not in this plan." |
| `UnknownMember` | "it names a person who is not in the resource pool." | same |
| `MemberNotQualified` | "a suggested person does not have the skill {task} needs." | "a suggested person does not have the skill the task needs." |
| `ExceedsAvailableHours` | "a suggested person does not have enough available hours for the whole of {task}." | "…for the whole task." |
| `WouldUnassignOtherTask` | "{task} would be left without a person." | "another task would be left without a person." |
| `ConflictsWithUserPin` | "it moves {task}, which you pinned to someone else." | "it moves a task you pinned to someone else." |
| `NoChange` | "it would not change any assignment." (always null) | same |

### 5b.5 Pins in the tree grid

- **Pin badge** (task rows only; pins are whole-task): the People cell starts with the `pin` icon
  (16 px, `--color-text-muted`, `aria-hidden`) and visually hidden "Pinned to" before the name.
  - Pinned and assigned (`pinnedMemberId` set, the task assigned to that person): People "⌖ {memberName}
    {hours} h"; Status a neutral `rm-status-chip` "Pinned" (no icon: the word is the signal).
  - Pinned and unassigned because of the pin: People "⌖ Pinned to {pinnedMemberName} · {short
    reason}"; Status the gap chip "⚠ Unassigned". The pin reason wins over "Pinned" because a
    problem is the exception the column is for.
  - Not pinned: unchanged from §5.1.
- Epic and story rows show no pin information (no pin count is sent); their roll-ups already count
  the result. A story owner cannot be pinned or suggested (the owner follows the allocation), so
  story rows have no pin control and the dialog and suggestions only ever name tasks.
- **Filtered**: a pinned task looks the same in a filtered result. Which tasks match stays the
  API's decision (open issue 2 in §5b.11); the UI adds no pin rule. Tasks are never context rows,
  so a pinned task is either shown in full or not shown.
- **Row menu** (More, task rows): "Open details", "Edit estimate", then "Pin to a person…" when
  not pinned, or "Change pin…" and "Unpin" when pinned. No new icon button in the row: the actions
  column keeps pencil and More.
- 390 px: line 2 of a task row holds the People text with the pin icon and the Status chip, as
  §5.1. Pin actions are in the task sheet's footer.

**Pin reason copy** (by `unassignedReason`; existing reasons repeated for completeness):

| `unassignedReason` | People cell (short) | Task panel "Unassigned because" |
|---|---|---|
| `NoQualifiedMember` | "No qualified person" (as built) | "No qualified person in the pool" (as built) |
| `InsufficientCapacity` | "Not enough hours" (as built) | "Not enough available hours" (as built) |
| `PinnedMemberNotQualified` | "Pinned to {name} · not qualified" | "Pinned to {name}, who does not have {skillName} at level {minimumProficiency}+. Pin someone else or unpin the task." |
| `PinnedMemberOverCapacity` | "Pinned to {name} · not enough hours" | "Pinned to {name}, who does not have enough available hours for the whole task ({estimatedHours} h). Pin someone else, unpin, or lower the estimate." |

`{name}` is `pinnedMemberName`, or "Former member" when it is null.

### 5b.6 Task details panel additions

> **Moved by v2 (§V2.3).** The facts below are unchanged; they now sit in the task details dialog,
> and the footer rules are §V2.3's. "Below 600 px" now means the full-screen dialog.

Order in the definition list (after the Story and Epic links and the built facts):

| Fact | Content |
|---|---|
| Pinned to | `pinnedMemberName` with the `pin` icon, or "Not pinned". Hint under it (muted): "A pinned task goes whole to this person, and stays pinned in later versions." |
| Unassigned because | As built, plus the two pin reasons above |
| Why | Commentary for this task: each `commentary.explanations[]` item whose `taskId` matches. With a member: "{memberName}: {text}"; without one: the text. Caption under it (muted, size 1): "Written by the Resource Matcher (AI)." While loading: "The explanation is being written…". Unavailable: "No explanation: explanations are unavailable." Ready but none for this task: "No explanation for this task." |

- When a suggestion names this task, the panel adds a line under Why: "Named in suggestion
  {suggestionId}." (lookup in `commentary.suggestions[].pins`), so the user can find it in the region.
- **Footer** (task only): **Edit estimate** (as built), then **Pin to a person** when not pinned,
  or **Change pin** and **Unpin** when pinned. All secondary. Below 600 px the footer buttons wrap
  in a row, each at least 44 px high, equal width.
- After a pin, unpin or apply the open panel shows the same task from the new version; focus moves
  to the footer button that now stands in the same place ("Change pin" after a pin, "Pin to a
  person" after an unpin).

### 5b.7 Pin dialog (`pin-member-dialog`, shared `Dialog`, size `md`, full screen below 600 px)

```
+--------------------------------------------------+
| Pin T2 Posting form                              |
|--------------------------------------------------|
| The whole task goes to the person you choose.    |
| Assignments are recalculated and a new plan      |
| version is saved.                                |
| Needs Angular, level 3+ · 16 h                   |
|                                                  |
| Person                                           |
| ( ) Asha Rao        212 of 256 h assigned        |
| (•) Ben Ode          96 of 256 h assigned        |
| ( ) Chen Li         120 of 256 h assigned        |
| If this person lacks the skill or the hours, the |
| task stays unassigned and shows why.             |
| [error slot]                                     |
|--------------------------------------------------|
|                              [Cancel]   [Pin]    |
+--------------------------------------------------+
```

- Title "Pin {taskId} {title}" (h2), or "Change pin for {taskId} {title}". Intro is the dialog's
  `aria-describedby`. "Needs {skillName}, level {minimumProficiency}+ · {estimatedHours} h" from
  the task.
- A radio group (`<fieldset>`, legend "Person") of `members[]` in API order: name ("Former member"
  when null) and, muted, "{assignedHours} of {availableHours} h assigned". The current pin is
  checked; with no pin nothing is checked. The hint under the group is in `aria-describedby` of the
  fieldset. Every person is selectable (product-owner decision 2); the dialog does not mark who
  qualifies (see open issue 3).
- Buttons: Cancel (secondary), **Pin** (primary; busy "Pinning…"; with Change pin and the current
  person still checked it stays enabled and the API answers "no change" as a 400 shown in the slot).
  Pin with nothing chosen: the error slot says "Choose a person." and focus moves to the first radio.
- Keyboard: on open, focus on the checked radio, or the first one. Arrow keys move within the
  group; Tab goes to Cancel, then Pin. Enter in the group submits. Escape is Cancel (ignored while
  busy). On close, focus returns to the trigger (the row's More button in cell mode, or the panel
  footer button); after a successful pin see §5b.9. **v2**: opened from the details dialog it
  stacks on top of it (§V2.6); "panel footer" reads "details dialog footer".

### 5b.8 Interactions

| User action | Visible result | Output → store |
|---|---|---|
| Plan version shown with `commentary.status = NotRequested` | Region Loading; nothing else waits | page → `PlanStore.requestCommentary(versionId)` (once per version) |
| Try again | Region Loading | `retryRequested` → `PlanStore.requestCommentary(versionId)` |
| Apply | "Applying…", then the new version: tree, roll-ups, chips, charts, People and summary from it; a standard (timed) toast "Applied suggestion {suggestionId}. Now plan version {number}. To undo, unpin {taskIds}."; region Loading for the new version | `applyRequested` (suggestion ID) → `PlanStore.applySuggestion(suggestionId, filters)` |
| More › Pin to a person… / Change pin…, or panel footer | Pin dialog | `pinRequested` (task ID) → page opens dialog |
| Pin in the dialog | "Pinning…", dialog closes on `201`; new version shown; region Loading | `pinChosen` (member ID) → `PlanStore.changePin(taskId, memberId, filters)` |
| More › Unpin, or panel Unpin | Button "Unpinning…" (panel) or grid `aria-busy`; new version shown | `unpinRequested` (task ID) → `PlanStore.changePin(taskId, null, filters)` |
| Expand or collapse the region or the rejected list | Body shows or hides | `expandedChange`, `rejectedExpandedChange` → page state |
| Tap the region row (< 600 px) | Suggestions sheet opens | `openRequested` → page |

- **Apply confirmation is a standard, timed toast** (design system *Toast*, kind `standard`;
  user decision 2026-12-03, replacing the earlier persistent draft). It shows at the top centre of
  the workspace sheet for 6 s, or 10 s when the text is longer than 100 characters; the timer
  pauses on hover, focus and a hidden tab, as for every toast. It has no action: there is no undo
  endpoint. Timing out loses nothing (WCAG 2.2.1): what the toast names stays on the page, because
  each pinned task shows the pin icon and the "Pinned" chip in the tree and Unpin in its row menu
  and details dialog. The page calls `ToastService.show(text)` and keeps no id; a later toast
  replaces it, and the user can close it (Close, Escape). The toast is not a live region; the
  page's live region speaks the §5b.9 announcement. Focus follows §5b.9, never the toast.
- `POST commentary` returns its own `PlanCommentaryResponse` (with `versionId`), never filtered. The
  store keeps it only when its `versionId` is the shown version, and it never replaces the filtered
  tree on screen.
- Pin, unpin and apply send the current filter and get a filtered `201`, so the store replaces the
  version in one call, with no follow-up `GET`. The apply confirmation toast takes `suggestionId`
  from `appliedSuggestionId` and the task IDs to unpin from `pinChanges[].taskId`.
- Change pin sends the new member ID in one `POST pin-changes` (no unpin first); that response's
  `pinChanges[]` carries `fromMemberName` and `toMemberName`, used in the pin announcement
  ("{taskId} moved from {from} to {to}" when `fromMemberName` is set, else "pinned to {to}").

### 5b.9 Keyboard, focus and announcements

- **Tab order** (Breakdown): route tabs → view switch → filters →
  **Suggestions disclosure → each Apply in list order → Try again (when shown) → Rejected
  disclosure** → Expand all / Collapse all (tree toolbar, §T1) → tree grid (one tab stop) → People table (no stop) → details panel (when a column;
  footer: Edit estimate, Pin / Change pin, Unpin) → Start new run. Charts: the same region stops come
  before the first "Table view" toggle. Text in suggestion rows is not focusable (task IDs are
  plain text, so five suggestions cost five tab stops, not twenty).
- Pin items in the row menu follow the built overflow menu keys (arrows, Enter, Escape back to
  More).
- **Focus after a write**:
  - Apply: to the region's disclosure button (the row it was on is gone in the new version).
  - Pin or unpin from a row: to that task row's More button (cell mode). If the task no longer
    matches the filters, as §5.1 after a save (story row, then epic, then first row) with "{taskId}
    no longer matches the filters." added to the announcement.
  - Pin or unpin from the panel: the panel footer button (§5b.6).
  - Try again: the button disappears, so focus moves to the region's disclosure button.
- **Announcements** (the page's one polite live region; loading is not announced):
  - Ready: "Explanations ready. {n} suggestions." / "Explanations ready. No suggestions."
  - Unavailable: "Explanations and suggestions are unavailable. The plan is unchanged."
  - Apply: "Suggestion {suggestionId} applied. Now plan version {number}. Assignments were
    recalculated."
  - Pin: "{taskId} pinned to {name}. Now plan version {number}. Assignments were recalculated."
    When the task came back unassigned with a pin reason, add "{taskId} is unassigned: {name} is not
    qualified." or "…: {name} does not have enough hours."
  - Unpin: "{taskId} unpinned. Now plan version {number}. Assignments were recalculated."

### 5b.10 Errors and recovery

| Situation | What the user sees | What they can do |
|---|---|---|
| `POST commentary` `503` (any code) or network | Region Unavailable (§5b.3); plan unchanged | Try again (not for "not configured") |
| `POST commentary` `404` | Latest version reloads (as 5a); region requests its commentary | Carry on |
| Apply `409 Plans.VersionStale` | Latest version reloads. Alert: "The plan changed before the suggestion was applied. Nothing was changed. The latest version is shown." Focus to h2 "Plan" | Read the new suggestions |
| Apply `404 Plans.SuggestionNotFound` or `Plans.VersionNotFound` | Latest version reloads. Alert: "This suggestion is no longer available. The latest plan is shown." | Carry on |
| Apply network or 5xx | Inline alert under the row: "Could not apply the suggestion. Try again." | Apply again |
| Pin `400` (unknown task, person not in the pool, unpin of an unpinned task) | Dialog: the API's message in the error slot, focus on the radio group. Unpin: the §4-style inline alert with the API's message | Choose again, or Cancel |
| Pin or unpin `409` | Dialog closes; latest version reloads. Alert: "The plan changed before your pin was saved. Nothing was changed. The latest version is shown." | Pin again |
| Pin or unpin `404` | As the estimate `404` rows in §4 ("This task is no longer in the plan…" or the project message) | As §4 |
| Pin or unpin network or 5xx | Dialog stays open: "Could not save the pin. Try again." (unpin: inline alert "Could not unpin the task. Try again.") | Pin again |

### 5b.11 Data the UI needs (check against the 5b plan §3.2)

| Need | In the 5b plan? |
|---|---|
| `tasks[].pinnedMemberId`, `pinnedMemberName`, the two pin `unassignedReason` values | Yes |
| `commentary.status`, `explanations[]` with `memberName`, `suggestions[]` with `pins[].memberName`, `hoursChanges[].memberName`, `newlyAssignedTaskIds` | Yes |
| `rejected[].rejectionReason`, `reason`, `pins[]` (same shape as `suggestions[].pins`; `memberName` null for an unknown person) | Yes |
| `suggestionId` is `SG1..SGn` (never reads like a story ID `S1.2`) | Yes |
| `PlanCommentaryResponse.versionId`, `POST commentary` unfiltered | Yes: the store matches it to the shown version |
| `appliedSuggestionId`, `pinChanges[]` with `fromMemberName` and `toMemberName` (confirmation and announcements) | Yes |
| Filter query on `POST pin-changes` and `POST suggestions/{id}/apply`, filtered `201` | Yes |
| Repin (new member on a pinned task) in one call | Yes |
| Story owners cannot be pinned or suggested | Yes (no UI for it) |
| Both pin reasons are `Unassigned` in `status`, totals and `status=Unassigned` | Yes |
| The 503 `code` kept by the store, so "not configured" differs from "failed" | Resolved: `Plans.CommentaryLlmNotConfigured` gives `commentaryUnavailableReason = 'NotConfigured'` (no Try again); `Plans.CommentaryLlmUnavailable` and `Plans.CommentaryInvalid` give `'Failed'` (Try again); `null` otherwise |
| How the two pin reasons count in the Assignee filter and the Skill gap count | No: assumed they do not match Skill gap, and the Assignee filter matches assigned tasks only |
| Which task failed or would be left unassigned in a rejected suggestion | Resolved: `rejected[].affectedTaskId` (null for `NoChange`); copy in §5b.4 |
| Tasks moved by the re-run allocator beyond the pinned ones in an accepted suggestion | Resolved: `suggestions[].movedTaskIds`; "Moves" line in §5b.3 |
| `qualifiedMemberIds` per task, to mark qualified people in the pin dialog | No (optional, plan question 3) |

### 5b.12 Components

| Component | Kind | Inputs (UX terms, DTO field) | Outputs |
|---|---|---|---|
| `plan-tab-page` | page (changed) | `PlanStore`: plan version, commentary view state and reason, applying ID, write in flight, apply error, confirmation text; `ToastService` (shows the apply confirmation as a standard toast, §5b.8; keeps no id) | opens and closes the pin dialog and the suggestions sheet |
| `allocation-commentary` | presentational, `features/projects/components/` (new) | view state, unavailable reason, suggestion view models (ID, reason, change lines, hours lines, newly assigned lines, built in a store `computed()` by lookup in `tasks[]` and `members[]`), rejected view models, `applyingId`, `writeInFlight`, `applyError`, `filtersOn`, `expanded`, `rejectedExpanded`, `compact` (< 600 px) | `applyRequested` (suggestion ID), `retryRequested`, `expandedChange`, `rejectedExpandedChange`, `openRequested` |
| `pin-member-dialog` | presentational (new; shared `Dialog`) | task (`taskId`, `title`, `skillName`, `minimumProficiency`, `estimatedHours`, `pinnedMemberId`), people (`members[]`), `busy`, `error` | `pinChosen` (member ID), `cancelled` |
| `plan-tree-grid` | presentational (changed) | task rows add `pinnedMemberName`, pin flag, pin reason | `pinRequested`, `unpinRequested` (task ID) |
| `task-details` | presentational (changed) | adds pin, explanations for the task, commentary state, suggestion IDs naming the task, `writeInFlight` | `pinRequested`, `unpinRequested` |
| `DetailsPanel`, `Dialog`, `StatusChip`, `ProcessingStatus`, `OverflowMenu`, `Button`, `Icon` | shared (existing) | as today | as today |

Design-system changes (proposed, for `design-system.md` when this is approved): new icons `pin` and
`pin-off` (Lucide, same set; `pin-off` for the Unpin menu item and button). No new colour or size
token: the region uses `--color-text-muted`, `--color-border`, `--color-divider` and the existing
neutral and gap chips. New pattern **Disclosure** (a button inside a heading with `aria-expanded`
and `aria-controls`, `chevron` icon), used by the region and the rejected list.

### 5b.13 Acceptance checklist

- [ ] Region: sits first in the scroll root above the tree (Breakdown) and above the charts
      (Charts); not filtered; adds the whole-plan sentence when filters are on.
- [ ] Region: Loading, Ready (suggestions / none / only rejected), Unavailable failed (with Try
      again) and Unavailable not configured (no button) render with the §5b.3 copy; the tree,
      charts and People table are usable in every state.
- [ ] Region: `POST commentary` is sent once per shown version with status `NotRequested`, never
      for a `Ready` version; a late response for an older version is ignored.
- [ ] Suggestion rows show ID, reason, Change, Hours and Assigns lines from the listed fields; the
      UI computes no hours; arrows have hidden "from … to" text.
- [ ] Apply: accessible name "Apply suggestion {id}", busy "Applying…", new version shown,
      a standard confirmation toast (6 s, or 10 s over 100 characters; no action) and the
      announcement as specified, focus to the region disclosure; the region shows no confirmation
      line of its own.
- [ ] Rejected: collapsed by default, count in its label, each row starts "Not applied:" with the
      §5b.4 reason copy and has no control.
- [ ] Tree: a pinned task shows the pin icon with hidden "Pinned to" and the "Pinned" chip, or the
      pin reason text with "⚠ Unassigned"; epic and story rows show no pin.
- [ ] Row menu and task details dialog footer (v2) offer Pin to a person / Change pin / Unpin by
      pin state.
- [ ] Task details dialog (v2): Pinned to, Unassigned because (pin reasons), Why with the AI caption and its
      loading, unavailable and none texts.
- [ ] Pin dialog: radio group of `members[]` with hours, current pin checked, "Choose a person."
      error, focus on open and close as §5b.7; every person selectable.
- [ ] One write at a time: during any save, pin, unpin or apply the other write controls are
      `aria-disabled`.
- [ ] Every error in §5b.10 shows its copy and recovery; 409 and 404 reload the latest version.
- [ ] Keyboard: tab order as §5b.9; every action works without a pointer; focus after each write
      as §5b.9; announcements as §5b.9; loading is not announced.
- [ ] Status is never colour alone: Pinned and Unassigned are words; Unavailable has text and an
      icon and uses no danger colour.
- [ ] 390 px: the region is one 48 px row opening the Suggestions sheet; pin actions in the
      full-screen details dialog footer (v2), wrapping, at least 44 px high; one `data-scroll-root` (judged from templates
      and SCSS, and audit C1–C12).
- [ ] No template or component decides a fit, a qualification or a match (checked in `.ts` and
      `.html`).

## Redesign v2: Plan tab details dialog and tree

Status: draft, 2026-12-03, for gate 1. Wins over §5.1, §5.3, §5b.6 and §5b.7 where they disagree.
Why: users find the Plan tab clumsy. The side panel squeezes the tree, people lists are cut off,
and the estimate editor and panel buttons overflow. No API change: every value below comes from
the §9 and §5b.11 fields.

### V2.1 Visibility audit (built screen, from templates and SCSS)

Widths in CSS px; sidebar 240 px from 1024 px, rail 72 px from 600 to 1023 px. Measured from the
code, not from rendered screenshots.

| # | Where (file:line) | What is hidden | Widths | Fix (section) |
|---|---|---|---|---|
| F1 | `components/plan-tree/plan-tree.component.scss:13-18` | Every cell is `nowrap` + `overflow: hidden` + ellipsis: titles, people, chips and roll-ups are cut | all | No ellipsis; cells wrap (V2.4) |
| F2 | `plan-tree.component.scss:40-93` | Fixed columns (Layer 9, Tasks 5, People 16, Hours 6, Status 12, Actions 5.75 rem = 860 px at 1440) starve Name. Panel open: Name 0 px at 1440 and 1200, the grid scrolls sideways. Panel closed: Name about 278 px at 1440, 110 px at 1024, 102 px at 768 | 1440, 1200, 1024, 768 | Panel goes (V2.2); new column set with a Name minimum (V2.4) |
| F3 | `plan-tree.component.html:78-95`, `estimate-editor.component.scss` | The inline editor (field, hint, Save, Cancel) sits in the 6 rem Hours cell, spills over Assigned to and Status, and the hint wraps one word per line | all ≥ 600 | Editor moves into the dialog (V2.3) |
| F4 | `shared/ui/details-panel/details-panel.scss:102-112` | Footer is a non-wrapping flex row: Edit estimate, Change pin and Unpin (about 334 px) do not fit the 264 px inner panel and are clipped | 1200–1439, sheets | Footer wraps (V2.5); plan no longer uses the panel |
| F5 | `shared/ui/summary-items.scss:34-41` | From 600 px the summary is `nowrap` + `overflow: hidden` + ellipsis: gap counts and "Showing n of m" / "Updating…" are cut | 768, 1024 | Wrap, no clipping (V2.5) |
| F6 | `shared/ui/view-layout.scss:57` | `.summary` has a fixed 60 px height; at 390 px the h2, the 2 × 2 summary and the view switch need about 130 px, and the overflow paints under the opaque filter row | 390 | `min-height` (V2.5) |
| F7 | `shared/ui/status-chip.scss:15` | `nowrap` chip "1 skill gap, 2 unassigned" (about 230 px) does not fit the 12 rem cell | 1024–1439 | One chip per kind; chips wrap (V2.4) |
| F8 | `shared/ui/_data-table.scss:130-140` | `row-link-button` ellipsis cuts names; at 390 px F1 still applies inside the two-line rows | all, 390 | Plan tree overrides to wrap (V2.4) |
| F9 | `data-access/plan-tree-rows.ts:62` | Epic People cell: all names joined with ", ", then cut by F1 | all | Epic cell empty (V2.3, V2.4) |
| F10 | `details-panel.scss:79-86` | Panel title ellipsis | all | Plan no longer uses the panel; title wraps in the dialog |

Also found (content, not clipping): `plan-node-details.ts:85-86` (epic "People" list),
`plan-node-details.ts:106-107` (story "Assignees" list) and `task-row-view.ts:129` (task
assignees joined with ", "; kept for task rows, it wraps now).

### V2.2 Details dialog (`plan-node-dialog`)

Opening a row (name click, Enter, More › Open details, a link in the dialog) opens a modal dialog
built on the shared `Dialog`, new size `lg`. The side panel and the bottom sheet for plan rows are
removed at every width; the scroll root takes the full width. Preview (light and dark, 390,
1280, 2560 px): [plan-tab-v2.html](visual-directions/plan-tab-v2.html). The breadcrumb wraps
beside the Close button. There is no Previous or Next (U2).

Wide (≥ 600 px), story open:

```
+--------------------------------------------------------------------------- 56rem ---+
| E1 Candidate intake  ›                                                      [x]  |
| Story S1.2 Upload CV                                                    (h2)       |
|------------------------------------------------------------------------------------|
| Owner        Ben Ortiz                                                             |
|              Owns the story: most assigned hours in it.                            |
| Description  Candidates upload a CV in PDF or Word …                               |
| Tasks  4     Hours  72 h estimated · 56 h assigned · ⚠ 16 h skill gap              |
| Status       ⚠ 1 skill gap                                                         |
|                                                                                    |
| Tasks in this story (h3)                                                           |
| Task                         Hours   Assigned to             Status                |
| [T5 Upload endpoint]          24 h   Asha Rao 24 h                                 |
| [T6 Virus scan]               16 h   —                       ⚠ Skill gap           |
| …                                                                                  |
|------------------------------------------------------------------------------------|
|                                                                          [Close]   |
+------------------------------------------------------------------------------------+
```

390 px, task open (full screen, existing `Dialog` rule below 600 px):

```
+------------------------------+
| E1 › S1.2                [x] |
| Task T6 Virus scan (h2)      |
|------------------------------|  scrolls
| Layer     Backend            |
| Skill     Security, level 3  |
| Hours     16 h               |
| Assigned  None               |
| Unassigned because           |
|  ⚠ No one has Security …     |
| Pinned to Not pinned         |
| Depends on T5 Upload …       |
| Why  …                       |
|------------------------------|  sticky footer, wraps
| [Edit estimate]              |
| [Pin to a person]            |
+------------------------------+
```

**Structure** (all from DTO fields):

- Header row 1: breadcrumb of link-style buttons, epic (`epicId` `title`) › story (`storyId`
  `title`), only the ancestors of the open row; then the close icon button "Close details"
  (32 px).
- Header row 2: h2 "{Epic|Story|Task} {id} {title}", `tabindex="-1"`. The title wraps; no ellipsis.
- Body (the dialog's only scroll area): the content in V2.3.
- Footer (sticky, wraps, buttons at least 44 px high below 600 px): task actions (V2.3), then
  **Close** (secondary) at the end. Epic and story footers hold only Close.
- A visually hidden `role="status"` region inside the dialog, because the page behind is inert.
- Accessible name: `aria-labelledby` the h2. `aria-describedby`: none (long content).

**Size**: `--size-dialog-lg` (56rem, 896 px), `max-height: 90dvh`; width `min(56rem, 100% - 2 ×
--space-5)`. Below 600 px it is full screen (existing rule).

**Keyboard and focus**

- Open: focus on the h2. Opened by the pencil, F2 or More › Edit estimate: the dialog opens with
  the editor open and focus on the Hours field.
- Focus trap: native `showModal()`; the page behind is inert.
- Tab order: breadcrumb links → Close details (x) → body controls (story or task
  links in the tables, Hours field when editing) → footer buttons → Close.
- Escape closes the topmost layer only: the pin dialog if open (V2.6); else, while the editor is
  open, it cancels the editor (focus to Edit estimate) and the dialog stays; else the dialog closes.
- Close (x, Close button, Escape, backdrop click is **not** a close action): focus returns to the
  row of the item open at close time (row mode). If a breadcrumb or table link moved the dialog
  to another item, that item's row gets focus and scrolls into view. If the row is gone (filters,
  new version), the §5.1 fallback applies: story row, then epic row, then the grid's first row.
- Moving inside the dialog (breadcrumb, a table row): focus goes to the new h2; the status
  region says nothing (the h2 is read).

**URL and deep links**

- The open item is in the URL as `?item=<id>` (`E1`, `S1.2`, `T7`), next to `view` and the
  filters. **Opening a row pushes a history entry; Back closes the dialog and keeps the tree**
  (filters, expansion and scroll stay). Moving to another item inside the dialog (breadcrumb,
  table link) uses `replaceUrl`, so one Back closes the dialog. Closing with the Close button,
  x or Escape navigates back one entry when the dialog was opened in this session, else
  replaces the URL without `item`. (User decision U1.)
- A link with `?item` opens the dialog after the plan version loads; ancestors expand and the row
  scrolls into view behind the dialog. Focus on close goes to that row.
- The id is not in the shown tree (wrong id, or the filters hide it): the param is dropped
  (`replaceUrl`) and the error slot shows an inline alert "{id} is not in this plan version, or
  the filters hide it." with "Clear filters" when filters are on.
- Switching to Charts closes the dialog and drops `item`.

**States inside the dialog**

| State | Shown |
|---|---|
| Populated | V2.3 content |
| Loading | Not used: the dialog opens only from a loaded version. While a new version loads after a save or pin, the body keeps the old values with `aria-busy="true"` and the footer buttons are `aria-disabled`, busy labels as built ("Saving…", "Unpinning…") |
| Error (write failed) | The §4 / §5b.10 copy as an inline alert at the top of the body (`role="alert"`), focus stays on the control; the dialog stays open |
| Item gone after a new version | Body replaced by "{id} is not in plan version {n}." + Close; on close the §5.1 fallback |
| Item filtered out after a save | Dialog stays on the item (it still exists) with a note at the top: "{id} no longer matches the filters. It is hidden in the tree."; on close focus goes per the §5.1 fallback |
| Empty lists | Story with no tasks in view: "No tasks match the filters in this story." Epic with no stories in view: "No stories match the filters in this epic." |

### V2.3 Content by type (epic, story, task)

People rule: **epics show no people at all**, only roll-ups. **Stories show one owner**
(`stories[].owner`), never a list. Tasks show their assignments (one task can be split).

| Type | Facts (`<dl>`, label column 9rem from 600 px, stacked below) | Table (h3) | Footer |
|---|---|---|---|
| Epic | Description (`description`, or omit); Stories `stories.length`; Tasks `rollup.taskCount`; Hours "{estimatedHours} h estimated · {assignedHours} h assigned", then "⚠ {unassignedHours} h unassigned" and "⚠ {skillGapHours} h skill gap" when above 0; Status: gap chips (V2.4) or "No gaps" | "Stories in this epic": Story (button, `storyId` `title`), Owner (`owner.memberName`, "No owner", or "Former member" when `memberName` is null), Tasks, Hours (`rollup.estimatedHours`), Status chips | Close |
| Story | Epic (breadcrumb only, no duplicate fact); Owner (`owner.memberName` or "No owner"; hint "Owns the story: most assigned hours in it." when there is an owner); Description; Tasks; Hours and Status as epic | "Tasks in this story": Task (button, `taskId` `title`, looked up from `taskIds` in `tasks[]`), Hours (`estimatedHours`), Assigned to ("{memberName} {hours} h", one per line, or "—"), Status (as the tree) | Close |
| Task | As built in `task-details` (Layer, Skill, Hours, Assignees as a list, Pinned to, Unassigned because, Depends on, Why), minus the Story and Epic facts (they move to the breadcrumb). Hours holds the estimate editor (below) | none | Edit estimate; Pin to a person / Change pin; Unpin (when pinned); Close |

- Table rows in the dialog are plain tables (not a treegrid); each name is a link-style button
  that moves the dialog to that item. The tables scroll inside the body; columns wrap; below
  600 px each row stacks (name line, then "Hours · Assigned to · Status").
- `epics[].people[]` and `stories[].people[]` are no longer shown anywhere (open issue for the
  architect: keep or drop the fields).
- The owner hint text above is copy only; the owner is chosen by the API.

**Estimate editor in the dialog** (replaces the inline row editor, F3)

- Edit estimate (footer) or pencil / F2 (tree) shows the editor in the Hours fact: field "Hours"
  (5rem, `inputmode="decimal"`; the API takes decimal hours), hint "Enter hours above 0, up to
  {policy.maxTaskHours}.", Save, Cancel, in one wrapping row, aligned left. The Edit estimate
  button is shown unavailable (disabled, still visible), not hidden, while the editor is open.
- Enter saves; Escape cancels (focus to Edit estimate); field errors as built under the field.
- Save keeps the dialog open on the same task in the new version; focus goes to Edit estimate;
  the dialog's status region says "Estimate saved. Now plan version {n}. Assignments were
  recalculated." (the page region says nothing, it is inert). If the task no longer matches the
  filters, the V2.2 "no longer matches" note shows and the announcement adds "{id} no longer
  matches the filters."
- The tree keeps its pencil (`✎`, "Edit estimate for {id} {title} (F2)") as a shortcut that opens
  the dialog with the editor open; the tree has no editor of its own.

**Pin controls in the dialog** (§5b.6, §5b.7 moved): Pin to a person / Change pin opens the
`pin-member-dialog` on top (V2.6). Unpin works in place (busy "Unpinning…"). After a pin or unpin
the dialog shows the task in the new version; focus to the Pin / Change pin button (§5b.9);
the dialog's status region announces as §5b.9.

### V2.4 Tree: columns, density, indentation and roll-ups

The "People" column is renamed **Assigned to**. Epic cell: empty. Story cell: "Owner: {name}" or
"No owner". Task cell: "{memberName} {hours} h" per assignment, wrapping, or the unassigned reason
text, or "Pinned to {name}" text as §5b.5. Nothing is truncated: names and chips wrap and the row
grows.

| Width | Columns (rem; Name takes the rest, with a minimum) |
|---|---|
| ≥ 1920 | Name (min 24) · Assigned to 16 · Layer 9 · Tasks 5 · Hours 6 · Status 13 · Actions 5 |
| 1440–1919 | Name (min 18, about 370 px at 1440) · Assigned to 13 · Layer 8 · Tasks 4.5 · Hours 5.5 · Status 12 · Actions 5 |
| 1200–1439 | Name (min 16) · Assigned to 12 · Hours 5.5 · Status 12 · Actions 5 (Layer and Tasks are in the dialog; U3) |
| 1024–1199 | Name (min 14) · Assigned to 10 · Hours 5.5 · Status 10 · Actions 5 |
| < 1024 | Two-line rows (the grid switch at `plan-tree.component.scss:165` moves from medium to wide): line 1 Name + Hours; line 2 Assigned to + Status chips, indented to the title. No Actions column: Enter or a tap opens the dialog, which holds every action |

- **Density**: epic and story rows `min-height: var(--size-row-height)` (56 px); task rows
  `min-height: var(--size-row-height-compact)` (40 px); two-line rows
  `min-height: var(--size-row-height-two-line)`. Vertical padding `--space-2`. Heights are
  minimums.
- **Indentation**: `--size-tree-indent` per level (24 px; 16 px below 1024 px). Task rows without
  a chevron keep the `--size-icon-button` gap so ids align.
- **Ids**: in a muted span with `min-width: 4.5ch` (`font-variant-numeric: tabular-nums`) so
  titles line up within a level.
- **Roll-ups** (epic and story): Hours "{rollup.estimatedHours} h"; Tasks `rollup.taskCount`;
  Status shows **one chip per gap kind**, "⚠ {skillGapTaskCount} skill gap(s)" and
  "⚠ {unassignedTaskCount} unassigned", each only when above 0, wrapping onto a second line if
  needed. No chip when there is no gap (empty cell; the dialog says "No gaps").
- Epic title weight 600 (as built); context rows muted with hidden "(context)" (as built).
- Row actions (pencil, More) stay visible on focus and on touch; on hover-capable pointers they
  show on row hover or focus-within (as built), never hover-only for keyboard.
- Keyboard: as §5.1, with Enter = open the dialog, F2 = open the dialog with the editor open.
- **Links (user decision)**: in the plan tree, the node dialog and its tables, links and
  link-style buttons have no underline at rest or on hover. Focus is shown by the focus ring.
  The breadcrumb in muted text no longer keeps an underline (2026-12-15: no link or navigation
  text is underlined anywhere; see the design system, *Links and navigation text*).

### V2.5 Responsive and shared layout fixes

| Fix | File | Change |
|---|---|---|
| Summary row grows | `shared/ui/view-layout.scss:57` | `height` → `min-height: var(--size-view-summary-height)` (F6) |
| Summary wraps | `shared/ui/summary-items.scss:34-41` | Remove `nowrap`, `overflow: hidden` and ellipsis from 600 px; items wrap with `--space-1` row gap (F5). Shared: also improves other tabs |
| Panel footer wraps | `shared/ui/details-panel/details-panel.scss:102-112` | `flex-wrap: wrap` with `--space-2` gap (F4); still used by the suggestions sheet and other features |
| Chips wrap | `shared/ui/status-chip.scss:15` | Keep the chip `nowrap` (short text) but the Status cell wraps chips (`flex-wrap: wrap`) (F7) |
| Tree wraps | `plan-tree.component.scss:13-18`, `_data-table.scss:130-140` | Plan tree overrides: `white-space: normal`, no `overflow: hidden`, no ellipsis; `overflow-wrap: anywhere` on the title (F1, F8) |
| One scroll root | page | The scroll root is full width at every size; the dialog body is a separate scroll area only while the modal is open (the page is inert) |

Checked widths: 1440, 1200, 1024, 768 and 390 px; the dialog at 1024 is 896 px wide with 64 px
margins, at 768 it is `100% - 48 px`.

### V2.6 Nested dialogs and the commentary region

**Dialog opened from a dialog** (design-system Dialog rule):

- At most two levels. The child (`pin-member-dialog`, size `md`) opens with `showModal()` on top;
  the parent stays open and inert under the child's backdrop.
- The child is never wider than the parent. Below 600 px both are full screen; the child covers
  the parent.
- Escape closes only the child; focus returns to the button that opened it (Pin to a person /
  Change pin) in the parent. After a pin, focus goes to that button per §5b.9.
- No third level: a child never opens another dialog. Confirmations inside a child are inline.

**Commentary region** (`allocation-commentary`):

- Stays in the scroll root above the tree, never inside the details dialog. It is inert while
  the dialog is open. Apply is only in the region.
- The task dialog's **Why** fact shows the task's explanations and, when a suggestion names the
  task, "Named in suggestion {id}. See Suggestions above the plan." (text, no control).
- Below 600 px the Suggestions bottom sheet (`DetailsPanel`) stays as built. Only one of the
  sheet and the details dialog is open at a time: opening a row from behind the sheet is not
  possible (the sheet is modal at that width); the sheet has no link into the dialog.
- The apply confirmation is the standard timed toast (§5b.8). Apply runs only from the region,
  so no details dialog is open when the toast appears (a modal dialog is in the top layer and
  would cover it). The page's status region announces it; the region's own confirmation line is
  gone. Writes made inside the node dialog (save, pin, unpin) show no toast, by design: they
  announce through the dialog's status region only.

### V2.7 Deviations, superseded parts and checklist

Superseded (marked in place): §5.1 region 5, the §5.1 column table and ellipsis rule, §5.1
Responsive, §5.1 "one row height", §5.3 (panel content, epic People, story Assignees), §5b.6 (now
the task dialog), §5b.7 (stacks on the dialog), the inline editor in §5.1 Keyboard (now in the
dialog), §6 "same height" and "Panel" items.

Deviations from `redesign.md` L3 (details panel pattern): the Plan tab uses a dialog instead of
the panel, because plan items have tables and actions that need more width than a panel column.
Other tabs keep the panel.

Checklist (replaces the superseded §6 items):

- [ ] No plan row opens `rm-details-panel`; Enter, name click and More › Open details open the
      `lg` dialog; at 390 px it is full screen.
- [ ] Dialog: h2 "{type} {id} {title}" labels it; focus on the h2 (or the Hours field from the
      pencil or F2); trapped; Escape closes the topmost layer only; focus returns to the row.
- [ ] The dialog has no Previous or Next; the header holds the breadcrumb and Close details.
- [ ] `?item=<id>` opens the dialog on load; unknown or filtered-out ids show the V2.2 alert;
      opening a row pushes history and Back closes the dialog with the tree kept; moves inside
      the dialog use `replaceUrl`.
- [ ] Epics show no people anywhere; stories show one owner, never a list; the stories and tasks
      tables in the dialog navigate inside it.
- [ ] Estimate editor, Pin, Change pin and Unpin live in the task dialog; the pin dialog stacks
      on top; save and pin are announced by the dialog's status region.
- [ ] Nothing in the tree, summary, chips or dialog is cut with an ellipsis or `overflow: hidden`
      at 1440, 1200, 1024, 768 and 390 px; row heights are minimums.
- [ ] Columns per V2.4 at each width; two-line rows below 1024 px; Name never below its minimum.
- [ ] One `data-scroll-root`; targets at least 24 px (44 px footer buttons below 600 px).

### V2.8 Frontend change list (one pass)

1. `shared/ui/dialog`: size `lg` (`--size-dialog-lg`), a header close icon button, sticky
   wrapping footer, nested-dialog support (Escape handled by the topmost only).
2. `styles.scss`: token `--size-dialog-lg: 56rem`.
3. New `features/projects/components/plan-node-dialog` (presentational): inputs node view model,
   breadcrumb, editing state, write state, errors, status text,
   `policy.maxTaskHours`; outputs `navigated` (id), `closed`, `editStarted`, `editCancelled`,
   `estimateSaved`, `pinRequested`, `unpinRequested`. Hosts `epic-details`, `story-details`,
   `task-details` and `estimate-editor`.
4. `plan-tab-page`: remove the plan `rm-details-panel` and its footer; open the dialog from
   `select`; `?item` read, pushed on open (Back closes), `replaceUrl` for moves inside; focus return to the row; pin dialog stacks
   on the details dialog.
5. `plan-tree`: no inline editor (pencil and F2 emit `editRequested` → dialog); new columns per
   V2.4; no ellipsis; two-line rows below 1024 px; per-kind gap chips; compact task rows.
6. `plan-tree-rows.ts:62-67, 96`: epic Assigned to empty; story "Owner: {name}".
7. `plan-node-details.ts:85-86, 106-107`: drop epic People and story Assignees; add stories and
   tasks table view models.
8. `task-details`: drop Story and Epic facts (breadcrumb instead).
9. Remove `confirmation` from `plan-store.ts` (91, 234, 383), `allocation-commentary` (html
   40-41, scss 62) and the page (77, 290); call `ToastService.show(text)` (standard toast).
10. Shared fixes in V2.5 (`view-layout`, `summary-items`, `details-panel`, Status cell wrap).
11. Tests for each item above (test-engineer).

### V2.9 User decisions and open issues

- **U1** Decided 2026-12-03: opening a row pushes a history entry (`?item=...`); Back closes
  the dialog and keeps the tree.
- **U2** Decided 2026-12-03: no Previous or Next in the details dialog. Close button and size
  `lg` stay.
- **U3** Decided 2026-12-03: Layer and Tasks columns are dropped below 1440 px; both stay in
  the dialog.
- **U4** Open question 1 (§8, the user role) is still open.
- Architect: `epics[].people[]` and `stories[].people[]` become unused by the UI.

### Change log

- 2026-12-03 **Spec corrections after review (built behaviour was right)**: V2.3 estimate hint
  and `inputmode="decimal"`; Edit estimate shown unavailable while editing; "Former member";
  V2.4 link underline rule (user decision); V2.6 no toast for writes in the node dialog.
- 2026-12-03 **Redesign v2 approved (gate 1)**: U1 Back closes the dialog (history push), U2 no
  Previous or Next, U3 Layer and Tasks columns dropped below 1440 px. Spec and preview updated.
- 2026-12-03 **Redesign v2**: details move into a `lg` modal dialog with a `?item` deep link; epics lose people lists, stories show one owner; tree columns per width, no
  ellipsis, minimum row heights, per-kind gap chips; visibility audit F1–F10 and shared layout
  fixes; the Day 5b apply confirmation becomes a standard timed toast (user decision).

## Day 6: gaps and risks

Status: draft, 2026-12-07, for gate 1. Plan:
[day6-gap-risk-review.md](../plans/day6-gap-risk-review.md). Every value comes from
`PlanVersionResponse.risks` (`PlanRisksResponse`, plan §3). The UI never compares a number with
a threshold: the API decides what is a finding.

### D6.1 Journey

The user is the delivery manager from the backlog item. The journey:
1. They open the Plan tab and see the summary strip.
2. They scan the findings, open a task or a person from a finding, and come back.
3. After an estimate edit or a pin, the findings change at once and the explanations follow.

On the planning run page, the stage list gains "Reviewing gaps and risks" after "Allocating
capacity". Its draft text shows under the agent label "Gap & Risk Reviewer", as other stages do.

### D6.2 Where it sits

The "Gaps and risks" region is the first block in the scroll root, above Suggestions (§5b.2). It
shows in both Breakdown and Charts.
- It is a `<section aria-labelledby>` with an h3 inside a disclosure button. There is no card:
  whitespace groups it, like Suggestions.
- It starts expanded when any count is above 0. The store keeps the toggle per project for the
  session.
- It is never filtered. With filters on, the intro adds "Covers the whole plan, not only the
  filtered tasks."
- Below 600 px it becomes one 48 px row, "Gaps and risks ({total})", which opens the shared
  `DetailsPanel` sheet titled "Gaps and risks". Only one sheet is open at a time.

Wide, 1440 px, explanations ready:

```
| v Gaps and risks                                                                           |
|   ⚠ 2 unassignable · ⚠ 1 overloaded · ⚠ 1 bus factor · 0 bottlenecks                       |
|   Checked against skills and capacity. Explanations by the Gap & Risk Reviewer (AI).       |
|   ⚠ Unassignable tasks (h4)                                                                |
|   [T14 Payment gateway] Stripe, level 4 · No qualified member              Hire            |
|      No one in the pool works with this payment provider; hire for the integration.        |
|   [T21 Search index] Elastic, level 3 · No qualified member                Upskill         |
|      [Chen Li] has Elastic 2 and 64 h free.                                                 |
|      Chen is the closest match and has room in the schedule.                               |
|   ⚠ Overloaded people (h4)                                                                 |
|   [Asha Rao] 250 of 256 h · 97.7 %  ⚠ Overloaded                                           |
|   ⚠ Bus factor (h4)                                                                        |
|   React: only [Ben Ortiz] · [> 3 tasks]                                                    |
|      Ben holds every React task; losing him stops the front end.                           |
|   Python: only [Mei Lin] · [v 13 tasks]                                                    |
|      [T1 Define the scene graph]                                                           |
|      [T2 Parse uploaded glTF]                                                              |
|      [T3 ...] (one task per line)                                                          |
|      Mei Lin is the only Python holder for the whole 3D path.                              |
|   Docs: only [Ana Diaz] · [T8 Write the API guide]      <- one task: inline, no toggle     |
|   ⚠ Bottlenecks (h4)                                                                       |
|   None in this version.                                                                    |
```

**Bus factor and bottleneck finding, closed and open** (wide). One header line, then the
narrative, then the disclosed list:

```
Closed   Python: only [Mei Lin] · [> 13 tasks]
            Narrative text in muted colour.
Open     Python: only [Mei Lin] · [v 13 tasks]
            Narrative text in muted colour.
            [T1 Define the scene graph]
            [T2 Parse uploaded glTF]
            ... one task button per line, in `tasks[]` order
```

390 px:

```
+------------------------------------+
| Gaps and risks (4)               > |   <- 48 px row, opens the sheet
| Suggestions (2)                  > |
|------------------------------------|
| v E1 Candidate intake       260 h  |
```

In the sheet, rows stack: the task button on one line, then "Stripe, level 4 · No qualified
member", then the kind ("Hire"), then the narrative.

### D6.3 Content per finding (DTO fields)

| Kind | Line | Extra |
|---|---|---|
| Unassignable | task button "`taskId` `taskTitle`"; "`skillName`, level `minimumProficiency`"; reason text from `unassignedReason` (same copy as the tree) | `recommendation` as the text "Hire" or "Upskill" (chosen by the reviewer, checked by C#). For Upskill: member button `nearestMember.memberName` + "has `skillName` `currentProficiency` and `freeHours` h free". When `recommendation` is null: neutral muted text "No recommendation yet" (shown with the "Explanation coming…" or unavailable notice states of D6.5). Pin reasons: "Change the pin to assign it." and no kind, no "No recommendation yet" |
| Overloaded | member button `memberName`; "`assignedHours` of `availableHours` h · `utilisationPercent` %" | icon + the word "Overloaded" |
| Bus factor | Header line: "`skillName`: only" + member button + task disclosure (D6.3a). The task list holds one task button per `tasks[]` | - |
| Bottleneck | task button; task disclosure "Blocks `dependantCount` tasks" (D6.3a), listing `dependantTaskIds[]`; cause: "Only {name} can do it" (`SingleQualifiedMember`) or "{name} is overloaded" (`OverloadedAssignee`), names from `members[]` | - |

- Every row ends with its `narrative` in `--color-text-muted` when there is one.
- A null `memberName` shows "Former member" (the app-wide `FORMER_MEMBER_NAME`) as text, not a button.
- A null `utilisationPercent` drops " · {n} %".
- Each kind with no items shows "None in this version." under its h4.

**Severity and colour.** Each kind heading has an icon and a text label.
- Unassignable uses `--color-status-gap`.
- Overloaded uses `--color-status-overloaded`.
- Bus factor and Bottlenecks use `--color-status-warning`.
- The "Hire" and "Upskill" labels are text in `--color-text` with weight 600, not colour-coded.

No new tokens.

### D6.3a Task disclosure (bus factor and bottleneck)

A finding that lists several tasks keeps one header line and hides the tasks until asked.
Unassignable and Overloaded rows are unchanged.

- **Control**: a native `<button type="button">` with `aria-expanded` and `aria-controls` naming
  the list. It reuses the chevron, classes and tokens of the `.disclosure` button in
  `allocation-commentary` (`chevron-right` closed, `chevron` open). Native
  `<details>/<summary>` (as in `agent-draft`) is not used here: a `<summary>` cannot sit on the
  same line as the member button, and buttons inside it are invalid.
- **Label**: bus factor "{n} tasks"; bottleneck "Blocks {n} tasks" (n = `tasks.length` or
  `dependantCount`). Singular: "1 task", "Blocks 1 task". The count is part of the button's
  accessible name; the chevron is decorative.
- **Target**: at least 24 px high, on the header line, after the member button.
- **Closed by default.** The list element stays in the page (`hidden` while closed) so
  `aria-controls` always resolves. Open: a `<ul role="list">`, one `<li>` per task, each a task
  button "`taskId` `taskTitle`", placed after the narrative so the explanation stays next to the
  header line.
- **Exactly 1 task**: no toggle. The task button shows inline on the header line (the bottleneck
  keeps the text "Blocks 1 task").
- **Keyboard**: Enter or Space toggles. Focus stays on the toggle; nothing moves into the list.
  Tab then enters the open list in reading order. Closed list buttons are not in the tab order.
- **Persistence**: the open set is kept in `PlanRisksStore` by `findingId`, so it survives the
  region collapsing and the mobile sheet closing, for the page session. A new plan version
  clears it (all lists closed again): a finding ID names a finding of one version, and a fresh
  version is a fresh scan.
- **Deep links**: no reveal is needed. The task dialog and `?item` open independently of the
  list. The task button that opened the dialog was visible, so its list is open, and focus
  returns to it as in D6.4.
- **Bottleneck titles (contract note)**: `BottleneckRiskResponse` carries `dependantTaskIds`
  only, no titles. The page resolves each ID to its title from the plan tasks already in
  `PlanVersionResponse` (display lookup; C# already decided the dependants) and passes
  `{taskId, taskTitle}` down. An ID with no match shows the ID alone. No contract change.

### D6.4 Buttons, keyboard and focus

All buttons in the region are quiet link-style `<button>`s, at least 24 px high, with no
underline (V2.4). The focus ring is always visible.

- **Task button**: if the layout is Charts, it switches to Breakdown. It then opens the details
  dialog (V2.2) through the same path as a tree row, so `?item` and Back behave as V2.2. A task
  hidden by filters shows the V2.2 inline alert with "Clear filters". When the dialog closes,
  focus returns to the button that opened it.
- **Member button**: if the layout is Charts, it switches to Breakdown. It then scrolls the People
  table row into view and focuses it (`id="member-{memberId}"`, `tabindex="-1"`).
- **Tab order**: disclosure button → the buttons in each row, in reading order (the task
  toggle after the member button; list tasks only while open) → Try again.

### D6.5 States

| State | Shown |
|---|---|
| Plan loading or plan error | Region hidden; the page skeleton or error state applies |
| Empty (all four counts 0) | Shared empty state, heading "No gaps or risks in this version." (h4), message "Every task is assigned, no one is at or above `policy.overloadThresholdPercent` % of their hours, and every skill has more than one holder." |
| Populated, `reviewStatus` NotRequested or request in flight | Findings at once; the page's polite status says "Writing explanations…"; each row shows a muted "Explanation coming…"; unassignable rows show "No recommendation yet" |
| Populated, Ready | Narratives and recommendations under their rows; a finding whose item was dropped shows neither, and an unassignable one shows "No recommendation yet" |
| Explanations unavailable (503) | Unassignable rows show "No recommendation yet". Notice in `--color-status-warning` with icon: "Explanations unavailable. The findings are checked and complete." + **Try again** (secondary). For `Plans.RiskReviewLlmNotConfigured`: "The AI model is not set up, so findings show without explanations." with no Try again |
| Updating (new version loading) | `aria-busy="true"` on the region, old values kept |

### D6.6 Components

- `risk-summary-strip` (dumb). Input: `summary`. It renders a `<ul role="list">` of four
  "{n} {label}" items, with the icon only when n > 0.
- `risk-findings-list` (dumb).
  - Inputs: `risks`, `viewState` (`loading | ready | unavailable`), `unavailableReason`,
    `filtersOn`, `expanded`, `layout` (`region | row | sheet`), `openFindingIds` (`ReadonlySet<string>`
    of `findingId`), `taskTitles` (task ID to `taskTitle` for the bottleneck list).
  - Outputs: `taskRequested(taskId)`, `memberRequested(memberId)`, `retryRequested`,
    `expandedChange`, `openRequested`, `findingToggled(findingId)`.
- `PlanRisksStore` (`data-access/plan-risks.store.ts`) works like `PlanCommentaryStore`. It sends
  one POST per version id when `reviewStatus` is NotRequested, maps the 503 `code`, and offers
  retry. A filter change never sends a request.

### D6.7 Checklist

- [ ] The region is above Suggestions in Breakdown and Charts, and is one 48 px row below 600 px.
- [ ] Every value comes from a `risks` field; there are no thresholds in the UI.
- [ ] Each kind has an icon and a text label; Hire and Upskill are text; "No recommendation yet" is text, not colour.
- [ ] Task and member buttons work by keyboard, and focus returns after the dialog closes.
- [ ] Bus factor and bottleneck findings with 2 or more tasks show one header line and a closed task list; the toggle is a `<button>` with `aria-expanded` and `aria-controls`, labelled "{n} tasks" / "Blocks {n} tasks".
- [ ] Opening the toggle lists one task button per line; Enter and Space toggle it and focus stays on it.
- [ ] A finding with exactly 1 task has no toggle and shows the task inline.
- [ ] The open set is kept per `findingId` for the page session and cleared on a new plan version.
- [ ] Bottleneck dependants show "`taskId` `taskTitle`" from the plan's tasks, or the ID alone when none matches.
- [ ] All six D6.5 states are built; Try again is absent for NotConfigured.
- [ ] Targets are at least 24 px and nothing is hover-only.

## Day 7a: plan versions

Status: draft, 2026-12-07, for gate 1. Plan:
[day7a-plan-versions.md](../plans/day7a-plan-versions.md); decision:
[ADR 0043](../adr/0043-linear-plan-version-history-with-restore-as-a-frozen-copy.md). Every value
comes from `PlanVersionListResponse`, `PlanVersionComparisonResponse` or `PlanVersionResponse`
(plan §3). The UI computes no differences: the API sends before, after and the difference.

### D7.1 Users, jobs and journey

The user is the delivery manager from the backlog item. "When I have tried a few changes, I want
to see what moved between two versions and go back to one of them, so I can try changes safely
and explain them."

```mermaid
flowchart LR
    Tab["Plan tab, current version"] --> V["Versions dialog"]
    V -- Compare --> C["Comparison dialog (child)"]
    C -- Close --> V
    V -- View --> R["Plan tab, read-only ?version=id"]
    R -- Back to current version --> Tab
    V -- Restore --> K{{"Confirm restore"}}
    R -- Restore this version --> K
    K -- Restore --> N["Plan tab, new current version"]
    K -- Cancel --> V
```

### D7.2 Where it sits

The Plan tab summary row gains, right after the summary line, the text "Version {number}" and a
tag "Current" (or "Read-only"), then a quiet **Versions** button with the `history` icon. There is
no new route: viewing an older version adds `?version={versionId}` to the Plan tab URL, so Back
and a shared link work. No `?version` means the current version.

```
| Plan   5 epics · 18 stories · 52 tasks · 412 h   Version 3 [Current]   [⟲ Versions]       |
```

### D7.3 Versions dialog (`plan-versions-dialog`, Dialog size lg, heading "Plan versions")

```
+------------------------------------------------------------------------------------------+
| Plan versions                                                                        [x] |
| Every change saves a new version. Older versions are read-only.                          |
|                                                                                          |
| Compare [Version 2 v] with [Version 3 v]  [Compare]                                      |
|                                                                                          |
| Version | Made by                      | Created            | Actions                    |
| 3       | Pin change: 2 tasks  [Current]| 7 Dec 2026, 14:20  | [View]                     |
| 2       | Estimate edit: T14 40 → 56 h | 7 Dec 2026, 14:12  | [View] [Restore]           |
| 1       | Planning run                 | 7 Dec 2026, 13:55  | [View] [Restore]           |
+------------------------------------------------------------------------------------------+
```

- **Made by** (from `origin` plus details): "Planning run"; "Estimate edit: {taskId}
  {fromHours} → {toHours} h" (`estimateChange`); "Pin change: {n} tasks" (`pinChangeCount`);
  "Applied suggestion" (`appliedSuggestionId` set); "Restored from version {restoredFromVersionNumber}".
- The current row shows the tag "Current" (text, not colour) and no Restore. The row being viewed
  on the page has `aria-current="true"` and the tag "Viewing".
- Compare selects list every version as "Version {number}". Defaults: the version before the
  current one, and the current one. Choosing the same version in both shows the inline error
  "Choose two different versions." under the form and keeps Compare disabled.
- The table is the design-system Data table; below 600 px it becomes the Record list (version and
  tag on the first line, Made by, Created, then the buttons).

### D7.4 Comparison dialog (`plan-version-comparison`, child Dialog, size lg)

Heading "Version {fromNumber} → version {toNumber}". Three sections, each an h3; each says "No
changes." when its list is empty.

```
| Version 1 → version 3                                                                 [x] |
| Tasks that changed (h3)                                                                  |
| Task                  | Before                 | After                    | Hours        |
| T14 Payment gateway   | Asha Rao               | Ben Ortiz                | 40 → 56 h    |
| T21 Search index      | Unassigned             | Chen Li                  | 24 h         |
| Hours per person (h3)                                                                    |
| Person      | Before   | After    | Difference                                           |
| Asha Rao    | 250 h    | 210 h    | −40 h                                                |
| Ben Ortiz   | 120 h    | 176 h    | +56 h                                                |
| Gaps and risks (h3)                                                                      |
| Added:   ⚠ Overloaded: Ben Ortiz                                                         |
| Removed: ⚠ Unassignable: T21 Search index                                                |
|                                                                        [Close]          |
```

- Before and After list the people on `fromAssignments` / `toAssignments` with their hours when a
  task is split; "Unassigned" when empty.
- Hours shows "{fromEstimatedHours} → {toEstimatedHours} h" when they differ, else the hours once.
- Difference shows `differenceHours` with a sign character ("+56 h", "−40 h", "0 h"); the sign is
  text, colour is not used.
- A null `memberName` shows "Former member".
- Risks use the D6 icons and labels: "{kind label}: {subject}", subject from `taskId`
  `taskTitle`, `memberName` or `skillName`.

### D7.5 Read-only view (Plan tab with `?version`)

A one-line banner sits above the Gaps and risks region: the `history` icon, text in
`--color-text` on `--color-row-selected`, `--radius-sm`, buttons secondary (Back) and quiet
(Restore). It is not an Inline alert (that pattern is for errors). Existing tokens only.

```
| ⟲ You are viewing version 1 of 3. It is read-only.  [Back to current version] [Restore this version] |
```

- The tree, People table, charts, filters and the details dialog work as usual.
- Not offered: the estimate edit and pin controls in the details dialog, the Suggestions region,
  and "Start new run". The details dialog says "Read-only: this is version {number}."
- Gaps and risks show the computed findings. Explanations and commentary show only if they were
  stored for that version; otherwise "Explanations are written for the current version." No
  model request is sent for an older version.
- When the version is the only one, "Restore this version" is absent (it is the current one).

### D7.6 Restore confirmation (ConfirmDialog, `confirmVariant="primary"`)

- Heading: "Restore version {n}?"
- Message: "Version {next} is saved with the plan of version {n}, exactly as it was then: the
  team, hours and pins of that time. Versions {n+1} to {current} stay in the list."
- Buttons: Cancel (initial focus), **Restore** (busy "Restoring…"). Restore is not destructive:
  nothing is deleted, so the primary variant is used, not danger.
- From the Versions dialog the confirmation is inline in the dialog (two-level rule): the row
  turns into the message with Cancel and Restore.
- On success: the dialogs close, `?version` is removed, the page shows the new current version and
  the polite status says "Version {next} is now current, restored from version {n}." Focus goes
  to the Versions button.

### D7.7 States

| Where | State | Shown |
|---|---|---|
| Versions dialog | Loading | Skeleton rows (3) with "Loading versions…" |
| Versions dialog | Error | Error state "Versions could not be loaded." + Try again |
| Versions dialog | Empty (no plan) | The button is not shown: the tab has its own no-plan state |
| Versions dialog | One version | Table with one row; compare form disabled; note "Compare and restore need at least two versions." (linked by `aria-describedby`) |
| Comparison | Loading | Skeleton rows with "Comparing…"; Close works |
| Comparison | Error | Error message from ProblemDetails + Try again |
| Comparison | No changes | Each section "No changes." |
| Restore | Busy | Button "Restoring…", both buttons disabled |
| Restore | 409 stale | Inline error "The plan has changed since you opened it. Reload it and try again." + Reload (reloads the list) |
| Restore | 400 current | Inline error "Version {n} is already the current version." |
| Read-only view | Version not found (404) | Error state "This version does not exist in this project." + Back to current version |

### D7.8 Keyboard and focus

- Summary row: Versions button follows the filters toggle in tab order.
- Versions dialog: initial focus on the heading; order: close, From select, To select, Compare,
  then per row View, Restore. Esc closes; focus returns to the Versions button.
- Comparison: initial focus on its heading; Esc or Close returns focus to the Compare button.
- View: the dialog closes; focus goes to the banner text (`tabindex="-1"`), which a polite live
  region also announces. Back to current version returns focus to the Versions button.
- All buttons ≥ 24 px; nothing is hover-only.

### D7.9 Components

- `plan-versions-dialog` (dumb). Inputs: `versions` (`PlanVersionSummaryResponse[]`),
  `viewingVersionId`, `viewState`, `restoreState` (`idle | busy | error`), `restoreError`.
  Outputs: `compareRequested({fromId, toId})`, `viewRequested(versionId)`,
  `restoreRequested(versionId)`, `retryRequested`, `closed`.
- `plan-version-comparison` (dumb). Inputs: `comparison` (`PlanVersionComparisonResponse`),
  `viewState`. Outputs: `retryRequested`, `closed`.
- `read-only-version-banner` (dumb). Inputs: `number`, `latestNumber`, `canRestore`. Outputs:
  `backRequested`, `restoreRequested`.
- `PlanVersionsStore` (`data-access/plan-versions.store.ts`): list, compare, restore; on restore
  success it tells `PlanStore` to load the new version.
- Shared changes: `ConfirmDialog` gets `confirmVariant` (`danger` default, `primary`); `Icon` gets
  `history` (Lucide). No new tokens.

### D7.10 Checklist

- [ ] Versions button and "Version {n}" tag show in the summary row; the tag is text.
- [ ] The table lists versions newest first with Made by copy from D7.3; Current has no Restore.
- [ ] With one version, compare and restore are disabled and the reason is shown and linked.
- [ ] Same version in both selects shows the inline error and Compare stays disabled.
- [ ] Comparison shows the three sections with API values only; signs are text; "Former member" for null names.
- [ ] Read-only view hides edit, pin, Suggestions and Start new run, and sends no model request.
- [ ] Restore confirmation uses the primary variant, Cancel has initial focus, and focus lands on the Versions button after success.
- [ ] Every D7.7 state renders with its copy; the 409 path offers Reload.
- [ ] Keyboard order as D7.8; Esc returns focus to the opener; targets ≥ 24 px.
- [ ] Below 600 px the versions table is the Record list and dialogs are full-width sheets.

### D7.11 Open questions

1. Restore copies the frozen team (ADR 0043); a removed person shows as "Former member". Confirm.
2. The read-only view sends no model request, so an old version without stored explanations
   shows none. Confirm.

## Tree toolbar: where Expand all and Collapse all live

Status: 2026-12-08, a layout fix from a user report. It supersedes the placement in §5.1, §5b.2
and §5b.9 (those lines now point here). No new tokens, no contract change.

### T1 Problem and decision

Expand all and Collapse all sat at the right end of the filter bar, directly above the "Gaps and
risks" region, so users read them as controls for that region. They act only on the plan tree.
The filters stay in the fixed bar, because they apply to the tree and the findings alike.

Decision: a **tree toolbar** directly above the tree grid, inside the scroll root, in the
Breakdown view only. It has a visible heading that names the tree, and the two buttons.

```
1440 px, Breakdown, populated
| [Search ____] [Assignee v] [Layer v] [Status v]   Clear filters                   |  fixed
|-----------------------------------------------------------------------------------|
| v Gaps and risks (5)                                                              |  scroll root
|   ...findings...                                                                  |
| v Suggestions (2)                                                                 |
|   ...                                                                             |
|-----------------------------------------------------------------------------------|
| Plan breakdown                                     [Expand all] [Collapse all]    |  toolbar
| Name                 Layer  Assigned to  Tasks  Hours  Status                     |  sticky header
| v E1 Candidate intake ...                                                         |

390 px (the buttons wrap under the heading only when they do not fit)
| Plan breakdown                     |
| [Expand all] [Collapse all]        |   (usually one line: heading left, buttons right)
| v E1 Candidate intake       260 h  |
```

- **Heading**: h3 "Plan breakdown", the same words as the grid's `aria-label`, so the buttons
  read as part of that table. It is the sibling of the h3s "Gaps and risks" and "People".
- **Buttons**: quiet `rmButton`, visible text "Expand all" and "Collapse all". The accessible
  names add the scope and contain the visible text (WCAG 2.5.3):
  - "Expand all" → `aria-label="Expand all epics and stories"`
  - "Collapse all" → `aria-label="Collapse all epics"` (stories keep their own state, §5.1)
- **Container**: `<div class="toolbar" role="group" aria-labelledby="{heading id}">` so a screen
  reader says "Plan breakdown, group" before the buttons. The h3 is inside it.
- **Layout**: `display: flex; flex-wrap: wrap; justify-content: space-between; align-items:
  center; gap: var(--space-2)`; padding `--space-2` top and bottom, aligned with the tree's left
  edge. No border: whitespace groups it, like the findings regions. The toolbar scrolls with the
  content (the filters are the only fixed controls); the tree's sticky header still sticks at
  `top: 0`.
- **No "More view actions" menu**: it is removed at every width. The filter bar below 1200 px is
  Search, "Filters ({n})", "Clear filters".

### T2 States

| State | Toolbar |
|---|---|
| Loading, run, failed, no plan | Not rendered (the tree is not) |
| Empty plan (`hasNoTasks`) | Not rendered |
| Filters match nothing | Not rendered: no tree, so no dead buttons. The empty state keeps "Clear filters" |
| Charts view | Not rendered. Expansion does not apply to charts |
| Read-only older version | Rendered; expanding is a view setting, not a write |
| Updating (`aria-busy`) | Rendered and enabled; the expansion state is local |
| Populated | Rendered above the tree |

The toolbar renders with the tree, so it exists exactly when the tree does.

### T3 Keyboard and focus

- Tab order: ... filters → Clear filters → Gaps and risks stops → Suggestions stops → **Expand all
  → Collapse all** → tree grid (one stop) → People table.
- Enter and Space activate. Focus stays on the pressed button. No announcement: the
  `aria-expanded` changes on the rows are read when the user enters the grid, as before.
- The buttons do not move focus into the grid or change the row focused in it.
- Targets are at least 24 px high; the focus ring is visible.

### T4 Component changes (for the developer)

| Where | Change |
|---|---|
| `components/plan-tree-toolbar/` (new, presentational, OnPush) | No inputs. Outputs `expandAll`, `collapseAll`. Renders the group, h3 "Plan breakdown" and the two buttons. Unique heading id via `nextUniqueId` |
| `pages/plan-tab-page/plan-tab-page.component.html` | In the `@else` branch that renders `rm-plan-tree` (~line 252), render `<rm-plan-tree-toolbar (expandAll)="tree.expandAll()" (collapseAll)="tree.collapseAll()" />` immediately before `rm-plan-tree`. Remove `[offersTreeActions]`, `(expandAll)`, `(collapseAll)` from `rm-plan-filter-bar` (~lines 65, 68, 69). Import the new component |
| `plan-filter-bar.component.ts` and `.html` | Remove the `offersTreeActions` input, the `expandAll` and `collapseAll` outputs, `VIEW_ACTIONS`, `viewActions`, `pickViewAction`, the `OverflowMenu` import, and the two tree-action blocks (html lines 56-67). Update the class comment (no expand and collapse). Keep "Clear filters" in `.actions` |
| `plan-filter-bar.component.scss` | Check `.actions` still right-aligns Clear filters; drop rules only the removed buttons used |
| `plan-filter-bar.component.spec.ts` | Delete the tests at ~135 ("offers Expand all and Collapse all as buttons"), ~212 and ~222 (`offersTreeActions`, "More view actions"); remove the `expandAll` and `collapseAll` subscriptions (~36-37). Add: the bar renders no "Expand all", "Collapse all" or "More view actions" at wide and compact widths |
| `plan-tree-toolbar.component.spec.ts` (new) | Renders h3 "Plan breakdown" and a group labelled by it; accessible names are "Expand all epics and stories" and "Collapse all epics" while the visible text is "Expand all" and "Collapse all"; each click emits its output once |
| `plan-tab-page.component.spec.ts` | Add: the toolbar renders directly before the tree in Breakdown; not in Charts, empty plan, no-match or loading; clicking calls `tree.expandAll()` and `tree.collapseAll()` (rows expand or collapse); the filter bar has no such buttons. Update the check at ~759 to use the toolbar's accessible names |
| Layout audit | Re-run at 1440, 1024 and 390 px: no overlap, no horizontal scroll, targets at least 24 px |

### T5 Checklist

- [ ] The filter bar has no Expand all, Collapse all or "More view actions" at any width.
- [ ] The tree toolbar is the element directly before the tree grid, with h3 "Plan breakdown".
- [ ] Buttons show "Expand all" and "Collapse all"; accessible names are "Expand all epics and stories" and "Collapse all epics" and contain the visible text.
- [ ] The toolbar renders only with the tree: not in Charts, loading, empty plan or no-match.
- [ ] Expand all expands every epic and story; Collapse all collapses every epic; focus stays on the button.
- [ ] Tab order: Suggestions stops → Expand all → Collapse all → tree grid.
- [ ] At 390 px the toolbar fits or wraps with no horizontal scroll; targets are at least 24 px.
- [ ] No new tokens; spacing uses `--space-*` only.

### Change log (toolbar)

- 2026-12-08 Expand all and Collapse all moved from the filter bar to a tree toolbar above the
  tree (user report: they looked like controls for Gaps and risks).
