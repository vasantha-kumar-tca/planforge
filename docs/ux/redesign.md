# UX spec: Redesign (sidebar workspace, second pass)

Status: **Draft for Gate 1**, second pass (2026-12-01). The first pass was rejected. The user has
chosen a sidebar workspace and a new visual direction that replaces Drafting Table.

**Decision (2026-12-01): Direction D, Meridian Violet.** The user chose Meridian's styles with a
lighter version of Signal's colour. D keeps C's structure and character (rounded shapes,
segmented pill tabs, a white sheet on a tinted canvas, 56 px rows, a soft coral gap pill) and
replaces the teal with a lighter violet taken from Signal. Values and contrast: §9.1.

- **[D · Meridian Violet](visual-directions/redesign-d-meridian-violet.html) (chosen)**

The three directions offered before the decision stay as records:

- [A · Atlas](visual-directions/redesign-a-atlas.html)
- [B · Signal](visual-directions/redesign-b-signal.html)
- [C · Meridian](visual-directions/redesign-c-meridian.html)

All four share the same information architecture, layout, behaviour and copy (§2 to §8). They
differ only in tokens and surface treatment (§9).

Each preview is self-contained and opens on the Blueprint tab with sample data. It follows the
system light or dark setting and has a switch to change it.

## 0. What changed from the first pass

| Feedback | Where it is answered |
|---|---|
| 1. Information presentation | §3: the table replaces every accordion and disclosure. Each view is overview rows, then **one** details panel, with tabs for the major sections. A summary line comes first. Gaps, review progress and the primary action never scroll away. |
| 2. Clear, not clumsy | §5.1, §5.6: no cards inside cards. Grouping uses whitespace and alignment. One emphasis per row. Row actions appear on hover, focus or selection, plus one overflow menu. 4 sizes and 2 weights. 3-second test in §7. |
| 3. Vertical alignment | §5.2: one centre line per row, badges `inline-flex` on the text baseline, one row height per table. |
| 4. Sticky surfaces | §5.3: the sidebar, tab bar, table header and action bar are opaque, each with a divider. Focus rings inside them are inset. |
| 5. Links | §5.4: links never have an underline (updated 2026-12-15). They use the accent colour and weight 600; on hover the colour shifts to `--color-primary-hover` (plus an arrow on standalone links); focus shows the ring. Navigation is a clickable row. |
| 6. Text inside controls | §5.5: one control height, labels centred, text columns left-aligned, number columns right-aligned. |
| 7. Icons used sparingly | §5.6: one 16 px set. Edit and Delete are icon buttons with a tooltip and an accessible name. The origin icons are removed. |
| 8. One scroll area per view | §4: `.content[data-scroll-root]` at every width. The sample has 30 blueprint rows, so the table scrolls at 2560 × 1440. |

## 1. Users and jobs

| Role | Job on these screens | Source |
|---|---|---|
| Delivery manager | Create a project, add requirement documents, start planning, approve the blueprint, read the plan | Blueprint §2, §7 |
| Solution architect | Review the tech blueprint: check each choice, read the evidence, swap a choice | Blueprint §7 (checkpoint 1) |

**Open question (carried):** the backlog item does not say whether the architect and the
delivery manager are the same person in a demo. The design works either way: there is no
role-based UI.

## 2. Journey and screen map

```mermaid
flowchart LR
  P[Projects] -->|row| D[Project · Documents]
  D -->|Start planning| R[Blueprint · running]
  R --> B[Blueprint · review]
  B -->|Approve blueprint| L[Plan · running]
  L --> PL[Plan · ready]
  B -->|row| PNL[Details panel]
  PL -->|row| TPNL[Task details panel]
```

| Route | Page (smart component) | Tabs |
|---|---|---|
| `/projects` | `ProjectsPage` | none |
| `/projects/:projectId` | redirect only, `replaceUrl` | Status `AwaitingBlueprintReview` goes to `blueprint`, `PlanReady` goes to `plan`, anything else goes to `documents` |
| `/projects/:projectId/documents` | `ProjectDocumentsPage` | Documents |
| `/projects/:projectId/blueprint` | `ProjectBlueprintPage` | Blueprint |
| `/projects/:projectId/plan` | `ProjectPlanPage` | Plan |
| `/resource-pool` | `ResourcePoolPage` | none |
| `/skills` | `SkillsPage` | none |

The document title is "{tab} · {project name} · ReqMapper", or "{page} · ReqMapper" outside a
project.

## 3. Information architecture: what replaces each accordion or stack

| Today, or in the first pass | Problem | Replacement |
|---|---|---|
| Planning run: a stack of choice items, each with an "Evidence (n)" `<details>` (planning-run.md §5.4) | Evidence is hidden, the stack is long, the user cannot compare rows | **Review table**, one row per choice (§6.4). The evidence is in the **details panel**, with every quote shown in full. The table has no disclosure. |
| First pass: an "Evidence (n)" button column and a "Swap" button on every row | The same button is repeated 28 times, and the eye has no rest | The technology cell opens the panel. Swap is an icon button shown on hover, focus or selection, with the overflow menu "More actions for {layer}" next to it. |
| Project page: Planning, Documents and Add requirements stacked as panels | The primary action sits below the fold, with panels inside a page panel | **Route tabs** Documents, Blueprint and Plan (§6.2). Each tab has a summary line and its own action bar. |
| Documents: a "Paste text" disclosure (first pass B9) | A hidden input | The paste field is always visible in the Add requirements column (§6.3). B9 is dropped. |
| Fit-to-screen panels on Skills and Projects | A second scroll area inside the page | Retired. Each view has one scroll root (§4). |
| Alias suggestions: a card per suggestion with Confirm, Edit and Reject on every card (resource-pool.md §8) | Cards inside a panel, three buttons repeated on each card | A table on the Skills page (§6.7). Confirm is a text button on each row (it is the row's one emphasis). Edit is a pencil icon button and Reject is in the overflow menu. |
| Narrow record cards for projects, members and documents | Cards inside a panel | The same table at every width. Below 600 px each row becomes a two-line list row (§6.4 narrow). |
| Plan: an Edit button on every task row (planning-run.md §5.8) | A repeated button | A pencil icon button "Edit estimate for {task}" on hover, focus or selection. The task details panel holds the rest (§6.5). |

Always visible, never behind a disclosure:

- the summary line;
- potential gaps (a badge in the row and a count in the summary);
- review progress (in the action bar);
- the primary action (in the action bar).

## 4. Layout and the one scroll root

Every view is the same grid inside the workspace column:

```
┌ sidebar ┬──────────────────────────────────────────────┐
│         │ view header (h1, meta, Edit)       fixed     │
│         │ tab bar (project views only)       fixed     │
│         │ summary row (h2 + summary line)    fixed     │
│         │ ┌ .content [data-scroll-root] ──┬ details ─┐ │
│         │ │ table header (sticky)          │ panel    │ │
│         │ │ rows …                         │ (≥1200)  │ │
│         │ └────────────────────────────────┴──────────┘ │
│         │ action bar                         fixed     │
└─────────┴──────────────────────────────────────────────┘
```

- **L1. One scroll root.** `html` and `body` never scroll (`overflow: hidden`). The only
  scrolling element is the view's `.content`, marked `data-scroll-root` in previews. It is the
  same element at 390, 1280, 1920 and 2560 px. In the app it is the `<div class="content">` in
  the page component's template.
- **L2. Fixed rows sit outside the scroll root.** The header, tab bar, summary row and action bar
  are grid rows, not `position: sticky`, so they cannot be scrolled under. Only the table header
  is sticky, at `top: 0` inside the scroll root.
- **L3. Details panel.** From 1200 px it is a sibling grid column (19 rem at 1200–1439 px, 19.5
  rem in C; 20 rem in A and B, 21 rem in C, at 1440–1919 px; 28 rem from 1920 px) and is
  non-modal. Below 1200 px it is a sheet: from the right edge at 600 to 1199 px, from the
  bottom at < 600 px, both modal with a scrim. The panel is a flex column: a fixed head (title,
  Close), a **panel body** and a fixed **panel footer** (Reviewed checkbox, Swap technology) with
  an opaque background and a divider on top. The panel body is the **one allowed second scroll
  area** (`overflow: auto; overscroll-behavior: contain`): it scrolls only when its content is
  taller than the panel, and the footer actions are never clipped or hidden behind the action
  bar.
- **L4. Breakpoints.**
  - Narrow < 600: top bar plus drawer.
  - Medium 600–1023: rail with short visible labels.
  - Wide 1024–1199: expanded sidebar, panel as a sheet.
  - Wide-panel 1200–1919: panel as a column.
  - Ultrawide ≥ 1920: the Why column, a 28 rem panel and wider gutters.
- **L5. Use the width.** The Source column appears at ≥ 1440 px and the Why column at ≥ 1920 px.
  Nothing is capped to a narrow centre column. The one cap is a line-length cap: from 1920 px
  the Blueprint table is at most 92 rem wide and Technology is a fixed 22 rem, so the Why column
  stays a readable line (about 80 characters) at 2560 px instead of stretching. The Documents tab places the table and Add
  requirements side by side from 1024 px.
- **L6.** `scroll-padding-top` on the scroll root equals the table header height plus 8 px, so a
  focused row is never hidden under the sticky header (WCAG 2.4.11).
- **L7.** Every grid or flex child that holds text has `min-width: 0`, so long names truncate
  with an ellipsis and never widen the page.

## 5. Visual rules (all directions)

### 5.1 Type and emphasis

- One family for text. B adds a monospace face for numbers and file metadata.
- **4 sizes, 2 weights (400 and 600).** The roles are:
  - caption and table header: size 1;
  - body: size 2;
  - h2 and h3: size 3;
  - h1: size 4.
  B's large summary numbers use size 4.
- Links use 600 as the "medium" step, so there is no third weight.
- **One emphasis per row:**
  - in the blueprint table it is the technology name (in the text colour; B also sets it in weight 600);
  - the layer is muted;
  - the source is muted;
  - the only coloured element is the Potential gap badge.
- No all-caps labels, no eyebrows, no numbering that is not a sequence.

### 5.2 Alignment

- Every cell has `vertical-align: middle`. Badges, checkboxes and icon buttons are `inline-flex`
  or `inline-grid` and centred on the same line as the text.
- One row height per table: A 44 px, B 48 px, C 56 px. Header 36 to 40 px. Cells never wrap
  (`white-space: nowrap`, ellipsis); the full text is in the panel.
- Narrow list rows are a fixed 64 px (68 px in C), with two 24 px lines and the badge centred
  across both.
- One side gutter per view: the header, tabs, summary, filters, error rows, action bar and the
  content share it, so every left edge lines up. 16 px below 600, 12 px from 600 to 1439 (a table
  keeps its full names beside an open panel), 24 px from 1440, 32 px from 1920. It is the
  `inline-inset` mixin in `styles/_view-inset.scss`. The project header centres its row on
  `--size-view-header-height`; the back text, title and meta share a baseline.

### 5.3 Sticky and fixed surfaces

- The sidebar, tab bar, summary row, action bar and table header each have an **opaque**
  background token, never transparent or blurred, and a 1 px divider in `--color-divider`. The
  divider is below the tab bar and table header and above the action bar.
- **Table header.** The table uses `border-collapse: separate; border-spacing: 0`. Each header
  `th` is `position: sticky; top: 0; z-index: 3`, has an opaque background token with
  `background-clip: padding-box`, and draws its divider **inside** the sticky cell as
  `box-shadow: inset 0 -1px 0 var(--color-divider)` (no `border-bottom`), so nothing from the
  rows shows through the header or its divider mid-scroll. A row that is half under the header
  while scrolling is normal; it is covered, not overlapped.
- Focus rings inside the tab bar and sidebar are inset (`outline-offset: -2px` to `-4px`), so the
  container never clips them and nothing shows through.
- Row actions sit inside rows. Tooltips open below the control so the sticky header never
  covers them, and render in the top layer, so no row, table, dialog or the page edge clips
  them; they move sideways or above when there is no room (design-system *Icon button tooltip*;
  this replaces the earlier `tooltipAlign="end"` rule).

### 5.4 Links

- Inline and standalone links: `--color-link`, weight 600, no underline in any state (user
  decision, 2026-12-15). On hover the colour shifts to `--color-primary-hover`; on focus the
  focus ring shows. Standalone links ("Go to the blueprint") also show a trailing → on hover
  and focus.
- **Not by colour alone (1.4.1).** At rest a link differs from body text by weight as well as by
  colour, and every link sits alone or at the start of a line, never inside a sentence of the
  same weight. Rule: no inline links inside 600-weight text.
- **Navigation rows.** A whole Projects row is clickable. The project name is the real `<a>`
  (in `--color-link`, no underline, colour shift on hover, focus ring), so keyboard and screen-reader users have
  one link per row.

### 5.5 Controls

- Buttons and inputs share one height per direction: A and B 36 px, C 40 px. Labels are centred
  (`inline-flex`, `align-items` and `justify-content: center`, `line-height: 1`).
- Icon buttons are 32 × 32 px, so the target is at least 24 × 24 (2.5.8).
- Text columns align left; number columns (Pool holders, Weeks, Documents, Size, Hours,
  Utilisation) align right with `tabular-nums`.
- Number columns are sized to their content, not to a long header. A long header gets a short
  visible label and keeps the full name for assistive tech and as a `title`: the Blueprint
  "Holders" header is `<th title="Pool holders"><span aria-hidden="true">Holders</span><span
  class="sr-only">Pool holders</span></th>`. The full name is also in the details panel.

### 5.6 Icons

- One set: 16 px, 1.6 stroke, `currentColor`, `aria-hidden="true"`.
- **One icon-to-label gap: 8 px** (`--gap-icon`, proposed token `--space-icon-gap`) everywhere an
  icon sits next to text: buttons, links, tabs and tab notes ("Requirements ⚠ Needs detail"),
  badges, the summary, sidebar items, the Reviewed checkbox label and the confirm list. Each of
  these is `inline-flex; align-items: center; gap: var(--gap-icon)`; no element relies on a
  space character for that gap.
- Used only for:
  - navigation (sidebar);
  - warning (potential gap, needs review);
  - done (Ready, plan ready);
  - icon buttons: pencil (Edit), trash (Delete), swap, more, close, menu, back, upload.
- **Edit** is always the pencil and **Delete** always the trash. Both are icon buttons with:
  - `aria-label` "{Edit|Delete} {thing name}";
  - a visible tooltip on hover and keyboard focus (`data-tip` in previews, `rm-tooltip` in the
    app). The tooltip is never the only way to learn the action: the overflow menu and the
    details panel name it in text.
- **Removed:** the origin icons (lock, star, bulb). Source is quiet text.

### 5.7 Grouping

- No card inside a card and no border used only to group. The details panel is separated by one
  divider line. The Add requirements column is separated by whitespace (32 px gap) and its
  heading.
- The only bordered shapes are the dashed drop zone, inputs, secondary buttons and C's view
  sheet. The sheet is the single surface on the canvas, not a card inside one.

## 6. Screens

### 6.0 App shell

Components: `AppShellComponent` (presentational) with `SidebarNavComponent`.

- A skip link "Skip to main content" targets `main#main` (`tabindex="-1"`).
- Sidebar is `aside` with `nav aria-label="Main"`: Projects, Resource pool, Skills, each with an
  icon and a label. The current item has `aria-current="page"` and an accent marker; the marker
  is not colour alone because the item is also weight 600 and on a filled background.
- The collapse button at the foot reads "Collapse sidebar" or "Expand sidebar" and has
  `aria-expanded`.
  - Rail (600 to 1023 px, or on request): visible short labels Projects, Pool, Skills under the
    icons. Full names remain for assistive tech.
  - < 600 px: a top bar with a "Menu" button that opens a modal drawer. Focus goes to the first
    link. Escape, the close button or the scrim close the drawer, and focus returns to Menu.

### 6.1 Projects (`/projects`)

```
Projects                                              [Create project]
3 projects · ⚠ 1 blueprint to review
┌ Name ────────────┬ Next step ─────────────┬ Weeks ┬ Documents ┬ Updated ┬────┐
│ TalentFlow AI    │ ⚠ Review the blueprint │    16 │         1 │ 1 Dec   │ ✎ 🗑│ (on hover/focus)
│ Billing portal   │ ✓ Plan ready           │    12 │         2 │ 28 Nov  │    │
```

- Components: `ProjectsPage` (smart), `ProjectTableComponent` (inputs `projects`; outputs
  `edit`, `delete`).
- Data:
  - `ProjectSummaryDto` gives `name`, `durationWeeks`, `documentCount` and `updatedAt`.
  - No "Next step" column (B7 is out).
  - The summary counts are list lengths of those fields.
- The row is clickable; the name is the link. Edit and Delete are icon buttons on hover, focus or
  selection: "Edit project {name}" and "Delete project {name}". Delete opens the existing confirm
  dialog.
- At < 600 px a row shows the name above and the next step below, with the actions always
  visible.
- States:
  - Empty: "No projects yet. Create one to add requirements." plus the Create project button.
  - Loading: 5 skeleton rows at the row height.
  - Error: an inline alert above the table with "Try again".

### 6.2 Project frame

> **Approved change (2026-12-15, gate 1):** the tabs become checkpoint steps (1 Requirements,
> 2 Blueprint, 3 Plan) with locked steps and a route guard; see
> [project-checkpoint-steps §6.2](../plans/project-checkpoint-steps.md#62-step-nav-frame-replaces-route-tabs)
> and the [Step nav pattern](design-system.md#step-nav). Step 1 and its h2 read "Requirements"
> (the route stays `/documents`). Where this section says "tab", "Documents" (as the tab name) or
> `aria-label="Project sections"`, read "step", "Requirements" and `aria-label="Project steps"`.
> The app never moves the user to Blueprint on its own: when the blueprint is ready the step
> unlocks, the live region says "The blueprint is ready for review." and the action bar offers
> "Review the blueprint".

Components: `ProjectFrameComponent` (presentational: header and tabs; content projection for the
tab).

- Header:
  - a breadcrumb back link "Projects" (at < 600 px only the back arrow, named "Back to projects");
  - h1 with the project name (`tabindex="-1"`);
  - meta "{durationWeeks} weeks · {documentCount} documents";
  - a pencil "Edit project {name}".
- Tabs are `nav aria-label="Project sections"` with links that carry `aria-current="page"`. They
  are not ARIA tabs, because each tab is a route.
  - Each tab may carry a quiet note: Documents shows the count; Blueprint shows the quiet text "Ready to approve" (no icon)
    when the run status is `AwaitingBlueprintReview`. Waiting for approval is normal, not a problem, so it never uses the warning icon. At < 600 px the note is
    visually hidden text "(ready to approve)".
  - On arrival at a project (the first tab shown after the project loads), focus goes to the
    project's h1. On a later tab switch, focus moves to that tab's h2 and the scroll root resets
    to the top.
- The frame loads the project. A tab page has no loading or failed state for the project itself.
- Summary row: the tab's h2 (visually hidden at < 600 px) and the summary line.
- Action bar: `footer` with an `aria-label` per tab. It holds the progress text and the tab's
  one primary action.

### 6.3 Documents tab

> **Approved change (2026-12-15, gate 1):** this tab is step 1 "Requirements" (h2 "Requirements";
> route `/documents`). New empty and populated layouts, one h3, the run panel for pre-blueprint
> progress, and Start planning unavailable without a ready document; see
> [project-checkpoint-steps §6.3](../plans/project-checkpoint-steps.md#63-documents-tab-documents-pagesdocuments-tab-page).
> Where the text below says h2 "Documents", read "Requirements"; the summary still counts documents.

Synced with the build on 2026-12-02 (`pages/documents-tab-page/`). Product-owner decisions are
marked **(PO)**.

- **Page**: `DocumentsTabPageComponent` (smart). Presentational parts: `DocumentsSummaryComponent`,
  `DocumentListComponent` with `DocumentRowComponent`, `PasteTextFormComponent`, shared
  `FileDropZone`, `EmptyState`, `ActionBar`, `ConfirmDialog`.
- **Summary row**: h2 "Documents" and the summary "{n} documents · ✓ {n} ready". "{n} processing"
  and "⚠ {n} failed" are added only when the count is above 0 **(PO: ✓ for ready, ⚠ for
  failed)**. The counts are counts of rows by the stage the API reports.
- **Left: the document table.** Columns:
  - Name (row header; long file names break only at `_`, `.` or `-`);
  - Size (number, right);
  - Stage (processing status with icon and text, plus a live note while the API processes it);
  - actions: a trash icon button "Delete {file name}" on hover, focus or selection. While a file
    uploads or after it failed, the row shows quiet text buttons instead: Cancel, Retry, Remove or
    Refresh status, each with an accessible name that includes the file name.
- **Right: Add requirements (PO: always visible).** From 1024 px it is a side column
  (`--size-panel-wide`); below 1024 px it sits under the table. With no documents it moves to the
  left. It is grouped by whitespace and its h3 "Add requirements", with no border, and holds two
  blocks, each with an h4:
  - "Upload files": the drop zone with "Choose files" and the hint "Accepted: {extensions}. Up to
    {size} per file." (both from the API's upload rules);
  - "Paste text": a text area labelled **"Requirements text"** with the hint "Paste plain text or
    Markdown.", and the primary button "Add text" (busy label "Adding…").
  - This column is not in a details panel. §6.3 wins over the plan's DetailsPanel line **(PO)**.
- **Error slot** (above the action bar, `role="alert"`):
  - the run could not be read: "The ReqMapper API did not respond. Check that it is running, then
    try again." with the button **"Try again"** **(PO)**;
  - Start planning failed: the API's message, with no Try again (the user presses Start planning
    again).
- **Action bar** ("Documents actions"). It appears only once the planning run has been read
  **(PO)**; while the run is read, or after the read failed, there is no action bar.
  - No run: a note and **Start planning** (primary, busy label "Starting…"). The note reads
    "{n} documents ready", or **"Planning needs at least one ready document."** when none is
    ready **(PO)**. With no ready document the note is the button's `aria-describedby`. After
    the API accepts the start, the app goes to the Blueprint tab.
  - A run exists: the standalone link "Review the blueprint" →.
- **States**:
  - Empty: h3 "No documents yet" and "Add a requirements document to start." Add requirements
    moves to the left.
  - Loading: none of its own; the frame loads the project and its documents.
  - Error: the error slot above.
  - A failed document shows ⚠ "Failed" with the API reason as the Stage detail.
- **Delete**: the confirm dialog "Delete {file name}?" with "The document and its uploaded file
  will be removed from {project}. This cannot be undone." (plus "Processing stops." while it
  processes); buttons Delete (busy "Deleting…") and Cancel. Cancel returns focus to the row's
  trash button; after a delete focus goes to the first action of the next row (or the previous
  row when it was the last), or to the drop zone when none is left.
- **Focus**: arrival on the project focuses the h1 (§6.2); a switch to this tab focuses the h2.

### 6.4 Blueprint tab (checkpoint 1)

```
Technology blueprint   30 technologies · ⚠ 2 potential gaps · 26 to review · 1 swap pending
┌Reviewed┬ Layer ─────┬ Technology ──────────────────────────────────┬ Source ──┬ Holders ┬ Why ─┬──────┐
│   ☑    │ Hosting    │ Microsoft Azure                              │ Mandated │       3 │ …    │      │
│   ☐    │ Identity   │ OAuth 2.0 / OpenID Connect [⚠ Potential gap] │ Mandated │       0 │ …    │ ⇄ ⋯  │ ← selected
│   ☐    │ Messaging  │ RabbitMQ [Swap pending]                      │ Your ch. │       – │ …    │ ✎ ⋯  │
└────────┴────────────┴──────────────────────────────────────────────┴──────────┴─────────┴──────┴──────┘
[ 4 of 30 reviewed ▬▬───── · 1 swap pending ]                                [Approve blueprint]
```

Components:

- `ProjectBlueprintPage` (smart, store);
- `BlueprintSummaryComponent` (input `choices`);
- `BlueprintTableComponent` (inputs `choices`, `reviewed`, `selectedLayer`; outputs `select`,
  `toggleReviewed`, `swap`);
- `ChoiceDetailsComponent` (inputs `choice`, `reviewed`; outputs `toggleReviewed`, `swap`,
  `close`);
- `ReviewActionBarComponent` (inputs `reviewedCount`, `total`, `swapCount`, `busy`; output
  `approve`).

Data:

- Each row is one blueprint choice from the run DTO:
  - `layer`;
  - `technology`;
  - `origin` (Mandated, Preferred, Pool-aligned, Recommended);
  - `poolHolderCount`;
  - `potentialGap`;
  - `skillName`;
  - `rationale`;
  - `evidence[]` (`quote`, `documentName`, `location`).
- The UI calculates no coverage. The gap badge shows exactly when `potentialGap` is true. The
  summary counts are list lengths of the API flags.
- A swapped row shows the user's technology and "Your choice". Pool holders show "–", read as
  "Known after you approve", because the API recalculates holders after approval.

Columns, in order:

1. **Reviewed**: visible header "Reviewed"; each row has a checkbox named "Reviewed: {layer}".
2. **Layer**: row header, muted.
3. **Technology**: a button that opens the panel (`aria-expanded`, `aria-controls="details"`).
   The whole row is clickable too. The status chip sits **inline after the name** (there is no
   separate Status column): "⚠ Potential gap" or "Swap pending", nothing when the row is covered.
   The chip never shrinks; the name truncates only if it must. Technology never truncates at
   ≥ 1280 px, with the panel open, for the longest names in the sample data.
4. **Source**: muted text, ≥ 1440 px.
5. **Holders**: pool holder count, right-aligned, column sized to the number (§5.5); accessible
   name and `title` "Pool holders".
6. **Why**: one truncated line, ≥ 1920 px. From 1920 px the table is at most 92 rem wide and
   Technology is 22 rem, so Why is capped at a readable line length at 2560 px (L5).
7. **Actions**: Swap icon button "Swap {layer}" (or pencil "Edit swap for {layer}") and "More
   actions for {layer}". Hidden until hover, `:focus-within` or selection; always visible under
   `(hover: none)` and in forced colours.

At 1200–1439 px the panel is 19 rem and gutters and cell padding are tighter (12–16 px side
padding, 8 px cell padding) so Technology keeps its full name.

Overflow menu (one shared `role="menu"`):

- Open details;
- Swap technology (or Edit swap);
- Mark as reviewed (or Mark as not reviewed);
- for a swapped row, Undo swap.

Arrow keys move through the items. Escape closes the menu and returns focus to the trigger; Tab
closes it.

Details panel (`aside aria-labelledby`):

- h3 with the layer and a close icon button "Close details".
- A fact list: Technology, Source, Pool holders, Skill, Status. When the row is covered, Status
  reads "Covered by the pool".
- **Why**: the full `rationale`.
- **Evidence**: every quote as `figure > blockquote + figcaption` "{documentName}, {location}".
  With no evidence it reads "No quote from the documents for this choice." File names wrap
  only at separators (`_`, `.`, `-`, via `<wbr>`), never mid-word.
- A **panel footer**, always visible (L3): the **Reviewed** checkbox first, then **Swap
  technology**. There is one review state per row, shown by two controls with the same label
  (row checkbox and panel checkbox); changing either updates both.
- Opening the panel moves focus to its h3. Escape or Close returns focus to the technology
  button of that row.
- At ≥ 1200 px the panel opens beside the table and the selected row stays highlighted with an
  inset accent bar.
- With no selection at ≥ 1200 px, the first row with `potentialGap` opens by default, so the
  first thing a reviewer reads is a risk. The previews do this for Identity.

Swap dialog and Mandated confirm: unchanged from planning-run.md §5.4 (dialog, copy, validation).

Action bar:

- "{n} of {total} reviewed", a thin meter (decorative, `aria-hidden`), "· {n} swap(s) pending",
  and **Approve blueprint**.
- Approve is always enabled, but approving with **open items** asks first (approval item, §13
  item 7). Open items are: rows with `potentialGap`, rows not marked as reviewed, and pending
  swaps. With none, Approve submits directly.
- The confirm is a native modal `<dialog>` (`showModal`, `aria-labelledby`):
  - h2 "Approve with open items?";
  - "Planning starts from this blueprint. These items are still open:";
  - a list: "⚠ Potential gap: {layer}, {technology}" per gap; "{n} technologies not marked as
    reviewed: {first three layers} and {n} more"; "⇄ Swap will be applied: {layer}, {from} to
    {to}" per swap;
  - **Keep reviewing** (default focus) and **Approve anyway** (primary).
- Keep reviewing closes the dialog and opens the first gap, or else the first unreviewed row, in
  the details panel, with focus on its technology button. Approve anyway and Escape close the
  dialog; Approve anyway submits, Escape returns focus to Approve.
- While the request is in flight the button reads "Approving…" with `aria-busy`.
- A polite live region announces review changes: "{n} of {total} reviewed."

Narrow (< 600 px):

- The same table: the header is visually hidden and each row is a 64 px grid. The checkbox spans
  both lines, the layer (muted, size 1) sits above the technology, and the status badge is
  pinned to the right on the row's vertical centre line; rows with a badge reserve its width so
  the technology truncates before it.
- The summary is a 2 × 2 grid with no "·" separators, so no item is orphaned on its own line
  (A and C; B's stat strip already wraps as whole stats).
- Source, holders, why and actions move to the bottom sheet.
- A tap opens the sheet.

States:

- **Running**: the summary reads "Proposing the blueprint…". The table area shows the streaming
  progress pattern (steps with text states) and the action bar is empty.
- **Failed**: an inline alert with the API reason and "Try again" in the action bar.
- **Older run** (the run is past this checkpoint): the table is read-only, the checkboxes and
  actions are hidden, and the summary reads "Approved on {date}".
- **Empty** (no run): "Start planning on the Documents tab to get a blueprint." plus the link
  "Go to documents" →.
- **Loading**: skeleton rows.

### 6.5 Plan tab

Synced with the build on 2026-12-02 (`pages/plan-tab-page/`). Product-owner decisions are marked
**(PO)**. **Next:** the flat task table is replaced by the epic → story → task tree in
[plan-hierarchy.md](plan-hierarchy.md); the run states, copy and action bar below stay.

- **Page**: `PlanTabPageComponent` (smart). Presentational parts: `PlanSummaryComponent`,
  `TaskTableComponent`, `PeopleTableComponent`, `TaskDetailsComponent`,
  `PlanningRunPanelComponent`, shared `DetailsPanel`, `EmptyState`, `ErrorState`, `SkeletonRows`,
  `ActionBar`.
- **What the tab shows, by the latest run** (the first match wins):

| Run (from `PlanningRun`) | Summary line | Body |
|---|---|---|
| The run could not be read | none | Error state h3 "Could not load the plan", "The ReqMapper API did not respond. Check that it is running, then try again.", **Try again** |
| Being read | none | 6 skeleton rows, label "Loading the plan…" |
| No run, or a run before approval (analysing, designing, awaiting review, or failed before approval) | "No plan yet" | Empty state h3 **"No plan yet"**, "The plan appears after you approve the blueprint.", link "Go to the blueprint" → **(PO: only before approval)** |
| Approved and running: stage `ApplyingDecision`, `DecomposingTasks` or `AllocatingCapacity` | "Building the plan…" | The planning-run panel with live progress **(PO)**: "Applying your decision…", then "Planning is running" with ✓ Blueprint approved, Breaking the work into tasks, Assigning people within capacity; "Refresh status" when the live stream is lost |
| Failed after approval (status `Failed` in one of those stages) | **"Planning failed"** (to build, B23) | The planning-run panel: h3 "Planning failed", the API's failure message, **Retry** (primary); when the run cannot be resumed, "This run cannot be resumed. Start a new run." and **Start new run** **(PO)** |
| Legacy `BlueprintApproved` run (approved before task planning existed; it has no plan) | **"No plan"** (to build, B22) | Empty state h3 **"This run has no plan"**, message **"Start a new run from the Blueprint tab."**, link "Go to the blueprint" → (to build, B22; today it wrongly shows "No plan yet") |
| `PlanReady`, plan read failed | none | Error state "Could not load the plan" + Try again (as above) |
| `PlanReady`, the API says no plan (`404 Plans.NoPlanYet`) | none | Error state h3 "The plan could not be found.", "Refresh status to check the run.", **Refresh status** |
| `PlanReady`, plan read | see below | Task table, then People |

- **Summary (plan read)**: "{n} tasks · ⚠ {unassignedTaskCount} unassigned · {estimatedHours} h
  estimated". The task count is the length of `tasks`; the others are `totals` fields. The
  unassigned segment shows only when it is above 0. While the plan is read again after a save it
  adds "Updating the plan…". No plan version (B10 is out, §14.4); room is kept for a leading
  "Plan version {n} ·" segment later.
- **Task table** columns:
  - Task (row header): a button "{taskId} {title}" that opens the details panel
    (`aria-expanded`, `aria-controls` the panel);
  - Layer: from 1440 px only **(PO)**; it is also in the details panel;
  - Assignee: a table column from 600 px **(PO)**: "{name} {hours} h" per assignment, joined
    with commas, "Former member" for a deleted member, or the unassigned reason text;
  - Hours (right), "{estimatedHours} h";
  - Status, exceptions only: "⚠ Skill gap" (`unassignedReason` `NoQualifiedMember`),
    "⚠ Unassigned" (`InsufficientCapacity`), "Split" (neutral, more than one assignment);
  - actions: a pencil "Edit estimate for {task}" and More "More actions for {task}" (Open
    details, Edit estimate). Reassign is not built.
  - **Below 600 px** each row is a two-line list row: task and hours, then assignee and status.
    Layer and the actions are hidden; **Edit is reached from the details panel footer** **(PO)**.
  - A plan with no tasks: h3 "This plan has no tasks." and "Use Start new run below."
- **Inline estimate editor** (in the Hours cell): label "Hours", a hint with the limit from
  `policy.maxTaskHours`, Save (busy "Saving…") and Cancel; Enter saves, Escape cancels. After a
  save focus returns to the row's pencil and a polite announcement says "Estimate saved. Now plan
  version {n}. Assignments were recalculated." A 400 keeps focus in the field with the API's
  message. A 409 or 404 reloads the latest version with "The plan changed while you were
  editing. Your change was not saved. The latest version is shown." or "This task is no longer in
  the plan. The latest plan is shown."; focus goes to the h2 (or to the error state if the reload
  failed). A missing project shows "This project no longer exists. Your change was not saved."
  with the link "Back to projects", which takes focus.
- **People** (below the tasks, h3 "People", not a second scroll area): Person, Hours
  "{assignedHours} of {availableHours} h" (right), Utilisation "{utilisationPercent}%" (right), or
  "No available hours" when `utilisationPercent` is null. With no members: "No people in the
  resource pool. Add people, then use Start new run."
- **Task details panel**: the panel title is an **h2 "Task details"** (shared `DetailsPanel`
  head); the task name is an **h3** "{taskId} {title}" at the top of the panel body and takes
  focus when the panel opens. Facts: Layer; Skill "{skillName}, Level {minimumProficiency}+";
  Hours; Assignees (list, or "None"); **"Unassigned because"** from `unassignedReason` ("No
  qualified person in the pool" or "Not enough available hours") **(PO)**; Depends on ("{id}
  {title}" list, or "None"). Footer: **Edit estimate** (secondary): it closes the panel and opens
  the editor in the row. Close or Escape returns focus to the task button.
- **Action bar** ("Plan actions", plan read only): **Start new run** (secondary, busy
  "Starting…"); the new run is followed on the Blueprint tab.
- **Deferred until the API supplies them (PO):** Export deck, Re-plan, the "⚠ Over capacity"
  flag on People, and skill-gap advice in the task details panel.
- **Focus**: arrival on the project focuses the h1 (§6.2); a switch to this tab focuses the h2
  "Plan". When the plan arrives while the user watched the run, focus moves to the h2 unless the
  user has moved focus outside the tab. After Retry, focus goes to the run panel's heading.

### 6.6 Dialogs

Create and edit project, Swap technology, the Mandated confirm and the delete confirm keep their
current specs. The only changes are the new tokens and centred controls.

### 6.7 Resource pool and Skills

- Same frame without tabs: h1, summary line, one table, a details panel, and an action bar
  (Resource pool: **Add member**; Skills: no action bar, its two actions live in the page header,
  §14.2).
- Resource pool:
  - rows are members (name, role, skills count, weekly hours right);
  - the pencil and trash appear on hover, focus or selection;
  - the panel shows the skills with proficiency chips.
- Skills:
  - a skills table; alias suggestions are a filter "Suggestions ({n})" above the table, not a
    card list;
  - each suggestion row shows a "Confirm" text button, a pencil "Edit suggestion for {alias}" and
    More (Reject).
- Not built in the previews. They use the same patterns, so no new decisions are needed.

## 7. 3-second test

| Screen | What matters | What the eye sees first |
|---|---|---|
| Projects | Which project needs me | The one coloured "⚠ Review the blueprint" badge, then the name on that row |
| Documents | Is everything ready; how do I add more | The summary "1 document · ✓ 1 ready", then Add requirements on the right |
| Blueprint | What is risky, how far am I, how do I finish | The gap count in the summary and the two gap badges; the action bar with "4 of 30 reviewed" and Approve blueprint; the open Identity panel showing why and the quote |
| Plan | Is everyone within capacity, what is unassigned | The summary with ⚠ unassigned, then the Status column exceptions |

Per direction, the focal point is:

- **A**: the cobalt Approve button against a quiet table;
- **B**: the stat strip numbers;
- **C**: the coral gap pill on the white sheet;
- **D (chosen)**: the coral gap pill on the white sheet; the violet Approve button is the second
  focal point, at the end of the action bar.

## 8. Errors and copy

- Errors appear in an inline alert slot above the action bar (`role="alert"`), never as a toast.
  The wording comes from the API `ProblemDetails.title`, plus a "Try again" button when it can be
  retried.
- Success outcomes (saved, deleted, added, approved, applied) appear as a *Toast*
  ([design system](design-system.md#toast), 2026-12-03) at the top of the workspace sheet, so
  they never cover the action bar. The page's hidden `role="status"` region announces them; the
  toast never takes focus. Rule: [Toast or inline alert](design-system.md#toast-or-inline-alert).
- The words are the domain's: resource pool, tech blueprint, potential gap, skill gap, pool
  holders, swap.
- Copy uses no "Evidence (n)" or "Show more". Button labels are verbs: Approve blueprint, Start
  planning, Add text, Choose files, Swap technology.

## 9. Directions

| | A · Atlas | B · Signal | C · Meridian |
|---|---|---|---|
| Idea | Precise enterprise console | Monochrome with one signal colour | Calm, roomy sheet on a tinted canvas |
| Sidebar | Dark ink in both modes | Same tone as the page, divider | Shares the teal canvas; the view is a white sheet |
| Accent | Cobalt `#1D4ED8` / dark `#60A5FA` | Violet `#6D28D9` / dark `#A78BFA` | Teal `#0F766E` / dark `#2DD4BF` |
| Gap | Amber tint `#FEF3C7`, text in the text colour, icon `#B45309` | Solid `#C2410C` pill, white text | Coral tint `#FFEDD5`, text `#9A3412` |
| Tabs | Underline 3 px | Underline 2 px, wide spacing | Segmented pill track |
| Summary | One muted line | Stat strip, numbers at 24 px mono | Gap pill first, then the line |
| Type sizes | 12/14/16/20 | 12/14/18/24 + mono | 13/15/18/22 |
| Rows, controls | 44 px, 36 px | 48 px, 36 px | 56 px, 40 px |
| Radius | 4 / 6 | 6 / 8, pill badges | 10 / 14, pill buttons |

Contrast (WCAG ratios, calculated from sRGB luminance):

| Pair | A light | A dark | B light | B dark | C light | C dark |
|---|---|---|---|---|---|---|
| Text on surface | 17.8 | 16.3 | 19.9 | 18.7 | 16.8 | 14.8 |
| Muted text on surface | 7.6 | 7.0 | 7.7 | 7.6 | 7.0 | 7.8 |
| Link / accent on surface | 6.7 | 7.0 | 7.1 | 7.2 | 5.5 | 9.1 |
| Gap badge text on its fill | 16.0 | 13.3 | 5.2 | 5.2 | 6.4 | 9.3 |
| Gap icon on its fill (≥ 3) | 4.5 | 8.7 | 5.2 | 5.2 | 6.4 | 9.3 |
| Sidebar text on sidebar | 14.4 | 16.3 | 19.1 | 19.1 | 15.2 | 16.2 |
| Muted text on selected row | 6.9 | 5.7 | 7.0 | 6.7 | 6.2 | 5.7 |
| Primary button label | 6.7 | 7.0 | 7.1 | 7.3 | 5.5 | 10.0 |

C's link on the tinted canvas (sidebar) is 4.95. The active sidebar item sits on white
(`--sb-current`), where it is 5.5.

### 9.1 Chosen: D · Meridian Violet

D is C with the teal swapped for a lighter violet taken from Signal (B). Everything else in C
stays: layout, radius 10 / 14 with pill buttons, segmented pill tabs, type 13/15/18/22, rows
56 px, controls 40 px, the coral gap pill.

**How "lighter violet" is applied**

- Light: the accent is violet-600 `#7C3AED`, one step lighter than Signal's `#6D28D9`. It is the
  lightest violet that still carries white button labels and link text at AA. The lightness lives
  in the tints: a lavender canvas and sidebar (`#F5F3FF`) and a light violet fill (`#EDE9FE`) for
  the selected row and the current tab. Signal's `#6D28D9` becomes the primary hover fill.
- Dark: the accent is violet-300 `#C4B5FD`, lighter than Signal's dark `#A78BFA`, with a dark
  label on the fill (`#16131F`). Surfaces carry a slight violet tint.
- The selected row also gets a 3 px inset accent bar on its first cell, so selection is not
  shown by the fill alone.
- **Gap stays coral, not pink.** The gap pill keeps C's orange-family values (`#9A3412` on
  `#FFEDD5`; dark `#FDBA74` on `#431407`). Their hue is orange (about 20 to 35 degrees), far from
  violet (about 260 degrees) and from pink (about 330 degrees), and the pill always has the ⚠ icon
  and the words "Potential gap".

| Role | Light | Dark |
|---|---|---|
| Canvas and sidebar | `#F5F3FF` | `#0F0D17` |
| Surface (the sheet) | `#FFFFFF` | `#16131F` |
| Surface muted (tab track, quotes, hover of buttons) | `#F8F7FD` | `#1E1A2B` |
| Row hover | `#FAF9FE` | `#1B1726` |
| Selected row, current tab | `#EDE9FE` | `#2A2245` |
| Text | `#1A1530` | `#EEEBF8` |
| Muted text | `#57536B` | `#A9A3BF` |
| Border (decorative hairline) | `#E6E3F2` | `#2A2539` |
| Divider (decorative) | `#D4CFE8` | `#3A3450` |
| Strong border (inputs, secondary buttons) | `#77718C` | `#7A7390` |
| Accent, link, focus ring | `#7C3AED` | `#C4B5FD` |
| Accent hover (primary fill) | `#6D28D9` | `#DDD6FE` |
| On accent (button label) | `#FFFFFF` | `#16131F` |
| Gap text and icon | `#9A3412` | `#FDBA74` |
| Gap surface | `#FFEDD5` | `#431407` |
| Success | `#15803D` | `#4ADE80` |
| Tooltip fill, text | `#1A1530`, `#FFFFFF` | `#EEEBF8`, `#0F0D17` |

**Contrast** (WCAG 2.x relative luminance, `(L1 + 0.05) / (L2 + 0.05)`, rounded down to two
decimals):

| Pair | Light | Dark | Needs |
|---|---|---|---|
| Text on surface | 17.58 | 15.58 | 4.5 |
| Text on canvas (sidebar text) | 16.03 | 16.39 | 4.5 |
| Text on selected row or current tab | 14.81 | 12.64 | 4.5 |
| Muted text on surface | 7.35 | 7.56 | 4.5 |
| Muted text on canvas (sidebar items) | 6.70 | 7.95 | 4.5 |
| Muted text on surface muted (tab track) | 6.90 | 7.01 | 4.5 |
| Muted text on selected row | 6.19 | 6.14 | 4.5 |
| Link / accent text on surface | 5.69 | 9.91 | 4.5 |
| Link / accent on canvas | 5.19 | 10.43 | 4.5 |
| Primary button label on accent | 5.69 | 9.91 | 4.5 |
| Primary button label on accent hover | 7.10 | 13.18 | 4.5 |
| Gap text and icon on gap surface | 6.37 | 9.28 | 4.5 |
| Gap icon on current tab (Blueprint ⚠) | 6.15 | 8.81 | 3 |
| Success icon on surface | 5.01 | 10.50 | 3 |
| Strong border on surface | 4.64 | 4.08 | 3 |
| Strong border on canvas | 4.23 | 4.29 | 3 |
| Tooltip text on tooltip | 17.58 | 16.39 | 4.5 |

**Focus ring** (2 px `--focus`) against every surface it sits on, need 3:1:

| Surface | Light | Dark |
|---|---|---|
| Surface (sheet, panel, action bar, dialog, menu) | 5.69 | 9.91 |
| Canvas (sidebar, top bar) | 5.19 | 10.43 |
| Surface muted (tab track, menu item hover) | 5.34 | 9.18 |
| Row hover | 5.43 | 9.50 |
| Selected row, current tab (inset rings) | 4.79 | 8.04 |
| Active sidebar item (`--sb-current`) | 5.69 | 9.18 |

The ring around the primary button sits 2 px outside the fill, on the surface, so it reads at
the surface value. The selected-row accent bar is the accent on the selected-row fill: 4.79
light, 8.04 dark.

## 10. Design-system changes

The direction is chosen (D). `design-system.md` records the final values for D in its section
"Proposed for redesign (approved direction D)", using the `styles.scss` names; the names below
stay as listed. D adds `--color-primary-hover` and `--color-tab-selected` values (preview
`--accent-hover`, `--tab-sel`).

- **New tokens:**
  - `--color-sidebar`, `--color-sidebar-text`, `--color-sidebar-muted`, `--color-sidebar-current`
    and `--color-sidebar-divider`;
  - `--color-divider`, `--color-row-selected` and `--color-link`;
  - `--color-status-gap` and `--color-status-gap-surface` (B: `--color-on-status-gap`);
  - `--color-tooltip` and `--color-on-tooltip`;
  - `--size-sidebar`, `--size-rail`, `--size-panel` and `--size-panel-wide`;
  - `--size-action-bar` and `--size-icon-button`;
  - `--space-icon-gap` (8 px, the one icon-to-label gap; `--gap-icon` in the previews, §5.6);
  - B only: `--font-family-mono`.
- **Changed:**
  - `--font-size-*` reduced to 4 steps;
  - `--font-weight-medium` removed (2 weights);
  - `--size-row-height` per direction;
  - `--size-control-height` per direction;
  - radius per direction.
- **New patterns:** Route tabs, Summary line, Review table (row actions plus overflow menu),
  Details panel (column or sheet), Action bar, Icon button with tooltip.
- **Retired:** Fit-to-screen panel and the tokens `--size-fit-content-min` and
  `--size-sticky-head-offset`; Record list narrow cards, replaced by narrow list rows.

## 11. Behaviour changes for frontend-dev (B list)

Kept from the first pass and still in force:

- **B1** Route tabs per project section, with a default-tab redirect using `replaceUrl` (§2).
- **B2** Sidebar shell with rail and drawer (§6.0).
- **B3** Review marks: one review state per row, shown by two controls with the same label (the
  row checkbox under the visible "Reviewed" header, and the panel-footer checkbox), kept in
  sync, session-only (open question 2). Approve is never blocked by them; it confirms (B18).
- **B5** Focus moves on tab switch (to the h2) and on panel open (to the h3); Escape returns
  focus to the opener.
- **B6** A single error slot above the action bar.
- **B7** (out, decided) Projects "Next step" column.
- **B8** Document title format (§2).
- **B10** (out, later backlog item) The plan summary shows the plan version; the API has no
  version number (§14.4).
- **B11** The default open panel at ≥ 1200 px is the first potential gap.
- **B12** The Edit project control is a pencil icon button with an accessible name and tooltip.
- **B13** Live region announcements for review progress.

New in this pass:

- **B14** Row actions show on hover, focus-within or selection, through a shared overflow menu
  per table. They are always visible under `(hover: none)` and in forced colours.
- **B15** Edit and Delete everywhere become pencil and trash icon buttons with `aria-label` and a
  tooltip on hover and focus.
- **B16** One scroll root per view (L1). The Fit-to-screen panel is removed.
- **B17** Alias suggestions move from cards to rows in the Skills table (§6.7).
- **B18** Approve with open items (gaps, unreviewed rows, pending swaps) opens a confirm dialog
  that lists them (§6.4). Needs user approval (open question 7).
- **B19** The details panel has a fixed head and a fixed footer (Reviewed, Swap technology);
  only the panel body scrolls (L3).
- **B20** The Status column is folded into Technology as an inline chip; the Holders header is
  short with "Pool holders" as accessible name; Why is capped from 1920 px (§6.4, L5).
- **B21** At < 600 px the summary is a 2 × 2 grid and the status chip is centred on the row's
  right edge (§6.4 Narrow).

Added when §6.3 and §6.5 were synced with the build (2026-12-02):

- **B22** Plan tab, legacy `BlueprintApproved` run: summary "No plan"; empty state h3 "This run
  has no plan", "Start a new run from the Blueprint tab.", link "Go to the blueprint" →. Today the
  tab shows "No plan yet", which is for runs before approval only (§6.5).
- **B23** Plan tab, run failed after approval: the summary line reads "Planning failed". Today
  the summary row is empty in that state (§6.5).

Dropped:

- **B4** "Evidence (n)" button column: replaced by the panel.
- **B9** "Paste text" disclosure: the field is always visible.

## 12. Acceptance checklist

- [ ] One `data-scroll-root` per view, the same at 390, 1280, 1920 and 2560 px; `body` does not
      scroll.
- [ ] The Blueprint table scrolls at 2560 × 1440 with the sample data (30 rows).
- [ ] Mid-scroll: no row content shows through the tab bar, table header, action bar or sidebar,
      including their borders and focus rings.
- [ ] Every row in a table has the same height; checkbox, text, badge and icon buttons share one
      centre line.
- [ ] No accordion, `<details>` or "Evidence (n)" control anywhere.
- [ ] No button is repeated visibly on every row at rest (pointer devices).
- [ ] At most 4 font sizes and 2 weights in computed styles.
- [ ] Links have no underline in any state and differ from text by colour and weight; hover
      shifts the colour; focus shows the ring.
- [ ] Every icon button has an accessible name and a tooltip on hover and keyboard focus.
- [ ] Numbers are right-aligned with tabular figures.
- [ ] A gap is shown by text and icon, not colour alone; contrast per §9.
- [ ] All tasks work with the keyboard: rows, panel, menu, drawer, tabs, approve.
- [ ] Empty, loading, error and populated states exist for every data view.
- [ ] The table header stays opaque mid-scroll, including its divider (§5.3).
- [ ] Technology is never truncated at ≥ 1280 px with the panel open; Why stays a readable line
      at 2560 px.
- [ ] The panel footer (Reviewed, Swap technology) is always visible, never behind the action
      bar, at 1280 px and in the sheets.
- [ ] Every icon-to-label gap is 8 px (`--space-icon-gap`).
- [ ] Evidence file names wrap only at `_`, `.` or `-`, never mid-word.
- [ ] Approve with open items shows a confirm that lists every gap, the unreviewed count and
      every pending swap; with none it approves directly.

## 13. Open questions

1. ~~B7 contract gap.~~ **Closed: B7 is out.**
2. Review marks are session-only. Should they persist across reloads (needs an API field)?
3. ~~Plan "version {n}".~~ **Closed: B10 is out (§14.4).**
4. `planning-run.md` is not on this branch. §6.4 and §6.5 refer to it for the dialogs and copy.
   Merge before build.
5. ~~Choose a direction: A Atlas, B Signal or C Meridian.~~ **Decided 2026-12-01: D, Meridian
   Violet** (Meridian's styles, lighter violet from Signal). A, B and C stay as records.
6. Should the details panel open by default on the first potential gap (B11), or stay closed until
   the user selects a row?
7. **Approval item:** confirm before approving with open items (unreviewed rows, potential
   gaps, pending swaps) instead of always-enabled direct approval (B18). Needs user approval.

## 14. Addendum (build plan step 1): gaps found by the architect

Gate 1 approved direction D. §3 to §13 stay as written, with these decisions applied:
**B7 is out** (no "Next step" column; open question 1 is closed) and **B10 is out** (no plan
version number exists in the API; the redesign stays UI-only; a later backlog item).
This addendum adds three specs. Everything here uses the real run states in
`features/projects/` (`PlanningRun.status`, `stage`, `chunksAnalysed`, `chunkTotal`, `failure`,
`canRetry`; store `streamState`, `busy`, `error`, `notResumable`).

### 14.1 Blueprint tab while planning runs (replaces the "Running" and "Failed" lines of §6.4 States)

The tab shows exactly one of these views, chosen by the run status the API reports. The page
(`ProjectBlueprintPage`, smart) picks the view; `PlanningProgressComponent` and
`PlanningFailureComponent` (presentational, reused from the existing run panel parts) only take
inputs.

```
Technology blueprint   Proposing the blueprint…                      (summary line)
┌──────────────────────────────────────────────────────────────────┐
│ Planning is running                                              │
│  ✓ Analysing documents          12 of 20 parts                   │
│    ▬▬▬▬▬▬▬▬────── (decorative bar, text carries the numbers)     │
│  … Designing the technology blueprint   Waiting                  │
│ Reading section 3.2 …                       (stream text)        │
└──────────────────────────────────────────────────────────────────┘
(action bar: empty while running)
```

| View | When (API) | What is shown | Actions | Announced (polite live region) |
|---|---|---|---|---|
| Starting | no run yet, user pressed Start planning, request in flight | Empty view with "Starting…" busy text; the page already routes here after the 202 | none | "Planning started." |
| Analysing | `status` Running, `stage` Analysing | h3 "Planning is running"; steps list with text states; the bar from `chunksAnalysed` of `chunkTotal` and the text "{chunksAnalysed} of {chunkTotal} parts" (bar only when `chunkTotal` > 0, otherwise the text "Counting the document parts…") | none | "Analysing documents." |
| Designing | Running, `stage` DesigningBlueprint | Same list; step 1 done, step 2 active; stream text | none | "Designing the technology blueprint." |
| Connection dropped | Running and `streamState` reconnecting | Same list plus the quiet line "Reconnecting to live progress…" | none (it retries on its own) | none (avoid chatter) |
| Progress lost | Running and `streamState` lost | The line "Live progress lost. The run is still going." and a secondary button **Refresh status** (busy text "Refreshing…") | Refresh status | "Live progress lost." |
| Ready for review (the checkpoint) | `AwaitingBlueprintReview` | The review table, panel and action bar of §6.4. The stream is closed and nothing polls. | Review, Approve | "The blueprint is ready for your review." |
| Applying | Running, `stage` ApplyingDecision (after Approve) | The table stays visible and read-only, with the layout unchanged (same rows, columns, panel and action bar; nothing is replaced or removed). All controls are disabled: row checkboxes, row actions, Swap technology, the panel footer checkbox, Review and Approve (`disabled` with `aria-disabled`; the Approve button shows busy text "Applying…"). Row selection and the open panel stay readable. A quiet note "Applying your decision…" sits above the table, under the summary line, and the summary line keeps its text. | none (wait) | "Applying your decision." (polite status region) |
| Approved | `BlueprintApproved` or `Completed` | Read-only table (§6.4 "Older run"): summary "Approved on {approvedAt}", no checkboxes or row actions. Secondary link "Go to the plan" → when the run is Completed. | Go to the plan, Start new run (secondary, in the action bar) | none |
| Failed | `Failed` | `role="alert"`: h3 "Planning failed" and the API `failure.message` as is. When `canRetry`: primary **Retry** (busy "Retrying…"). Otherwise the text "This run cannot be resumed. Start a new run." and primary **Start new run** (busy "Starting…"). | Retry or Start new run | the alert itself |
| Action error | a start, retry or refresh call failed | One inline alert in the single error slot (B6) above the action bar: "Could not retry. Try again." and the like (the strings in `planning-messages.ts`) | the same button stays | the alert |
| Loading | first read of the run | Skeleton rows with the visible text "Loading planning…" | none | status text |
| Empty | no run | "Start planning on the Documents tab to get a blueprint." and the link "Go to documents" → | link | none |

Rules:

- **Tab note** (§6.2): Running shows the quiet text "Planning…" (no spinner icon; at < 600 px the
  note is hidden text "(planning)"); `AwaitingBlueprintReview` shows the quiet text "Ready to approve" (no icon);
  Failed shows ⚠ "Failed". The note is text plus icon, never colour alone.
- **Order of copy** follows `planning-messages.ts`; the page does not reword `failure.message`.
- The user can leave and come back: the run lives on the server, the page reads the latest run on
  entry and re-opens the stream when it is Running. Say so in the view: "You can leave this page;
  planning keeps running." (quiet text under the list).
- **Focus.** The h3 of each view has `tabindex="-1"`.
  - Arriving on the tab: focus goes to the h2 (§6.2, B5).
  - Running to Ready for review: if focus is inside the progress view (or on the body because the
    focused control was removed), focus moves to the h2 "Technology blueprint" and the first gap
    opens (B11, ≥ 1200 px). If focus is elsewhere (another tab, the sidebar), it does not move;
    only the announcement and the tab note change.
  - Failed: if focus was inside the progress view it moves to the h3 "Planning failed"; the alert
    is also announced. Retry keeps focus while busy; when the view changes to Running, focus
    moves to the new h3 "Planning is running".
  - Approve: after "Approve anyway" or direct approval the table is not removed. Focus was on
    Approve (or on "Approve anyway" in the confirm dialog, which closes). Focus then moves to the
    "Applying your decision…" note (`tabindex="-1"`), because the Approve button becomes disabled
    and a disabled button cannot keep focus. When the run reaches Approved, focus stays where it
    is if the user moved it; if it is still on the note, it moves to the h2 "Technology
    blueprint".
- **Live regions.** One polite `role="status"` region lives on the page for the whole tab and is
  never removed; step changes, ready, approved and lost are written into it. The Failed alert is
  the one assertive message. Per-chunk progress is not announced (the bar is `aria-hidden`; its
  numbers are text), so a screen reader is not flooded.
- **Responsive.** The progress view is one column at every width, with a measure of at most
  `--size-panel-wide`; at 2560 px it is left-aligned, not stretched. The action bar is empty
  while running, so nothing sticks except the tab bar. Buttons keep 36 px height and 24 px
  targets.
- **Components.** `PlanningProgressComponent` inputs: stage (`stage`), parts done and total
  (`chunksAnalysed`, `chunkTotal`), `streamState`, stream text; output `refreshRequested`.
  `PlanningFailureComponent` inputs: message (`failure.message`), `canRetry`, `notResumable`,
  `busy`; outputs `retryRequested`, `startNewRequested`. They show values; the API decides
  whether a retry is allowed.

### 14.2 Skills header actions

The Skills page is the only screen whose actions live in the **page header**, because it has no
action bar (§6.7) and both actions apply to the whole page, not to a row. The header is a
`<header>` with the h1 and intro on the left, and the actions on the right, aligned to the
h1's first-line centre.

| Action | Rank | Form | Why |
|---|---|---|---|
| **Suggest aliases** | primary (the page's one primary) | text button, no icon | The AI call the page exists for. Busy text "Suggesting…" with `aria-busy`. |
| **Create alias group** | secondary | text button, no icon | The manual route. Opens the create form in the details panel. |

Edit, Reject and Confirm are row actions (§6.7); the header never holds them. Both buttons
are shown only when the skills have loaded (hidden in loading, error and empty-load states).
Icons are not used: the labels are short and distinct, and one icon beside one of the pair
would make them unequal.

```
1280 / 2560:  Skills                                  [Create alias group] [Suggest aliases]
              Skills that mean the same thing …
390:          Skills
              Skills that mean the same thing …
              [Suggest aliases      ] (full width)
              [Create alias group   ] (full width)
```

- **Order.** Visual and tab order: Suggest aliases first, then Create alias group, so the primary
  is reached first. On wide screens the primary sits at the far right edge (the usual end of the
  action area); the DOM order is still primary, then secondary, so a row-reversed flex is used
  for the visual swap only if the order reads the same to a screen reader. To avoid that
  mismatch, **keep the visual order equal to the DOM order**: [Suggest aliases] [Create alias
  group], left to right, right-aligned as a pair.
- **390 px.** The header stacks: h1, intro, then the two buttons stacked, each full width, 40 px
  tall. The header is not sticky at this width. The page body scrolls in the one scroll root.
- **1280 px.** Title block left, the pair right on the h1 line; the intro wraps under the title
  and never under the buttons (max 60 ch).
- **2560 px.** Same as 1280 px inside the content measure (the 92 rem cap of §6.4); the pair stays
  at the measure's right edge, not the screen's.
- **Feedback.** While suggesting, "Suggest aliases" shows "Suggesting…" and is disabled with
  `aria-busy`; a status line "Asking the assistant for alias suggestions…" appears under the
  header. When done, the polite live region says "{n} suggestions to review" and the
  "Suggestions ({n})" filter becomes active; focus stays on the button. If the call fails, one
  inline alert with "Try again" appears (the Skills error slot) and focus stays on the button.
  "Create alias group" opens the panel; Escape returns focus to the button.
- Copy: the intro line is unchanged: "Skills that mean the same thing count as one once you
  confirm them as an alias group. Planning uses confirmed groups only."
- Contract: no new data. If the assistant is unavailable the API answers 503; the alert reads
  "The assistant is not available. Try again later." (existing string family).

### 14.3 Icon set source and licence

**Decision: Lucide (https://lucide.dev), copied as inline SVG paths, not installed as a package.**

- **Licence:** ISC. Lucide also contains parts derived from Feather, which is MIT. Both are
  permissive: commercial use, modification and redistribution are allowed.
- **Attribution:** ISC and MIT ask that the copyright and permission notice stay with copies of the
  software. Do it once: add the Lucide licence text (copied verbatim from the Lucide repository's
  `LICENSE` file; frontend-dev must copy it from the source, not retype it) to a
  `THIRD-PARTY-NOTICES.md` at the repo root, and put one comment line at the top of the icon
  component: `Icons from Lucide (ISC), see THIRD-PARTY-NOTICES.md`, with the Lucide version the
  paths were copied from. No on-screen credit is needed.
- **Licence source (pinned):** repository `lucide-icons/lucide`, file `LICENSE` at the repo root,
  commit `3eed6ae68ecea9ca3534f7ada9833ff9b00cd01a` (main on 2026-12-01). Raw URL:
  `https://raw.githubusercontent.com/lucide-icons/lucide/3eed6ae68ecea9ca3534f7ada9833ff9b00cd01a/LICENSE`.
  The file holds the ISC licence ("Copyright (c) 2026 Lucide Icons and Contributors") and the MIT
  licence for the Feather-derived icons ("Copyright (c) 2013-present Cole Bemis"). Copy the whole
  file, both sections. Copy the icon paths from the same commit, and name that commit in the
  notice and the change summary.
- **How to include (no heavy package):** frontend-dev copies the `<path>`, `<circle>` and
  `<line>` elements of each icon from the Lucide SVG into the `rm-icon` template (plan §2.2)
  as one `@switch` on the `name` input. No `innerHTML` and no `bypassSecurityTrust*`, so
  Angular's sanitiser is not bypassed. The wrapper is
  `<svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor"
  stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"
  focusable="false">`. The stroke width 2.4 in the 24-unit box renders as the 1.6 px stroke of
  §5.6 at 16 px. The package `lucide-angular` is not added; no new dependency, so no
  `evaluate-dependency` run is needed. The change summary names the source and version.
- **Name type:** `IconName` is a union of the names below, so a missing icon fails the build.

Icons the spec uses (the whole set; anything else needs a new row here):

| `rm-icon` name | Lucide icon | Used for |
|---|---|---|
| `pencil` | `pencil` | Edit (always) |
| `trash` | `trash-2` | Delete (always) |
| `more` | `ellipsis` | Overflow menu trigger |
| `swap` | `arrow-left-right` | Swap technology |
| `close` | `x` | Close details, close drawer |
| `menu` | `menu` | Menu button at < 600 px |
| `back` | `arrow-left` | Back to projects |
| `upload` | `upload` | Drop zone, Choose files |
| `warning` | `triangle-alert` | Potential gap, needs review, failed, over capacity |
| `done` | `circle-check` | Ready, plan ready |
| `check` | `check` | Reviewed, done step |
| `lock` | `lock` | Locked project step |
| `info` | `info` | Read-only plan note during a planning run |
| `chevron` | `chevron-down` | Menu and select affordance (rotated as needed) |
| `nav-projects` | `folder` | Sidebar: Projects |
| `nav-pool` | `users` | Sidebar: Resource pool |
| `nav-skills` | `tags` | Sidebar: Skills |
| `collapse` | `panel-left-close` and `panel-left-open` | Collapse or expand the sidebar |

Use rules:

- Icons are 16 px, `currentColor`, `aria-hidden`, with the 8 px gap of §5.6. The only icons that
  stand alone are the icon buttons; every other icon sits beside text that says the same thing.
- Edit and Delete are icon buttons (`button[rmIconButton]`, 32 px): `label` becomes the
  `aria-label` "Edit {name}" or "Delete {name}", and a tooltip with the same words shows on hover and
  on keyboard focus, stays while the pointer is over it, and closes with Escape (WCAG 1.4.13).
  Under `(hover: none)` the button stays visible and there is no tooltip, as the label is the
  `aria-label`. The overflow menu and the details panel name the action in text (§5.6).
- A status that uses an icon also carries text ("⚠ Potential gap"), so colour and icon are never
  the only signal. Do not add icons to text buttons (Suggest aliases, Approve blueprint, Start
  planning, Retry).
- Forced colours: `currentColor` follows the system text colour; no extra rule is needed.

### 14.4 B10: plan version (out)

B10 is out: the API has no plan version number, and the UI never invents or counts one. The Plan
tab summary (§6.5) starts at "{taskCount} tasks", the Plan page `document.title` has no version,
and the Projects row text (§6.1) reads "Plan ready". The summary keeps room for a leading
"Plan version {n} ·" segment so a later backlog item can add it without a layout change (the
summary is a wrapping line of segments, so one more segment needs no new rule).

### 14.5 Addendum checklist

- [ ] Blueprint tab: each view in the 14.1 table renders with the stated copy; only one view at a
      time.
- [ ] Blueprint tab: the polite status region exists once and is never removed; the lost-progress
      and ready announcements are written into it; Failed uses `role="alert"`.
- [ ] Blueprint tab: focus rules of 14.1 hold; focus is never moved when it is outside the
      progress view.
- [ ] Blueprint tab: Failed shows Retry only when `canRetry`; otherwise Start new run with the
      not-resumable text.
- [ ] Tab notes "Planning…", "Ready to approve" (no icon) and ⚠ "Failed" are text, with hidden text at
      < 600 px.
- [ ] Skills: the header holds Suggest aliases (primary) then Create alias group (secondary), text
      only, DOM order equal to visual order; stacked and full width at 390 px.
- [ ] Skills: busy text "Suggesting…", result announcement, and focus stay on the button.
- [ ] Icons: only the names in 14.3 exist in `IconName`; the Lucide notice is in
      `THIRD-PARTY-NOTICES.md`; stroke renders 1.6 px at 16 px.
- [ ] Every Edit and Delete is an icon button with `aria-label` and a tooltip on hover and focus.
- [ ] Plan tab: the summary shows no plan version (B10 is out) and never a constant version.
- [ ] Blueprint tab, Applying: the table, panel and action bar stay in place, all controls are
      disabled, the note "Applying your decision…" shows, and the status region announces it.
