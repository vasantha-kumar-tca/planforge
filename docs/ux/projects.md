# UX spec: Projects and requirements documents

- **Status**: Approved (Gate 1, 2026-11-30)
- **Plan**: Day 3a, projects and requirements document ingestion (text formats); contract in
  [the plan's §3](../plans/projects-ingestion.md#3-contracts). Every DTO name, field and failure
  code below is from §3.2 (endpoints), §3.3 (SSE), §3.4 (ProblemDetails and stored failures) and
  §3.7 (Angular models). The Gate 1 decisions D1 to D8 are applied.
- **Module**: Projects ([blueprint, core module 2](../product/blueprint.md#core-modules), FR-4)
  and the *Input* step of the Guided Planning Wizard (core module 3, FR-5, FR-6, FR-7); pipeline
  in [ADR 0011](../adr/0011-large-document-ingestion-pipeline.md)
- **Design system**: [design-system.md](design-system.md) (this feature adds the patterns
  *Progress bar*, *File drop zone* and *Processing status*, the token value for
  `--color-status-running`, and a text-area kind of form field; see its change log)

- **Visual refresh (2026-11-30)**: Direction C "Drafting Table", approved by the user; token
  values in [design-system.md](design-system.md). §5.2 changed: documents first, a data table
  from 600 px, Add requirements in a right side column on wide screens and below the documents
  otherwise, and two copy strings lose the word "above" or "below". §5.1 (the projects list)
  stays a record list (not part of the approved data-table scope) and takes the new look
  through the shared tokens and the one-line page header. §5.3 to §5.5 (dialogs) change only
  through the shared styles.

- **Fit-to-screen panels (Draft, for Gate 1, 2026-11-30)**: on wide, tall windows the projects
  list (§5.1), the Documents panel and the Add requirements panel (§5.2) become *Fit-to-screen
  panels* ([design system](design-system.md#fit-to-screen-panel)): a long list scrolls inside
  its panel while the headers and actions stay in view. See "Fit-to-screen mode" in §5.1 and
  §5.2 and the new checklist items in §6. The nav gains "Skills" between Resource pool and
  Projects ([skills.md](skills.md)). No copy, data or behaviour changes otherwise.

- **Toast (Draft, user request, 2026-12-03)**: a success message (project saved, deleted,
  already deleted, created, requirements added, document ready, estimate saved, blueprint
  approved, plan ready) is shown as a *Toast* ([design system](design-system.md#toast)) instead
  of a visible status line. Wherever §5.1 or §5.2 says "status message", "status line" or
  "success message" for an outcome, read "toast". The page's persistent hidden `role="status"`
  region stays and still announces the text; the toast is not a live region and never takes
  focus. Errors stay inline. Copy is unchanged.

- **Project steps (Approved, gate 1, 2026-12-15)**: the project's tabs are checkpoint steps
  (1 Requirements, 2 Blueprint, 3 Plan; [redesign §6.2](redesign.md#62-project-frame),
  [Step nav](design-system.md#step-nav), [plan](../plans/project-checkpoint-steps.md)). Step 1 is
  named **Requirements** (step label and h2; route `/documents`). In §5.2 the h2 "Documents
  ({n})" reads "Requirements" with the summary "{n} documents"; the two "Upload files" and
  "Paste text" blocks are labelled groups, not headings; the paste text area's label is "Paste
  text". Planning progress before a blueprint shows on this step. The app does not move the user
  to Blueprint on its own: it announces "The blueprint is ready for review." and the action bar
  links to it. Locked steps are visible with a reason and cannot be opened.

Out of scope for these screens: analysis and planning steps, plan versions and sample documents.
Accepted files: `.txt`, `.md`, `.markdown`, and (Day 3b) text-based `.pdf`, `.docx` and `.pptx`.
The copy and the accepted-type list come from the API, so adding these formats changed no
layout or flow, only the copy in §4 and §5.2 "Accepted types".

## 1. Users and jobs

- **User role**: the *delivery manager* (from the backlog item). In demos, the delivery manager
  or a delivery lead presents PlanForge.
- **Jobs to be done**:
  - "When a new piece of work comes in, I want to create a project with its name and duration in
    weeks, so I can plan it later." (FR-4)
  - "When I come back to PlanForge, I want to see my projects and how many documents each has,
    so I can open the right one." (FR-4)
  - "When a project's name or duration changes, I want to edit it, so plans use the right
    length." (FR-4)
  - "When I have the requirements as text, I want to paste it or upload a file, so PlanForge can
    read it." (FR-5)
  - "While a document is processed, I want to see which stage it is in and how far along it is,
    so I know when it is ready and the demo does not look frozen." (FR-7)
  - "When a document cannot be used, I want to be told why and what to do instead, so I can fix
    it without guessing." (FR-6)
  - "When I added the wrong document or a project is finished, I want to delete it after
    confirming, so it is not analysed by mistake."

## 2. Journey

```mermaid
flowchart TD
    Entry["Entry: nav link 'Projects'"] --> ListLoad["Projects: loading"]
    ListLoad -- "loaded" --> AnyProjects{{"Any projects?"}}
    ListLoad -- "failed" --> ListError["Error state + Try again"]
    ListError -- "Try again" --> ListLoad
    AnyProjects -- no --> ListEmpty["Projects: empty state"]
    AnyProjects -- yes --> List["Projects: list"]

    ListEmpty -- "Create project" --> Form["Dialog: Create project"]
    List -- "Create project" --> Form
    List -- "Edit (row)" --> EditForm["Dialog: Edit project"]
    Form -- "201" --> Detail
    Form -- "400" --> Form
    EditForm -- "200" --> List
    List -- "Delete (row)" --> ConfirmProject["Confirm: Delete project?"]
    ConfirmProject -- "204 / 404" --> List
    List -- "project name (link)" --> Detail["Project detail"]

    Detail -- "Edit" --> EditForm2["Dialog: Edit project"]
    EditForm2 -- "200" --> Detail
    Detail -- "Add text (paste)" --> Upload["Document row: Uploading %"]
    Detail -- "Choose files / drop" --> PreCheck{{"Larger than the API's limit?"}}
    PreCheck -- yes --> NotUploaded["Message at the upload control (nothing sent, no row)"]
    PreCheck -- no --> Upload
    Upload -- "202 accepted" --> Stream["Row: Queued -> Checking -> Extracting % -> Chunking"]
    Upload -- "413 / 400" --> ControlError["Message at the upload or paste control (no row)"]
    Upload -- "network lost / 5xx" --> UploadFailed["Row: Failed, Retry upload / Remove"]
    UploadFailed -- "Retry upload" --> Upload
    Stream -- "Ready" --> Ready["Row: Ready, {n} chunks"]
    Stream -- "Failed" --> Rejected["Row: Failed + reason + what to do"]
    Stream -- "stream lost" --> Lost["Row: 'Live progress lost' + Refresh status"]
    Lost -- "Refresh status" --> Stream
    Ready -- "Delete" --> ConfirmDoc["Confirm: Delete document?"]
    Rejected -- "Delete" --> ConfirmDoc
    Stream -- "Delete" --> ConfirmDoc
    ConfirmDoc -- "204 / 404" --> Detail
    Detail -- "Back to projects" --> List
```

This flow passes no workflow checkpoint. Processing is a long-running background job (not an
agent step): the user can leave the project page and come back, and the page picks up the
current stage of every document that is still processing (§5.2 "Returning and reconnecting").
An **upload** in progress cannot survive leaving the page: the browser is still sending the
file, so leaving asks first (§5.2 "Leaving during an upload").

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Projects | `/projects` (lazy `features/projects/projects.routes.ts`) | `features/projects/pages/projects-page/` | list, create, edit and delete projects |
| Project detail | `/projects/:projectId` (same routes file) | `features/projects/pages/project-detail-page/` | see and edit one project, add requirements, watch processing, delete documents |

The create/edit form and both delete confirmations are **dialogs, not routes**, as on the
Resource pool screen ([resource-pool.md §5.2](resource-pool.md#52-add-or-edit-team-member-dialog-on-resource-pool-opened-by-resource-pool-page)).
The app shell nav gains a second link, **Projects**, after "Resource pool"; it is the current
page (`aria-current="page"`) on both routes. `''` redirects to `/projects`.

Document titles: "Projects · PlanForge"; "{project name} · PlanForge" once the project is
loaded, "Project · PlanForge" while loading or when it is not found.

## 4. Errors and recovery

Messages from the API are shown **verbatim**; the wording quoted below is the plan's §3.4 text.
Text that is not quoted from §3.4 is UI copy. Where each message is read from:

- `400` validation: ProblemDetails `errors.<key>[0]` (`errors.name`, `errors.durationWeeks`; an
  empty upload or paste: `errors.content[0]`).
- `404` and `413`: ProblemDetails `detail`; `extensions.code` carries the code (not shown).
- A stored failure: the document's `failure.message`.

| Situation (API status / case) | What the user sees | What they can do |
|---|---|---|
| `GET projects` fails (network, 5xx) | Error state "Could not load your projects" + "The PlanForge API did not respond. Check that it is running, then try again." | **Try again** |
| `GET project` or `GET rules` fails on the detail page | Error state "Could not load this project" + the same message | **Try again**; **Back to projects** |
| `GET rules` fails on the projects page | The list still shows; the create/edit dialog leaves out the limit hints (name length, weeks range) | Nothing needed; the API still checks every value |
| `GET project` returns `404` | Panel "This project no longer exists" + "It may have been deleted." | **Back to projects** |
| Create/edit `400` `errors.name` (`Projects.NameRequired`: "Enter a project name."; `Projects.NameTooLong`: "The project name can have at most 100 characters.") | Message under **Name**, verbatim; error summary item | Fix, Save |
| Create/edit `400` `errors.durationWeeks` (`Projects.DurationWeeksRequired` and `DurationWeeksOutOfRange`: "Enter the duration in whole weeks from 1 to 104.") | Message under **Duration (weeks)**, verbatim; summary item. An empty box is sent as a missing value and gets this message | Fix, Save |
| Create/edit, input the API never sees (UI shape checks, §5.3) | Message under the field; summary item; no request | Fix, Save |
| Create/edit `400` with an unknown key, or without `errors` | Summary item with the message as plain text, or "The request could not be read. Try Save again; if it keeps failing, reload the page." | Save again or reload |
| Edit `404` (project deleted meanwhile) | In the dialog: "This project no longer exists, so your changes were not saved." + **Close** | Close: on the list, the list reloads; on the detail page, the "no longer exists" panel shows |
| Create/edit network or 5xx | Summary item "Could not save the project. Your changes are still here; try Save again. If it keeps failing, check that the PlanForge API is running." | Save again, Cancel |
| Delete project network or 5xx | In the confirm dialog: "Could not delete {name}. Try again." | Delete again, Cancel |
| Delete project `204` (always, even when documents are still processing: the API stops their processing and deletes everything) | Confirm closes, row gone, status "Deleted {name}." | Nothing needed |
| Delete project `404` (the API answers `204` for a missing project, so this is not expected; handled anyway) | Confirm closes, list reloads, status "{name} was already deleted." | Nothing needed |
| Paste box empty or only spaces (UI shape check) | Under the paste box: "Paste the requirements text first." No request | Paste text, Add text |
| File larger than `ProjectRules.maxFileBytes`, known before sending (UI pre-check, §5.2) | **At the upload control** (under the drop zone), no row, nothing sent: "{fileName}: The file is larger than the {maxFileSize} limit. Split it into smaller documents." (UI copy that mirrors the API's text) | Split the file; choose smaller files |
| Upload `413` `Documents.TooLarge` (D7: no document row is stored) | **At the upload control only**, no row: "{fileName}: " + the API's message ("The file is larger than the 100 MB limit. Split it into smaller documents."). For pasted text the message shows under the paste box, without the prefix | Split; upload again |
| Upload `400` `errors.content` (`Documents.Empty`, e.g. a 0-byte file) | At the upload control, no row: "{fileName}: The document is empty." (the API's message). For pasted text, under the paste box | Choose another file |
| Stored failure `Documents.UnsupportedType` (e.g. a plain ZIP, `.xlsx`, `.docm` or another binary file) | Row **Failed** with `failure.message` ("This file type is not supported. Accepted types: .txt, .md, .markdown, .pdf, .docx or .pptx. Paste the text instead, or save it as .txt, .md, .markdown, .pdf, .docx or .pptx.") | **Delete**; paste the text, or save as one of the six types and upload again |
| Stored failure `Documents.LegacyOfficeFile` (an old `.doc`, `.ppt` or `.xls` file, or a password-protected Office file) | Row **Failed** with `failure.message` ("This is an older Word or PowerPoint file (.doc, .ppt) or a password-protected Office file, and it cannot be read. Open it in Word or PowerPoint, save it as .docx or .pptx without a password, and upload it again.") | **Delete**; save as `.docx` or `.pptx` without a password, upload again |
| Stored failure `Documents.EncryptedPdf` | Row **Failed** with `failure.message` ("This PDF is password-protected, so its text cannot be read. Save a copy without a password and upload that.") | **Delete**; save a copy without a password, upload it |
| Stored failure `Documents.ScannedPdf` | Row **Failed** with `failure.message` ("This PDF has almost no selectable text; it looks like a scanned image. Upload a PDF with selectable text, or paste the text instead.") | **Delete**; upload a PDF with selectable text, or paste the text |
| Stored failure `Documents.PackageLimitExceeded` | Row **Failed** with `failure.message` ("This file has more than 10000 internal parts or a part larger than 256 MB when unpacked, so it was not opened. Split it into smaller documents.") | **Delete**; split the file, upload the parts |
| Stored failure `Documents.ElementTooLarge` (a Word or PowerPoint file with one paragraph or shape above the configured size cap) | Row **Failed** with `failure.message` ("One paragraph or shape in this file is too large to read. Split it into smaller paragraphs or slides and upload it again.") | **Delete**; fix the file as the message says, upload it again |
| Stored failure `Documents.DamagedFile` | Row **Failed** with `failure.message` ("The file could not be read; it may be damaged. Open it, save a new copy and upload that.") | **Delete**; save a new copy, upload it |
| Stored failure `Documents.NotUtf8Text` (D5) | Row **Failed** with `failure.message` ("The file is not UTF-8 text. Save it as UTF-8 and upload it again.") | Delete; save as UTF-8, upload again |
| Stored failure `Documents.NoText` (only spaces or blank lines) | Row **Failed** with `failure.message` ("The document contains no text.") | Delete; choose another file |
| Stored failure `Documents.TooManyChunks` | Row **Failed** with `failure.message` ("This document needs more than 500 chunks; the limit is 500. Split the document into smaller documents.") | Delete; split the document, upload the parts |
| Stored failure `Documents.ProcessingInterrupted` (D6: three tries after restarts) | Row **Failed** with `failure.message` ("Processing was interrupted 3 times. Upload the document again.") | Delete, upload again |
| Stored failure `Documents.ProcessingError` | Row **Failed** with `failure.message` ("Processing failed unexpectedly. Upload the document again.") | Delete, upload again |
| Stored failure with any other `failure.code` | Row **Failed** with `failure.message` verbatim | Delete |
| Network failure during an upload or paste (request error before `202`) | Row **Failed**: "The upload stopped because the connection was lost. Check that the PlanForge API is running, then try again." | **Retry upload** (the file or text is still in the page), or **Remove** |
| Upload or paste `404` (project deleted meanwhile) | Row **Failed**: "This project no longer exists, so the document was not added." | Back to projects |
| Upload or paste 5xx | Row **Failed**: "The document could not be added. Try again." | **Retry upload** or **Remove** |
| Progress stream lost and not back after reconnecting (§5.2) | In the row, under the last known stage: "Live progress lost. The document may still be processing." + **Refresh status** | Refresh status (reloads the row's state and reopens the stream) |
| Live progress stream answers `404` | `EventSource` exposes no status code, so the UI cannot tell a `404` from any other failed stream. It ends the same way as any lost stream: "Live progress lost. The document may still be processing." + **Refresh status** (accepted deviation from the ux-review) | Refresh status |
| Refresh status returns `404` (document or project deleted elsewhere) | The row is removed; the status region says "{fileName} is no longer in this project." | Nothing needed |
| Refresh status fails (network, 5xx) | Same line becomes "Could not get the status. Try again." | Refresh status again |
| Delete document network or 5xx | In the confirm dialog: "Could not delete {fileName}. Try again." | Delete again, Cancel |
| Delete document `404` | Confirm closes, the row is removed, status "{fileName} was already deleted." | Nothing needed |

No ProblemDetails `title`, status code, document ID or stack trace is shown on screen. The UI
never writes its own reason for a server-side rejection: it shows the document's
`failure.message` (or the API's message for a `413` or `400`, prefixed with the file name because
those responses carry none), so new formats and limits need no UI change. `failure.code` is not
shown.

## 5. Screens

### 5.1 Projects (`/projects`, `pages/projects-page/`)

**Wide (≥ 1024 px), populated**

```
+------------------------------------------------------------------------------+
| [Skip to main content]                                                        |
| PlanForge        Nav: [Resource pool] [Projects]                              |
+------------------------------------------------------------------------------+
| h1 Projects                                             [Create project]     |
| 3 projects                                                                    |
| Each project holds the requirements documents that planning reads.          |
|                                                                               |
| (status region: "Created Billing portal."  - only after an action)            |
|                                                                               |
| +--------------------------------------------------------------------------+ |
| | h3 <Billing portal>   12 weeks   2 documents   Updated 28 Nov 2026        | |
| |    (link)                                              [Edit] [Delete]   | |
| +--------------------------------------------------------------------------+ |
| | h3 <Claims intake>     6 weeks   No documents  Updated 27 Nov 2026        | |
| |                                                        [Edit] [Delete]   | |
| +--------------------------------------------------------------------------+ |
+------------------------------------------------------------------------------+
```

**Narrow (< 600 px), populated**

```
+------------------------------+
| h1 Projects                  |
| 3 projects                   |
| Each project holds ...       |
| [     Create project       ] |
| +--------------------------+ |
| | h3 <Billing portal>      | |
| | 12 weeks · 2 documents   | |
| | Updated 28 Nov 2026      | |
| | [  Edit  ] [  Delete  ]  | |
| +--------------------------+ |
+------------------------------+
```

**Regions** (reading order):

1. **App shell**: skip link, product name, nav with "Projects" as the current page.
2. **Page header**: `h1` "Projects" (`tabindex="-1"`, focus target after a reload); the project
   count; one intro line; **Create project** primary button. Count, intro and button show only
   in the populated state.
3. **Status region**: the page's persistent, visually hidden `role="status"` region (loading
   label or success message). The success message is also shown as a toast, which takes no
   space in the page.
4. **Content**: loading, error, empty or the project list (design system *Record list*, full
   variant: each project name is an `h3` under a visually hidden `h2` "Your projects").
5. **Dialogs**: create/edit (§5.3) and delete confirm (§5.4).

**What each value is**

| On screen | Source |
|---|---|
| Project name (row heading and link, dialog titles, messages) | `ProjectSummary.name`, as text |
| "12 weeks" | `ProjectSummary.durationWeeks` + " weeks" ("1 week" for 1) |
| "2 documents" | `ProjectSummary.documentCount`: "No documents", "1 document", "{n} documents". A count from the API, not the length of a list the UI holds |
| "Updated 28 Nov 2026" | `ProjectSummary.updatedAt`, formatted `d MMM y` in English |
| "3 projects" | the length of the list the API returned ("1 project") |
| Row order | the order of `GET /api/projects` (by name, then ID), not re-sorted by the UI. A created project is not listed on this page in the session, because creating opens its detail page |
| Limit hints in the dialog (§5.3) | `ProjectRules.maxNameLength`, `minDurationWeeks`, `maxDurationWeeks` from `GET /api/projects/rules` |

**Components**

| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `projects-page` | page (smart), `pages/projects-page/` | store: projects (`ProjectSummary[]`), rules (`ProjectRules \| null`), load status, save status and field errors (`ValidationProblem.errors`), form error, delete status and error, status message | navigation to `/projects/{id}` after create; calls `loadProjects()` (list and rules in parallel), `createProject(ProjectRequest)`, `updateProject(id, ProjectRequest)`, `deleteProject(id)`, `clearSaveErrors()` |
| `project-list` | presentational, `features/projects/components/project-list/` | projects (`ProjectSummary[]`) | `editRequested` (project `id`), `deleteRequested` (project `id`); the name is a `routerLink`, not an output; exposes `focusAction(projectId, 'edit' \| 'delete')` |
| `project-form` | presentational, `features/projects/components/project-form/` (shared by both pages of this feature) | mode (`create \| edit`), project (`ProjectSummary \| ProjectDetail \| null`), rules (`ProjectRules \| null`), field errors, form error, saving | `submitted` (`ProjectRequest`), `cancelled`, `fieldEdited` (error key) |
| `rm-dialog`, `rm-confirm-dialog`, `rm-error-summary`, `rm-text-field`, `rm-number-field`, `rmButton`, `rm-empty-state`, `rm-loading-state`, `rm-error-state` | presentational, `shared/ui/` | see the design system | see the design system |
| `ToastService` | singleton, `core/toast/` (shown by `rm-toast-host` in the app shell) | the store's status message: when `ProjectsStore` sets it, the page calls `show(text)` (kind standard) | none |

**States**

| State | When | What is shown |
|---|---|---|
| Loading | `GET /api/projects` in flight | `h1` only; "Loading your projects…" in the status region |
| Error | the request failed | `h1` only; error state "Could not load your projects", message from §4, "Try again" |
| Empty | zero projects | `h1` only; empty state heading "No projects yet", message "Create a project for each piece of work you want to plan. You add its requirements next.", primary button "Create project" |
| Populated | one or more projects | the wireframe |
| Populated + status | after edit or delete | as populated; the success message is a toast and is written into the status region |

**Interactions**

| Action | Visible result | Output / store method |
|---|---|---|
| Page opens | loading, then populated, empty or error | `loadProjects()` |
| Try again | loading, then the result; focus on `h1` | `loadProjects()` |
| Create project (header or empty state) | create dialog opens; status cleared | `clearSaveErrors()` |
| Save succeeds (create) | dialog closes; the browser goes to `/projects/{id}` of the new project; its persistent, visually hidden status region reads "Created {name}. Next, add its requirements." (the store holds the message; it is not passed in router state) | `createProject(...)` → `201` → navigate |
| Project name link | goes to `/projects/{id}` | `routerLink` |
| Edit (row) | edit dialog with the project's values | `editRequested(id)` |
| Save succeeds (edit) | dialog closes; status "Saved changes to {name}."; the list is refreshed quietly (no loading state), because the `200` returns a `ProjectDetail` without `documentCount` and the order is by name | `updateProject(...)` → `200`, then `GET /api/projects` |
| Delete (row) | confirm dialog (§5.4) | `deleteRequested(id)` |
| Delete succeeds | row gone; count updates; status "Deleted {name}."; empty state if none left | `deleteProject(id)` → `204` |

**Keyboard and focus**

- **Tab order**: skip link → nav (Resource pool, Skills, Projects) → Create project → list panel
  body (fit-to-screen mode only, while it overflows) → per project, in list order: name link,
  Edit, Delete. Empty state: … → Create project. Error: … → Try again.
- **Keys**: Enter opens a project link; Enter or Space activate buttons. No custom shortcuts.
- **Focus after create dialog Cancel**: the Create project button that opened it. After a
  successful create: the detail page's `h1` (§5.2).
- **Focus after edit dialog** (saved or cancelled): that row's Edit button (by `id`).
- **Focus after delete**: Cancel → that row's Delete. Deleted → the name link of the row now in
  the same position; if it was the last row, the previous row's name link; if none left, the
  empty state's Create project. `404` → `h1` after the reload.
- **Announced** (polite, status region): loading label, success messages. Load error through the
  error state's `role="alert"`.

**Responsive**

- **Wide** (visual refresh: header with `h1` and the count beside it, Create project on the same
  line): content column at most `--size-content-max`, padding `--space-6`. The list stays a
  record list in a panel (`--radius-md`, `--shadow-raised`), rows at least `--size-row-height`.
  Each project is one grid row: name (`minmax(12rem, 2fr)`), weeks (`7rem`), documents (`9rem`), updated
  (`minmax(9rem, 1fr)`), actions (`auto`, compact buttons). `--color-border` dividers on a
  `--color-surface` panel.
- **Medium**: name and actions on the first line; weeks, documents and updated on the second,
  separated by " · ".
- **Narrow**: padding `--space-4`; header stacks, Create project full width. Each project is a
  card (`--radius-md`, `--shadow-raised`): name, "12 weeks · 2 documents", updated, then Edit
  and Delete at equal width. No sideways scrolling at 320 px.

**Fit-to-screen mode (2026-11-30, Draft for Gate 1)**: only at wide widths (≥ 1024 px) and at
least 640 px tall; outside it the layout above applies and the page scrolls.

- The page is a grid filling `<main>`: page header and the hidden status region (`auto`; no
  status line, the toast floats over the sheet), then
  the panel row `minmax(var(--size-fit-content-min), 1fr)`; bottom padding `--space-6`.
- The list panel is an `rm-fit-panel` **without a visible header**: the page header already holds
  the `h1`, the count and Create project, which stay in view. The visually hidden `h2` "Your
  projects" stays first in the panel, outside the scroll body, and names the scroll region
  (`labelledBy` its id).
- A long list (30 projects) scrolls inside the panel body; while it overflows the body is a
  focusable region named "Your projects".
- Empty, loading, error and one project: the panel is as tall as its content; no scroll region.
- Focus moved to a row's link or Edit button (after edit or delete) is scrolled into view by
  `focus()`. A successful create navigates to the detail page, so no reveal is needed.

**Copy**

| Element | Text |
|---|---|
| Nav link, page heading | Projects |
| Count | {n} projects · 1 project |
| Intro | Each project holds the requirements documents that planning reads. |
| List heading (visually hidden `h2`) | Your projects |
| Primary button | Create project |
| Row values | {n} weeks · 1 week; {n} documents · 1 document · No documents; Updated {d MMM y} |
| Row buttons | Edit · Delete (accessible names "Edit {name}", "Delete {name}") |
| Loading | Loading your projects… |
| Load error | Could not load your projects · The PlanForge API did not respond. Check that it is running, then try again. · Try again |
| Empty | No projects yet · Create a project for each piece of work you want to plan. You add its requirements next. · Create project |
| Status after edit / delete / delete `404` | Saved changes to {name}. · Deleted {name}. · {name} was already deleted. |

### 5.2 Project detail (`/projects/:projectId`, `pages/project-detail-page/`)

**Visual refresh and layout decision (2026-11-30, approved).** The **documents list comes
first**, in reading order and in keyboard order; the *Add requirements* panel is a **side column
on the right on wide screens** and sits **below the list** on medium and narrow screens. The
documents are a **Data table** ([design-system.md](design-system.md#data-table)) from 600 px up
(columns Name, Size, Stage, Actions); below 600 px they stay stacked cards. The project header
puts `h1`, the weeks and Edit on one line under the back link. Behaviour, stages, announcements
and copy not named here are unchanged. In the DOM the Documents section comes before Add
requirements, so the visual order, reading order and tab order agree at every width.

**Wide (≥ 1024 px), populated**

```
+------------------------------------------------------------------------------------------+
| PlanForge        [Resource pool]  Projects                                    56 px bar   |
+------------------------------------------------------------------------------------------+
|   < Back to projects                                      (--space-6 page padding)       |
|   h1 Billing portal (serif)   12 weeks                                          [Edit]   |
|   (status region: hidden when empty; success = one line)         (--space-6)             |
|                                                                                          |
|   .------------------------------------------------------.    .----------------------.   |
|   |  h2 Documents (5)                                    |    |  h2 Add requirements |   |
|   |  Name              Size    Stage              (Actions) | 32 | Add the requirements |   |
|   |------------------------------------------------------| px | as files or paste    |   |
|   |  scope-v2.md      2.4 MB   (v) Ready        Delete   |    | them. Each file or   |   |
|   |                            42 chunks                 |    | paste becomes one    |   |
|   |  billing-rules.md  640 KB  (o) Chunking     Delete   |    | document.            |   |
|   |  Pasted text     18.3 KB   (c) Queued       Delete   |    |                      |   |
|   |  old-brief.doc    412 KB   (!) Failed       Delete   |    |  h3 Upload files     |   |
|   |                            This file type is not     |    |  .- - - - - - - - -. |   |
|   |                            supported. Accepted ...   |    |  ¦ Drag files here, ¦ |   |
|   |  big-spec.txt      88 MB   (^) Uploading 20 %        |    |  ¦ or [Choose files]¦ |   |
|   |                            [###-----------]          |    |  '- - - - - - - - -' |   |
|   |                                       Cancel upload  |    |  Accepted: .txt, ... |   |
|   '------------------------------------------------------'    |  Up to 100 MB each.  |   |
|                                                               |  (upload message,    |   |
|        document table: 1fr                                    |   role=alert)        |   |
|                                                               |  h3 Paste text       |   |
|                                                               |  Requirements text   |   |
|                                                               |  [                 ] |   |
|                                                               |          [Add text]  |   |
|                                                               '----------------------'   |
|                                                                   side column: 20rem     |
+------------------------------------------------------------------------------------------+
```

`(o)`, `(^)`, `(v)`, `(!)`, `(c)` stand for the stage icons of the *Processing status* pattern
(`Queued` is the clock). The stage detail (chunks, the failure reason, the bar with its
percentage) sits on a second line **inside the Stage cell**, not in a second table row. Stored
documents are listed oldest first, as the API sends them; uploads in progress sit below them.
The side column is `20rem` wide; the table takes the rest.

**Medium (600–1023 px)**: one column. The Documents table (full width) comes first, then the
Add requirements panel below it (Upload files, then Paste text, stacked).

**Narrow (< 600 px)**

```
+------------------------------+
| < Back to projects           |
| h1 Billing portal            |
| 12 weeks                     |
| [          Edit            ] |
| h2 Documents (3)             |
| +--------------------------+ |
| | scope-v2.md              | |
| | 2.4 MB                   | |
| | (o) Extracting 45 %      | |
| | [##########-----------]  | |
| | [        Delete        ] | |
| +--------------------------+ |
| h2 Add requirements          |
| Add the requirements ...     |
| h3 Upload files              |
| +--------------------------+ |
| | [     Choose files     ] | |
| | Accepted: .txt, .md,     | |
| | .markdown, .pdf, .docx,  | |
| | .pptx.                   | |
| | Up to 100 MB per file.   | |
| +--------------------------+ |
| h3 Paste text                |
| Requirements text            |
| [                          ] |
| [         Add text         ] |
+------------------------------+
```

On narrow screens the drop zone keeps its border but drops the "Drag files here, or" text
(touch devices rarely drag files); the Choose files button does the same job.

**Regions** (reading order):

1. **App shell**, Projects current.
2. **Back link**: "Back to projects" (`<a routerLink="/projects">`, a link because it navigates).
3. **Project header**: `h1` with `ProjectDetail.name` (`tabindex="-1"`, focus target on arrival and
   after reloads) with "{n} weeks" beside it, and the **Edit** secondary button right-aligned on
   the same line (narrow: Edit full width under the weeks) (opens §5.3 in edit mode).
4. **Status region**: the page's persistent, visually hidden `role="status"` region, present
   before anything is written to it. It carries the loading label, the created-project message
   and the processing announcements below. The created-project message is held by the store
   when the create succeeds and written into this region by the page; it does not travel in
   router state. Failure messages are announced only in this hidden region. Success messages
   are shown as a *Toast* (design system), not as a line above the Documents section; the
   success text is placed in the hidden region as well, which announces it.
5. **Documents** (`section`, panel with `h2` "Documents ({n})"; **first in reading and keyboard
   order**): from 600 px up a *Data table* with columns Name (row header, with the size in its own
   column), Size, Stage and Actions; below 600 px stacked cards (*Record list*, compact variant:
   no heading per document; the list is labelled by the `h2`). Stored documents come first in the
   API's order (oldest first), then uploads in progress and local failures in the order they
   were added.
6. **Add requirements** (`section`, panel with `h2`; **after the documents in the DOM**): one
   intro sentence, then the two blocks stacked inside one panel (the side column on wide;
   below the documents on medium and narrow):
   - **Upload files** (`h3`): the *File drop zone* pattern with the Choose files button, the
     accepted-types hint and a message line for rejected files (D7).
   - **Paste text** (`h3`): a text-area field and the **Add text** button, in a native `<form>`.
7. **Dialogs**: edit project (§5.3), delete document confirm (§5.5), leave-during-upload
   confirm (below).

**What each value is**

| On screen | Source |
|---|---|
| Project name, weeks | `ProjectDetail.name`, `ProjectDetail.durationWeeks`, from `GET /api/projects/{id}` |
| Accepted types in the hint and the picker's `accept` attribute | `ProjectRules.acceptedFileExtensions` (strings such as `.txt`), from `GET /api/projects/rules`: hint "Accepted: .txt, .md, .markdown, .pdf, .docx, .pptx."; `accept=".txt,.md,.markdown,.pdf,.docx,.pptx"` (extensions only, the contract has no media types). No literal list in the UI |
| "Up to 100 MB per file." | `ProjectRules.maxFileBytes`, shown with the size display rule below |
| Document name | `RequirementsDocument.fileName` (already sanitised by the API, ADR 0011), as plain text, for every row with no special case. The API stores "Pasted text" as the `fileName` of every pasted document |
| Document size | `RequirementsDocument.sizeBytes`, size display rule. While uploading: the selected file's size from the browser |
| Stage | `RequirementsDocument.status` (`DocumentStatus`) on load, then `DocumentProgressEvent.status` from the stream; *Uploading* is a UI-only stage before the API has the document (table below) |
| Percentage while uploading | the browser's upload progress event for the request (bytes sent of total), the only value the UI derives, because only the browser knows it |
| Percentage while extracting | `DocumentProgressEvent.percent` (0–100, `null` when not measurable). The API does not store the percent, so after a reload (or a stream reconnect snapshot) an extracting row shows the stage text only, with no bar and no number, until the next `progress` event that carries a percent |
| "42 chunks" | `RequirementsDocument.chunkCount` / `DocumentProgressEvent.chunkCount` |
| Failure reason | `RequirementsDocument.failure.message` / `DocumentProgressEvent.failure.message`, verbatim; for UI-only failures, the UI copy in §4 |
| "Documents (3)" | the number of rows in the list, including uploads in progress |

**Stages** (the frontend maps each `DocumentStatus` value one to one; `Uploading` is the only
UI-only stage; D8 adds `Queued`, shown before `Checking`):

| UI stage | Comes from | Label | Icon (decorative, `aria-hidden`) | Progress shown | Row actions |
|---|---|---|---|---|---|
| `uploading` | UI only: request in flight, before `202` | Uploading | upload arrow | determinate bar + "{n} %" | Cancel upload |
| `queued` | API status `Queued` (accepted, waiting for the worker; also after a restart, D6) | Queued | clock (kind `waiting`) | text only, no bar | Delete |
| `checking` | API status `Checking` | Checking | spinner (stops under reduced motion) | text only, no bar | Delete |
| `extracting` | API status `Extracting` | Extracting | spinner | determinate bar + "{n} %" when `percent` is not `null`; text only when it is | Delete |
| `chunking` | API status `Chunking` | Chunking | spinner | text only, no bar | Delete |
| `ready` | API status `Ready` | Ready · {chunkCount} chunks ("1 chunk") | check, `--color-success` | none | Delete |
| `failed` | API status `Failed`, or a UI-only failure (connection lost, 5xx, project gone) | Failed | error, `--color-danger` | none; the reason under the label | Delete (stored) or Remove (never stored); plus Retry upload after a network failure |

A stage that has no measurable percentage shows no bar at all, rather than a fake or
indeterminate bar, so a number on screen always means something. The label text carries the
stage; colour and icon only repeat it.

**Size display** (formatting, not business logic): bytes in binary units with one decimal,
1 KB = 1,024 bytes and 1 MB = 1,048,576 bytes: "512 bytes", "18.3 KB", "2.4 MB", "100 MB" for
exactly 104,857,600 bytes (no ".0" when the value is whole). One pure formatter in
`features/projects/`, dot as decimal separator, not the browser locale. The plan (§3.4) defines MB as bytes / 1,048,576,
so this rule and the API's messages agree.

**Components**

| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `project-detail-page` | page (smart), `pages/project-detail-page/` | store: project (`ProjectDetail`), rules (`ProjectRules`), upload messages (rejected files, `string[]`), document rows (`DocumentRow[]`: a `RequirementsDocument` or a local upload, each with UI stage, percentage, failure reason, stream state), load status, not-found flag, paste error, status message, edit and delete-document state | navigation (back; `canDeactivate` while uploading); calls `loadProject(id)`, `uploadFile(File)`, `addPastedText(string)`, `cancelUpload(rowKey)`, `retryUpload(rowKey)`, `removeLocalRow(rowKey)`, `deleteDocument(documentId)`, `refreshDocumentStatus(documentId)`, `updateProject(...)` |
| `project-header` | presentational, `features/projects/components/project-header/` | name, duration weeks | `editRequested` |
| `file-drop-zone` | presentational, `shared/ui/file-drop-zone/` (new pattern) | accepted extensions (`ProjectRules.acceptedFileExtensions`), hint text, messages (`string[]`), button label, disabled | `filesSelected` (`File[]`, from the picker or a drop) |
| `paste-text-form` | presentational, `features/projects/components/paste-text-form/` | error (`string \| null`), submitting (boolean), cleared signal after success | `submitted` (the text, as pasted), `edited` (to clear the error) |
| `document-list` | presentational, `features/projects/components/document-list/` | rows (`DocumentRow[]`; each row's reason is text from the API or §4). Renders a data table at 600 px and up and stacked cards below, one structure at a time | `deleteRequested` (document `id`), `cancelUploadRequested` (row key), `retryUploadRequested` (row key), `removeRequested` (row key), `refreshStatusRequested` (document `id`); exposes `focusRowAction(rowKey)` |
| `rm-processing-status` | presentational, `shared/ui/processing-status/` (new pattern) | kind (`running` for uploading, checking, extracting, chunking; `done` for ready; `failed`), label (the stage label from the stage table), percentage (`number \| null`), detail (chunk count text or reason), progress label (accessible name). `document-list` maps the row's UI stage to these inputs | none |
| `rm-progress-bar` | presentational, `shared/ui/progress-bar/` (new pattern) | value (0–100), label | none |
| `rm-text-area-field` | presentational, `shared/ui/text-area-field/` (new form-field kind) | label, hint, errors, fieldId, rows | value (`model()`) |
| `project-form`, `rm-dialog`, `rm-confirm-dialog`, `rmButton`, `ToastService` (success, via `DocumentAnnouncer` kind success), `rm-loading-state`, `rm-error-state`, `rm-empty-state` | as in §5.1 and the design system | | |

The store owns the HTTP upload, the event streams and the merge of events into rows. The
components only display rows and emit intent. The UI never decides whether a document is
acceptable, except the empty-paste and file-size pre-checks below, both of which the API also
enforces.

**States**

| State | When | What is shown |
|---|---|---|
| Loading | `GET project` (its response holds the documents) and `GET rules` in flight | back link and a visually hidden `h1` "Project"; loading state "Loading the project…" (label in the status region) |
| Error | either request failed | back link; error state "Could not load this project", message, Try again |
| Not found | `GET project` returned `404` | back link; panel `h1` "This project no longer exists", "It may have been deleted.", link "Back to projects" |
| Populated, no documents | loaded, zero documents | header, then the Documents panel with "Documents (0)" and the text "No documents yet. Use Add requirements to upload a file or paste text." (plain text inside the panel, no table, no button: Add requirements is beside or below it) |
| Populated | loaded, one or more documents | the wireframe |
| Processing | at least one row is uploading, queued, checking, extracting or chunking | rows show their stage; the rest of the page stays usable (more uploads, paste, edit) |
| Processing, after a reload | the page was opened or reloaded while a row is `Extracting` | that row shows the label "Extracting" with no bar and no number; the bar and "{n} %" appear when the next `progress` event brings a percent (it stays text only while `percent` is `null`). This is expected, not an error, and nothing is announced |
| Stream lost | a row's stream did not come back (below) | that row keeps its last stage and adds "Live progress lost. The document may still be processing." and **Refresh status** |

**Adding documents**

- **Choose files**: a `<button>` that opens the native file picker (the `<input type="file"
  multiple>` is visually hidden and not in the tab order; the button triggers it). Several files
  may be chosen; each becomes its own row and its own upload, started at once.
- **Drag and drop**: dropping one or more files on the drop zone does the same as choosing them.
  While files are dragged over it, the zone shows its *drag-over* state and the text "Drop to
  upload". Files dropped elsewhere on the page are ignored (the page prevents the browser from
  opening them) and nothing else happens.
- **Size pre-check**: a file whose size is above `ProjectRules.maxFileBytes` is not sent. The
  too-large message from §4 shows at the upload control (the message line under the drop zone),
  and no row is added (D7). This saves a long upload that the API would stop anyway; it compares
  with the API's value, holds no literal 100 MB, and the API remains the authority. Its `413`
  (and `400` for an empty file) show in the same message line, also with no row, because the API
  stores nothing.
- **No type pre-check**: the type is decided from the content by the API (FR-5). The `accept`
  attribute only filters the picker; a dropped file of any type is uploaded; the API stores it
  as a Failed document and its `failure.message` shows in the row (§4).
- **Upload messages**: the message line is a `role="alert"` list, one item per rejected file,
  cleared when the next files are chosen or dropped. Pasted text has its own message under the
  paste box.
- **Paste**: Add text sends the text exactly as pasted (as `text/plain`, no file name). The only
  UI check is that it is not empty or spaces only. On `202` the box is cleared and a row
  "Pasted text" appears. The API treats pasted text as Markdown (D4), so its headings are used.
  On a `413` or `400` the API's message shows under the box (no row) and the text stays; on a
  network failure or 5xx the text stays and a Failed row offers Retry upload and Remove.
  While the paste is uploading, Add text is busy ("Adding…").
- **Accepted types**: the hint and `accept` list are built from `ProjectRules.acceptedFileExtensions`, so
  now that the API accepts `.pdf`, `.docx` and `.pptx` (Day 3b), the hint reads "Accepted: .txt, .md,
  .markdown, .pdf, .docx, .pptx." with no UI change. Only text-based PDFs work; scanned, password-protected and
  older Office files fail with the messages in §4. The intro says "files" and "text", never "text files only".

**Live progress**

- After `202`, the row takes the created document from the response (`DocumentResponse`, status
  `Queued`) and the store opens `GET /api/projects/{projectId}/documents/{documentId}/events`
  (server-sent events, event type `progress`, data `DocumentProgressEvent`) for it.
- Each event replaces the row's stage, percentage, chunk count and failure reason. The stream is
  closed when the row reaches `ready` or `failed`, or the row is deleted, or the user leaves the
  page.
- Events for a row arrive in stage order; if an event carries a stage earlier than the row's
  current one, the row still shows the event (the API is the source of truth).

**Returning and reconnecting**

- **Returning to the page** (navigation back, reload, a new tab): the page loads
  `GET project`, whose response holds the documents; each row shows its stored status at once;
  for every row whose status is `Queued`, `Checking`, `Extracting` or `Chunking`, the store opens
  its event stream. The first event of every connection is a snapshot from the database (plan
  §3.3), so the row is correct even if the stage changed between the two requests.
- **Short drop**: `EventSource` reconnects by itself. While it is reconnecting the row keeps its
  last stage; nothing is announced, nothing is shown (a few seconds of no change is normal).
- **Lost**: when the stream has failed to reconnect three times in a row (a constant in the
  feature's data-access code, not a magic number in a component) or the server closes it
  without a final stage, the store stops retrying and the row shows "Live progress lost. The
  document may still be processing." with **Refresh status**. Refresh status reloads that
  document (`GET /api/projects/{projectId}/documents/{documentId}`) and, if it is still
  processing, opens a new stream. Processing on the server is not affected by a lost stream.
- **The project or document was deleted elsewhere**: `EventSource` exposes no status code, so a
  `404` on the stream cannot be told apart from other failures and ends in "Live progress lost"
  like any lost stream. The row is removed only when **Refresh status** (a normal HTTP request)
  returns `404`; the status region then says "{fileName} is no longer in this project."
- **After an API restart** (D6): unfinished documents go back to `Queued` and are tried again, up
  to 3 attempts, then `Failed` with `Documents.ProcessingInterrupted`. The stream usually
  reconnects by itself and its snapshot shows the stage; if not, the row reaches the Lost state
  and Refresh status shows the current stage. The UI shows no attempt count.

**Leaving during an upload**

- An upload is sent by this page; leaving it stops the upload. While any row is `uploading`:
  - In-app navigation (back link, nav, browser back) opens a confirm dialog "Stop uploading?",
    message "{n} files are still uploading. If you leave, those uploads stop and the files are not
    added. Documents already being processed carry on." (one file: "{fileName} is still
    uploading. …"), buttons **Stay** (secondary, initial focus) and **Leave and stop uploads**
    (danger).
  - Closing or reloading the tab triggers the browser's own leave prompt (`beforeunload`).
- Rows in `queued`, `checking`, `extracting` or `chunking` never block leaving: that work runs on the
  server.

**Interactions**

| Action | Visible result | Output / store method |
|---|---|---|
| Page opens | loading, then populated, not found or error; focus on `h1` when loaded | `loadProject(id)` |
| Edit | edit dialog (§5.3) | `editRequested` |
| Save succeeds (edit) | dialog closes; header shows the response values; document title updates; status "Saved changes to {name}." | `updateProject(...)` → `200` |
| Choose files, then pick files | one row per file at the end of the list, stage Uploading 0 % (a file over the limit gets a message at the upload control instead, no row) | `filesSelected` → `uploadFile(file)` per file |
| Drop files on the zone | same as Choose files | `filesSelected` |
| Add text with text | Add text busy; a "Pasted text" row in Uploading; on `202` the box clears | `submitted` → `addPastedText(text)` |
| Add text with an empty box | error under the box; no row, no request | none (shape check in `paste-text-form`) |
| Cancel upload (uploading row) | the request is aborted; the row disappears; status "Stopped uploading {fileName}." No confirmation: nothing was stored and the file can be added again | `cancelUploadRequested` → `cancelUpload(rowKey)` |
| Retry upload (failed row after a network failure) | the same row returns to Uploading 0 % with the same file or text | `retryUploadRequested` → `retryUpload(rowKey)` |
| Remove (failed row that was never stored) | the row disappears; no request, no confirmation | `removeRequested` → `removeLocalRow(rowKey)` |
| Delete (stored row, any stage, also while processing; D3) | confirm dialog (§5.5) | `deleteRequested(id)` |
| Refresh status | the button is busy ("Refreshing…"); then the row updates, or is removed on `404` | `refreshStatusRequested(id)` |

**Keyboard and focus**

- **Tab order** (documents first, 2026-11-30): skip link → nav → Back to projects → Edit →
  Documents panel body (fit-to-screen mode only, while it overflows) → per document row, in list order: its action buttons (Cancel upload; or Retry upload, Remove; or
  Refresh status, Delete; or Delete) → Choose files → Requirements text → Add text. Rows
  themselves, progress bars and status text are not focusable; screen reader users read them in
  the table (name as row header, then Size, Stage) or list. With many documents the Add
  requirements controls are far down the tab order; the skip link does not help here, so the
  page does not add one. In fit-to-screen mode the Add requirements panel body sits between the
  last document row and Choose files, and is a tab stop only while it overflows.
- **Keys**: Enter or Space on Choose files opens the picker; Enter in the text area adds a new
  line (it does not submit; Add text submits). No custom shortcuts; drag and drop is never the
  only way (WCAG 2.5.7).
- **On arrival** (from the list or after create): focus on the `h1` once the project has loaded.
- **After choosing or dropping files**: focus stays where it was (on Choose files); the new rows
  are announced (below).
- **After files are rejected** (over the limit, `413`, `400`): focus stays on Choose files; the
  message line is a `role="alert"` list and Choose files points to it with `aria-describedby`.
- **After Add text succeeds**: focus stays in the (now empty) text area. **After an empty-paste
  error**: focus moves to the text area, which is described by the error through
  `aria-describedby`, so the error is read out when the text area takes focus. The error has no
  `role="alert"`.
- **After Cancel upload or Remove**: focus on the first action of the row now in the same
  position; if there is none below, the previous row's first action; if the list is empty,
  Choose files.
- **After Retry upload**: focus moves to that row's Cancel upload.
- **After a delete**: see §5.5.
- **After the edit dialog**: the Edit button.
- **When a row's stage changes**: focus never moves. If the focused button disappears because of
  a stage change (Cancel upload goes away at `202`), focus moves to the button that replaces it in
  the same row (Delete).
- **Announced** through the status region, polite, **only these moments**, never percentages:
  - files added: "Uploading {fileName}." (several at once: "Uploading {n} files.");
  - pasted text accepted: "Pasted text added. Processing has started.";
  - a document reaches `ready`: "{fileName} is ready: {chunkCount} chunks.";
  - a document reaches `failed` (including pre-check and network failures): "{fileName} failed:
    {reason}";
  - stream lost: "Live progress lost for {fileName}.";
  - success messages from actions (edit, cancel, delete).
  Queued, checking, extracting and chunking are not announced (they can pass in under a second for a
  text file). When several messages fall within one second, the store joins them into one
  message, in order, so a screen reader does not cut them off. Failures use the polite region,
  not `role="alert"`, because they are the result of background work and several documents may
  fail together.
- **Progress bars** expose their value to assistive technology (`<progress max="100"
  value="45">` or `role="progressbar"` with `aria-valuenow`, `aria-valuemin="0"`,
  `aria-valuemax="100"`), named "Upload progress for {fileName}" or "Extraction progress for
  {fileName}", so a user who reaches the row hears the current value without live chatter.

**Responsive**

- **Wide (≥ 1024 px)**: content column at most `--size-content-max`, padding `--space-6`,
  bottom padding `--space-8`. Header: `h1` with the weeks beside it and Edit on the same line.
  The page body is a two-column grid: the Documents panel (`minmax(0, 1fr)`) first, the Add
  requirements panel (`20rem`) second, gap `--space-6`, top-aligned. The documents table has
  columns Name (`minmax(12rem, 2fr)`, row header, wraps long names with `overflow-wrap:
  anywhere`), Size (`6rem`, right-aligned, `--font-numeric`), Stage (`minmax(14rem, 3fr)`: icon
  and label on the first line; chunk count, failure reason or a `10rem` bar with "{n} %" on the
  second line) and Actions (`auto`, quiet compact buttons). Row minimum height
  `--size-row-height`; rows grow with their second line.
- **Medium (600–1023 px)**: padding `--space-5`; one column, the Documents table (same columns)
  first, then the Add requirements panel below it with `--space-6` between them.
- **Narrow (< 600 px)**: padding `--space-4`; Edit full width under the weeks; no table. The Documents
  panel holds stacked cards (name, size, status label and percentage, the bar on its own
  full-width line, the reason, then the actions at equal width as secondary compact buttons),
  followed by the Add requirements panel; the drop zone shows only the button and hint; Add
  text is full width. Long file names wrap (`overflow-wrap: anywhere`), never truncate. No
  sideways scrolling at 320 px.

**Fit-to-screen mode (2026-11-30, Draft for Gate 1)**: only at wide widths (≥ 1024 px) and at
least 640 px tall; outside it (medium, narrow, shorter windows, 200 % zoom) the layout above
applies, panels size to their content and the page scrolls.

```
+------------------------------------------------------------------------------------------+
| PlanForge (serif)     Resource pool  Skills  [Projects]                       56 px bar   |
+------------------------------------------------------------------------------------------+
| Back to projects                                                                          |
| h1 Billing portal  12 weeks                                                       [Edit]  |
| (no status line: success is a toast over the top of the sheet)                            |
| .------------------------------------------------------------.  .----------------------. |
| | h2 Documents (30)                                          |  | h2 Add requirements  | |  <- headers stay
| |------------------------------------------------------------|  | Add the requirements | |
| | Name                     Size   Stage                      |  |----------------------| |  <- sticky thead
| | scope.md                12 KB   (check) Ready: 14 chunks   |  | h3 Upload files      | |
| |                                                    Delete  |  | [drop zone]          | |  <- bodies scroll
| | notes.txt                3 KB   (bar) Extracting 45 %      |  | h3 Paste text        | |
| | ...                                                        |  | [text area]          | |
| | api.md                   8 KB   (clock) Queued      Delete v |  | [Add text]         v | |
| '------------------------------------------------------------'  '----------------------' |
|                                                             (--space-6 to the window edge)|
+------------------------------------------------------------------------------------------+
```

- **Layout**: the page is a grid filling `<main>`: back link, page header and the hidden
  status region (`auto`; no status line, the toast floats over the sheet), then the panel row `minmax(var(--size-fit-content-min), 1fr)` holding the
  two columns as today (`minmax(0, 1fr)` and `20rem`, gap `--space-6`). Bottom padding
  `--space-6`. Each panel is top-aligned and as tall as its content, at most the row's height.
- **Documents panel** (`rm-fit-panel`, `labelledBy` `documents-heading`): header holds the `h2`
  "Documents ({n})"; the body holds the table (sticky `<thead>`, design system *Data table*: in a
  fit-to-screen panel), the empty state or the error. With 30 documents the body scrolls and the
  heading with its count stays in view; the body is a focusable region named "Documents (30)"
  while it overflows.
- **Add requirements panel** (`rm-fit-panel`, `labelledBy` `add-heading`): header holds the `h2`
  "Add requirements" and the intro; the body holds the Upload files and Paste text blocks. On a
  window where both blocks do not fit, the body scrolls; Choose files and Add text are reached by
  Tab, and `focus()` scrolls them into view. Messages under the drop zone and the paste error
  sit in the body next to their control.
- **After files are added or text is pasted**: the first new row is scrolled into view in the
  Documents panel body with the panel's `reveal(element)`; focus stays on Choose files or the
  text area as specified above.
- **Focus after Cancel upload, Remove, Retry, delete or a stage change** lands on a row button;
  `focus()` scrolls it into view clear of the sticky header (`scroll-padding-top`).
- **Empty, loading, error, one document**: panels as tall as their content; no scroll region; no
  empty box. The not-found and load-error states have no panels and are unchanged.
- **Implementation**: `document-list` keeps its `h2` and wraps its content in `rm-fit-panel`; the
  page wraps the Add requirements heading, intro and blocks in `rm-fit-panel`.

**Copy**

| Element | Text |
|---|---|
| Document title | {name} · PlanForge |
| Back link | Back to projects |
| Weeks | {n} weeks · 1 week |
| Header button | Edit (accessible name "Edit project {name}") |
| Section heading | Add requirements |
| Section intro | Add the requirements as files or paste them as text. Each file or paste becomes one document. |
| Upload panel heading | Upload files |
| Drop zone text (medium and wide) | Drag files here, or |
| Drop zone button | Choose files |
| Drop zone drag-over text | Drop to upload |
| Drop zone hint | Accepted: {extensions, comma-separated}. Up to {maxFileSize} per file. |
| Paste panel heading | Paste text |
| Text area label | Paste text (was "Requirements text", gate 1) |
| Text area hint | Paste plain text or Markdown. |
| Paste button | Add text · busy: Adding… |
| Empty paste | Paste the requirements text first. |
| Documents heading | Requirements (h2, step 1; the summary says "{n} documents"). Was "Documents ({n})" |
| No documents | No documents yet. Use Add requirements to upload a file or paste text. |
| Documents table columns | Name · Size · Stage · (visually hidden) Actions |
| Documents table caption (visually hidden) | Documents with size and processing stage |
| Stage labels | Uploading {n} % · Queued · Checking · Extracting {n} % (or Extracting) · Chunking · Ready · {n} chunks (1 chunk) · Failed |
| Row buttons | Cancel upload · Retry upload · Remove · Refresh status · Delete (accessible names "{label} {fileName}", e.g. "Delete scope-v2.md", "Delete Pasted text") |
| Stream lost | Live progress lost. The document may still be processing. |
| Refresh status, busy | Refreshing… |
| Refresh failed | Could not get the status. Try again. |
| UI failure reasons (row) | see §4 (connection lost, project gone, could not be added) |
| Upload control messages (no row) | {fileName}: {the API's message}; over the limit before sending: {fileName}: The file is larger than the {maxFileSize} limit. Split it into smaller documents. |
| Loading | Loading the project… |
| Load error | Could not load this project · The PlanForge API did not respond. Check that it is running, then try again. · Try again |
| Not found | This project no longer exists · It may have been deleted. · Back to projects |
| Status after create (arriving from §5.1) | Created {name}. Next, add its requirements. ("below" is dropped: the Add requirements panel is on the right on wide screens) |
| Status after edit | Saved changes to {name}. |
| Status after cancel upload | Stopped uploading {fileName}. |
| Leave confirm | Stop uploading? · {n} files are still uploading. If you leave, those uploads stop and the files are not added. Documents already being processed carry on. · Stay · Leave and stop uploads |
| Announcements | see "Keyboard and focus" |

File names and document text are always rendered as text (Angular interpolation), never as
HTML, Markdown or a link. Two documents with the same name are allowed; each row stands alone
and their buttons have the same accessible name, told apart by position, size and status.

### 5.3 Create or edit project (dialog on `/projects` and `/projects/:projectId`)

```
+------------------------------------------------------------+
| h2 Create project            (edit: "Edit {name}")         |
+------------------------------------------------------------+
| All fields are required.                                   |
| (error summary: "The project was not saved" + items)       |
|                                                            |
| Name                                                       |
| At most 100 characters.                                    |
| [______________________________________]                   |
|                                                            |
| Duration (weeks)                                           |
| Whole weeks, for example 12.                               |
| [ −  12  + ]                                               |
+------------------------------------------------------------+
|                         [Cancel]  [Create project | Save]  |
+------------------------------------------------------------+
```

Narrow: full screen, Cancel and the primary button at equal width.

**Fields**

| Field | Control | Starts with (create) | Starts with (edit) | Sent as |
|---|---|---|---|---|
| Name | text field, `autocomplete="off"`, no `maxlength`; hint "At most {maxNameLength} characters." from `ProjectRules` | empty | the project's `name` | `ProjectRequest.name`, as typed (empty is sent too) |
| Duration (weeks) | number field with `inputmode="numeric"` (text input, design system); hint from `ProjectRules`; − at the left end, + at the right end, value centred; − is disabled at 1 until the rules arrive | 1 (`DEFAULT_DURATION_WEEKS`, [plan](../plans/number-field-stepper-ends.md)) | the project's `durationWeeks` | `ProjectRequest.durationWeeks`, a whole number, or missing when the box is empty |

**UI shape checks** (the request cannot be built otherwise; not business rules):

| Field | Problem | Message |
|---|---|---|
| Duration | not digits only (letters, a decimal point, a minus sign, a comma) | Enter the duration as a whole number of weeks, for example 12. |

An empty name or duration, zero, out-of-range values and long names are sent and reported by the
API (`errors.name`, `errors.durationWeeks`, §4).

**States**: open; saving (primary busy "Creating…" / "Saving…", Cancel and Escape ignored);
invalid (summary + field errors, focus on the summary); request failed (summary item from §4,
draft kept); project gone (edit `404`, body replaced by the message and **Close**); saved.

**Keyboard and focus**: on open, focus on Name. Tab: (summary and items) → Name → Duration →
Cancel → primary. Enter in a field submits. Escape cancels unless saving, without a prompt. After
close: see §5.1 and §5.2.

**Copy**

| Element | Text |
|---|---|
| Title | Create project · Edit {name} |
| Intro | All fields are required. |
| Labels | Name · Duration (weeks) |
| Name hint | At most {maxNameLength} characters. |
| Duration hint | Whole weeks from {minDurationWeeks} to {maxDurationWeeks}, for example 12. |
| Hints without `ProjectRules` (rules failed to load) | Name hint left out; duration hint "Whole weeks, for example 12." |
| Buttons | Cancel · Create project (busy: Creating…) · Save (busy: Saving…) |
| Error summary heading | The project was not saved |
| Request failed | Could not save the project. Your changes are still here; try Save again. If it keeps failing, check that the PlanForge API is running. |
| Project gone | This project no longer exists, so your changes were not saved. · Close |

### 5.4 Delete project (confirm dialog on `/projects`)

```
+------------------------------------------+
| h2 Delete Billing portal?                |
+------------------------------------------+
| The project and its 2 requirements       |
| documents, including their uploaded      |
| files, will be removed. This cannot be   |
| undone.                                  |
| (error line after a failure)             |
+------------------------------------------+
|                    [Cancel]  [ Delete ]  |
+------------------------------------------+
```

**Components**: `rm-confirm-dialog`; confirm label "Delete", busy "Deleting…"; `confirmed` →
`deleteProject(id)`.

**States**: open; deleting (Cancel and Escape ignored); failed (`role="alert"` line, both
buttons active, focus stays on Delete); done (`204` or `404`, results in §5.1).

**Keyboard and focus**: initial focus on Cancel; Tab Cancel → Delete; Escape cancels.

**Copy**

| Element | Text |
|---|---|
| Title | Delete {name}? |
| Message (`ProjectSummary.documentCount` > 1) | The project and its {n} requirements documents, including their uploaded files, will be removed. Documents still being processed stop. This cannot be undone. |
| Message (1) | The project and its requirements document, including its uploaded file, will be removed. A document still being processed stops. This cannot be undone. |
| Message (0) | The project will be removed. This cannot be undone. |
| Failure | Could not delete {name}. Try again. |

Deleting a project whose documents are still processing is allowed: the API stops their
processing, deletes everything and always answers `204`. `ProjectSummary` has no count of
documents in progress, so the processing sentence is part of the message whenever
`documentCount` is 1 or more, and the dialog has no blocked state.

### 5.5 Delete document (confirm dialog on `/projects/:projectId`)

```
+------------------------------------------+
| h2 Delete scope-v2.md?                   |
+------------------------------------------+
| The document and its uploaded file will  |
| be removed from Billing portal. This     |
| cannot be undone.                        |
| (processing: "Processing stops.")        |
+------------------------------------------+
|                    [Cancel]  [ Delete ]  |
+------------------------------------------+
```

**Components**: `rm-confirm-dialog`; `confirmed` → `deleteDocument(id)`. The store closes the
row's event stream on `204`.

**States**: open; deleting (the API stops the processing before it answers, D3, so this can take
a moment: the busy label stays until `204`; there is no 409 and no blocked state; Cancel and
Escape ignored); failed (`role="alert"`); done. If the row changes stage while the
dialog is open (it becomes ready or failed), the dialog stays open and Delete still applies.

**Keyboard and focus**: initial focus on Cancel. Cancel → that row's Delete. Deleted → the first
action of the row now in the same position, else the previous row's, else Choose files. `404` →
same as deleted.

**Copy**

| Element | Text |
|---|---|
| Title | Delete {fileName}? (a pasted document reads "Delete Pasted text?", from its `fileName`) |
| Message | The document and its uploaded file will be removed from {project name}. This cannot be undone. |
| Extra line while queued, checking, extracting or chunking | Processing stops. |
| Buttons | Cancel · Delete · busy: Deleting… |
| Failure | Could not delete {fileName}. Try again. |
| Status after delete / `404` | Deleted {fileName}. · {fileName} was already deleted. |

### 5.6 Accessibility notes (WCAG 2.2 AA)

- **Structure**: one `h1` per page; `h2` sections (Add requirements, Documents; Your projects,
  visually hidden); `h3` per project on the list and per panel on the detail page. Lists are
  `<ul role="list">`.
- **Labels**: Choose files is a real button with visible text; the hidden file input has
  `tabindex="-1"` and `aria-hidden="true"` so it is not a second, unlabelled stop. The text area
  has a visible label and hint.
- **Drag and drop** (2.5.7): never the only way; the button does everything a drop does.
- **Status by more than colour** (1.4.1): every stage is a word; icons and colours repeat it.
- **Progress** (4.1.2, 4.1.3): bars have a name and a value; stage outcomes are announced once
  through the polite status region; percentages are not announced.
- **Contrast** (light / dark, on `--color-surface`): stage colours are `--color-status-running`
  (8.0:1 / 7.6:1), `--color-success` (5.2:1 / 8.3:1), `--color-danger` (6.4:1 / 7.4:1),
  `--color-text-muted` for Queued (6.9:1 / 7.2:1); the bar fill is 6.9:1 / 6.7:1 against its track
  and the track outline 4.5:1 / 4.3:1 against the surface (design system).
- **Table structure** (1.3.1): at 600 px and up the documents are a native `<table>` with a
  visually hidden caption, `<th scope="col">` headers, the file name as `<th scope="row">` and a
  hidden "Actions" header; the Stage cell holds its detail on a second line inside the cell.
  Below 600 px a list is rendered instead; only one is in the DOM.
- **Reading and focus order** (1.3.2, 2.4.3): the DOM order is header, Documents, Add
  requirements, so the right-hand side column on wide screens does not break the order.
- **Target size** (2.5.8): Choose files and Add text 40 px high; row actions 32 px in 44 px rows.
  Smallest text 12 px.
- **Focus** (2.4.7, 2.4.11): the global focus ring; focus never moves on a background update;
  dialogs as in the design system.
- **Untrusted text**: file names and pasted text are rendered as text only.
- **Reflow** (1.4.10): narrow layout at 320 px; long file names wrap.
- **Motion**: stage spinners stop under `prefers-reduced-motion`; the label still says the stage.

## 6. Acceptance checklist

Each item can be checked by reading templates, SCSS and TypeScript (`ux-review`) or by a
DOM-level test (test-engineer). Layout items are judged from code, not a rendered screen.

**Design system additions**

- [ ] `styles.scss` declares `--color-status-running`, `--size-progress-height` and
      `--size-border-drop-zone` with the
      values in [design-system.md](design-system.md); `shared/ui/` has `progress-bar`,
      `processing-status`, `file-drop-zone` and `text-area-field` with inputs and outputs only;
      the number field accepts `inputMode` `numeric`.
- [ ] The app shell nav has "Resource pool" then "Projects"; "Projects" has
      `aria-current="page"` on `/projects` and `/projects/{id}`.

**Projects page**

- [ ] Loading, error, empty and populated states render with the copy in §5.1; loading text sits
      in a `role="status"` element that exists before loading starts; the error panel has
      `role="alert"` and Try again calls `loadProjects()`.
- [ ] Each project row has an `h3` containing a link to `/projects/{id}` with
      `ProjectSummary.name`, "{durationWeeks} weeks" ("1 week"), the document count text from
      `documentCount` ("No documents", "1 document", "{n} documents") and "Updated {date}" from
      `updatedAt`.
- [ ] Edit and Delete have accessible names "Edit {name}" and "Delete {name}"; tab order is name
      link, Edit, Delete per row.
- [ ] Create: `201` navigates to `/projects/{id}`, whose persistent hidden status region reads
      "Created {name}. Next, add its requirements." (from the store, not router state) and whose
      `h1` receives focus.
- [ ] The delete confirm message names the document count from `documentCount`, says uploaded
      files are removed and (for 1 or more documents) that documents still being processed stop
      (three variants); focus starts on Cancel; failures use `role="alert"`;
      `404` reloads and shows "{name} was already deleted."
- [ ] Layout: SCSS has the wide one-line grid, the medium two-line row and narrow cards with
      full-width Create project below 600 px.

**Project form**

- [ ] Duration uses a text input with `inputmode="numeric"`; non-digit input shows the shape
      message and sends no request; an empty box and 0 are sent and the API's message renders
      under "Duration (weeks)"; hints come from `ProjectRules`.
- [ ] `errors.name` and `errors.durationWeeks` render under their fields and in the summary
      "The project was not saved"; focus moves to the summary after a failed Save.
- [ ] Edit `404` shows the "no longer exists" text and Close; Cancel and Escape close without a
      prompt and return focus to the trigger.

**Project detail page**

- [ ] Loading, error, not found, no documents and populated render with the copy in §5.2; "Back
      to projects" is an `<a>` to `/projects`.
- [ ] The accepted-types hint and the file input's `accept` attribute are built from
      `ProjectRules.acceptedFileExtensions`; "Up to {size} per file" from `maxFileBytes`; no
      template or TypeScript file under `features/projects/` (outside specs) contains the
      literals `.txt`, `.md`, `.markdown`, `100`, `104857600` or `500`.
- [ ] Choose files is a `<button>` that opens the file picker with Enter or Space; the file input
      is not in the tab order; choosing several files creates one row each.
- [ ] Dropping files on the zone emits the same `filesSelected`; the drag-over state shows
      "Drop to upload"; files dropped elsewhere do not open in the browser.
- [ ] A file larger than `maxFileBytes` gets the too-large message in the `role="alert"` line
      under the drop zone, with no row and no request; a `413` (or `400` empty) shows the API's
      message there, also with no row (D7).
- [ ] Add text with an empty or spaces-only box shows "Paste the requirements text first." (no
      `role="alert"`), sends nothing, moves focus to the text area, and the text area is
      described by the error through `aria-describedby`;
      with text, it sends the text as typed, clears the box on `202` and adds a "Pasted text" row.
- [ ] Each stage (including `Queued`, shown before `Checking`, D8) renders its label text and
      icon from the stage table; colour is never the only
      difference between stages; `ready` shows "{chunkCount} chunks"; `failed` shows the API's
      `failure.message` verbatim (or the UI reason for UI-only failures).
- [ ] Uploading and extracting (with a non-null percentage) render a progress bar with value,
      min 0, max 100 and the accessible name "Upload progress for {fileName}" / "Extraction
      progress for {fileName}"; checking, chunking and extracting without a percentage render no
      bar.
- [ ] Only the moments listed in §5.2 are placed in the polite status region; no percentage is
      ever announced; messages within one second are joined.
- [ ] After `202` the store opens the document's event stream; each event updates the row; the
      stream is closed at `ready`, `failed`, delete or leaving the page.
- [ ] On page load, a stream is opened for every document in `Queued`, `Checking`,
      `Extracting` or `Chunking`.
- [ ] After a reload, an `Extracting` row shows the label only (no bar, no number) until a
      `progress` event with a non-null `percent` arrives; no row reads `fileName` through a
      `source` check.
- [ ] After the reconnect limit, the row shows "Live progress lost. The document may still be
      processing." and Refresh status; Refresh status reloads the document and reopens the stream.
- [ ] A network failure before `202` shows the connection-lost reason with Retry upload and
      Remove; Retry upload re-sends the same file or text.
- [ ] Cancel upload aborts the request and removes the row without a dialog; Remove removes a
      never-stored row without a request.
- [ ] Leaving the page while a row is uploading opens "Stop uploading?" with focus on Stay; a
      `beforeunload` handler is registered only while uploading; processing rows never block
      leaving.
- [ ] File names and pasted text are rendered with interpolation only (no `innerHTML`, no
      Markdown rendering).
- [ ] Focus never moves on a stage change; when Cancel upload disappears at `202`, a focused
      Cancel upload hands focus to that row's Delete.
- [ ] Order (2026-11-30): in the template the Documents section comes before the Add
      requirements section; the tab order is Back, Edit, document row actions, Choose files,
      Requirements text, Add text.
- [ ] Documents table at 600 px and up: a `<table>` with a visually hidden caption, headers
      "Name", "Size", "Stage" and a hidden "Actions"; the file name is `<th scope="row">`; Size is
      right-aligned with `--font-numeric`; the Stage cell holds the processing status with its
      detail or bar on a second line; row actions are the quiet compact variant. Below 600 px
      stacked cards render instead, and only one of the two is in the DOM.
- [ ] Layout: SCSS has the wide grid (documents `minmax(0, 1fr)`, Add requirements `20rem`,
      gap `--space-6`) from 1024 px, one column (documents, then Add requirements) below it, the
      header on one line (`h1`, weeks, Edit) on wide and medium, full-width Edit on narrow;
      long names use `overflow-wrap: anywhere`.
- [ ] The empty documents text reads "No documents yet. Use Add requirements to upload a file or
      paste text." and appears inside the Documents panel with no table.
- [ ] Both colour modes: only colour tokens are used; stage icons and labels keep their text in
      light and dark; the focus ring is visible on every surface in both.

**Delete document**

- [ ] The confirm title, message and the "Processing stops." line for queued and processing rows
      render as in §5.5; the busy label stays until `204` (no 409 case); focus starts on Cancel; `204` removes the row, closes its stream and moves focus as
      specified; `404` shows "{fileName} was already deleted."

**Across the feature**

- [ ] Every task (create, edit, delete a project; upload, paste, watch, retry, delete a document)
      can be done with the keyboard alone in the specified tab order.
- [ ] Every displayed value comes from a field of `ProjectSummary`, `ProjectDetail`,
      `RequirementsDocument`, `DocumentProgressEvent` or `ProjectRules`, except the browser's upload percentage and the
      selected file's size before upload.
- [ ] All copy matches §5.1 to §5.5 exactly.

**Fit-to-screen panels (2026-11-30)**

- [ ] The nav shows Resource pool, Skills, Projects; tab orders in §5.1 and §5.2 include it.
- [ ] Fit-to-screen styles apply only inside the shared fit media query (≥ 1024 px wide and
      ≥ 640 px tall); outside it the pages scroll and no panel body has `overflow-y: auto`.
- [ ] The projects list, the Documents panel and the Add requirements panel use `rm-fit-panel`;
      the headings ("Your projects" visually hidden, "Documents ({n})", "Add requirements") are
      outside the scroll body and name it through `labelledBy`.
- [ ] With 30 projects or 30 documents in fit mode, only the panel body scrolls; the page header,
      Edit, back link and panel headings stay in view. The documents `<thead>` is sticky, no
      element between it and the body sets `overflow`, and the body has
      `scroll-padding-top: var(--size-sticky-head-offset)`.
- [ ] A panel body has `tabindex="0"`, `role="region"` and `aria-labelledby` only while it
      overflows; with 0 or 1 items the panel has no fixed or minimum height.
- [ ] After files are added or text is pasted, the first new row is revealed in the Documents
      body; focus stays as specified.

## 7. Open questions

### Settled at Gate 1 (2026-11-30)

- **Contract names**: all DTOs, fields, endpoints and failure codes in this spec are the plan's
  §3 names. `GET project` returns the documents (oldest first); `GET /api/projects/rules`
  returns the limits; `GET .../documents/{documentId}` serves Refresh status; the SSE stream
  starts with a database snapshot; projects have `updatedAt`.
- **Decisions D1 to D8** are applied: D1 and D2 appear only as API values (hints, messages);
  D3 in §5.5; D4 in §5.2 "Paste"; D5 and D6 in §4 and §5.2; D7 in §4 and §5.2 "Adding
  documents"; D8 as the `Queued` stage.
- **UI choices approved with this spec**: size pre-check before sending (plan §7 Risks), several
  files at once, an empty duration box at the start, binary MB (plan §3.4), no "coming soon"
  text for PDF, Word or PowerPoint (they are accepted since Day 3b).

### Contract gaps answered by the architect (plan §2, §3.2, §3.3, §3.4, §3.7)

- **Too many chunks**: the stored message ends "Split the document into smaller documents." (§4).
- **Delete project**: processing of in-progress documents stops, everything is deleted, always
  `204` (§4, §5.4).
- **Percent after a reload**: not stored; an extracting row shows text only until the next event
  (§5.2 States and values).
- **Message locations**: `errors.<key>[0]` for `400`; `detail` (with `extensions.code`) for `404`
  and `413`; exact `Projects.NameTooLong` text in §4.
- **Pasted text**: every pasted document has `fileName` "Pasted text"; the UI shows `fileName`
  for every row.

### Open (contract gaps, for the solution-architect)

None.
