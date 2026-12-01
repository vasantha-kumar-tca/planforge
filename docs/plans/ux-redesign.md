# Plan: Rebuild the whole UI in the approved redesign (direction D, Meridian Violet)

## 1. Goal

A delivery lead gets readable, interactive screens from phone to ultrawide: a sidebar shell, one
scroll area per view, tables with a details panel, and route tabs for a project's Documents,
Blueprint and Plan. Spec: [redesign.md](../ux/redesign.md) (incl. §9.1), tokens:
[design-system.md](../ux/design-system.md) "Proposed for redesign (approved direction D)",
preview: [redesign-d-meridian-violet.html](../ux/visual-directions/redesign-d-meridian-violet.html).
UI only: no backend change. B7 (Projects "Next step") and B10 (plan version) are out, with room
left for them (§2.6).

Acceptance rules and where they are met (step numbers from §6, checks from §5):

| Rule | Built in | Tested by |
|---|---|---|
| A1 one scroll area per view, `data-scroll-root` | 3, 4 | `view.spec`, audit C1, C2 |
| A2 sticky surfaces fully opaque | 3 | audit C3 |
| A3 one centre line per row | 3, 4 | audit C4 |
| A4 links: no underline at rest, underline on hover/focus | 3 | audit C5 |
| A5 Edit/Delete are pencil/trash icon buttons with names | 4, 7-18 | component specs, audit C6 |
| A6 no accordion stacks | all | specs (no `<details>`), audit C7 |
| A7 at most 4 text sizes | 3 | audit C8 |
| A8 WCAG 2.2 AA | all | lint, contrast table, keyboard pass, ux-review |
| A9 "Reviewed" header not truncated at 1280 px | 11 | audit C9 |
| A10 approve-confirm when items are open (B18) | 10, 11 | store and component specs |

## 2. Design

Only `src/web` changes. Domain, Application, Infrastructure, Api and Agents: no change.

### 2.1 Tokens and global styles (`src/web/src/styles*`)

- `styles.scss`: D colour values plus the new tokens from design-system.md (`--color-divider`,
  `--color-link`, `--color-row-selected`, `--color-tab-selected`, `--color-status-gap-surface`,
  `--color-tooltip`, `--color-on-tooltip`, `--color-sidebar*`), radius 10/14, pill buttons,
  40 px controls, 56 px rows, `--space-icon-gap: 8px`.
- Type scale: four sizes, 13/15/18/22, weights 400 and 600. Below 600 px, `h1` uses 18 and
  inputs 16 (iOS zoom), so each viewport still shows at most four sizes. The old `--font-size-xs`
  and `--font-weight-medium` stay as aliases until step 20 so unrelated files do not churn.
- `html, body { overflow: hidden }`; links: `text-decoration: none`, underline on `:hover` and
  `:focus-visible`.
- `_breakpoints.scss`: add `$breakpoint-wide-panel: 1200px`, `$breakpoint-source: 1440px`,
  `$breakpoint-ultrawide: 1920px`; mirror them as constants in `shared/ui/media-query.ts`.
- New partial `_data-table.scss`: `border-collapse: separate`; sticky opaque `th` with
  `box-shadow: inset 0 -1px 0 var(--color-divider)`; 56 px rows, `vertical-align: middle`; below
  600 px rows become grids, so cells carry explicit `role="row"`/`role="cell"` to keep table
  semantics. Clickable rows use the *stretched link* pattern: the name is the one real link or
  button, its `::after` covers the row; icon buttons sit above it.
- Font: the preview uses Source Sans 3, which is not installed. Default: Inter only (already
  shipped), Source Serif 4 removed in step 20. See §7 Q2.

### 2.2 Shared UI (`shared/ui`, presentational only)

| Type | Responsibility |
|---|---|
| `ViewLayout` (`rm-view`) | Grid of header, tabs, summary, error, content, panel, action-bar slots; renders the only `[data-scroll-root]` (L1-L3). Replaces `FitPanel`. |
| `Icon` (`rm-icon`) | One inline 16 px SVG set keyed by name (pencil, trash, more, chevron, check, gap, menu, close). No package. |
| `IconButton` (`button[rmIconButton]`, ADR 0018) | 32 px; required `label` sets `aria-label` and a tooltip shown on hover and focus, dismissed with Escape (WCAG 1.4.13). |
| `OverflowMenu` (`rm-overflow-menu`) | `role="menu"`, arrow keys, Escape and Tab close, focus returns to the trigger. |
| `DetailsPanel` (`rm-details-panel`) | Column from 1200 px; below it a modal `<dialog>` sheet (right 600-1199, bottom <600) chosen with `matchesMedia`. Fixed head and footer, scrolling body (the one allowed second scroll area). |
| `RouteTabs` (`rm-route-tabs`) | Segmented pill tabs of `routerLink`s with `aria-current="page"`. |
| `ActionBar`, `SummaryLine`, `StatusChip`, `SkeletonRows` | Fixed bottom bar; one-line summary; status pill (replaces `potential-gap-badge`, coral gap); loading rows. |

`ConfirmDialog`, `EmptyState`, `ErrorState`, form fields and `Button` are restyled, not
re-written; their inputs do not change.

### 2.3 Shell (`core/layout`)

`AppShellComponent` becomes a two-column grid: `SidebarNavComponent` (Projects, Resource pool,
Skills; full from 1024 px, icon rail 600-1023, drawer `<dialog>` below 600) and `<main>`, which
hosts the routed `rm-view`. Skip link and `main#main-content` stay. Collapse state is a local
signal. The root redirect stays `resource-pool` unless the user decides otherwise (§7 Q5).

### 2.4 Routes (ADR 0035)

```
/projects                               ProjectsPage
/projects/:projectId                    ProjectFramePage   canDeactivate: leaveUploadsGuard
  ''          canActivate projectDefaultTabGuard -> RedirectCommand(tab, { replaceUrl: true })
  documents   DocumentsTabPage   data.tab
  blueprint   BlueprintTabPage   data.tab
  plan        PlanTabPage        data.tab
/resource-pool, /skills                 unchanged routes, new pages
```

`defaultTabFor(status)` is a pure function: `AwaitingBlueprintReview` → blueprint, `PlanReady` →
plan, else (none, 404, error) → documents. The frame sets the title "{tab} · {project} ·
ReqMapper" in an effect.

### 2.5 Stores

| Store | Change |
|---|---|
| `ProjectDetailStore`, `DocumentRowsStore`, `DocumentLiveProgressStore`, `DocumentIntakeStore`, `UploadLeaveGuard`, focus helper | Move from `ProjectDetailPage` to `ProjectFramePage` providers. No API change. |
| `PlanningRunStore`, `BlueprintReviewStore`, `PlanStore` | Move from `PlanningSectionComponent` to the frame. Its effects (latest run, `blueprintKey`, `planKey`, watched run) move to the frame unchanged; `PlanningSection` is retired. |
| `BlueprintReviewStore` | Adds session-only `reviewedLayers`, `toggleReviewed(layer)`, `reviewedCount`, and `openItems` computed `{ gaps, unreviewed, swaps }` (gaps count only rows not swapped). Marks reset on `load`. `approve()` unchanged. |
| `ProjectsStore`, `ResourcePoolStore`, `SkillAliasStore` | No change. |

Row selection and panel open state are page-local signals (B11: the Blueprint tab opens the first
gap row by default).

### 2.6 Features

- **Projects:** `ProjectTableComponent` (name link, documents, weeks, updated; pencil and trash
  icon buttons) and create/edit in `DetailsPanel`. Empty Next-step column is not rendered; B7
  adds one column cell later.
- **Project frame and Blueprint:** header, `RouteTabs`, `BlueprintSummaryComponent` (summary
  line), `BlueprintTableComponent` (inputs `choices`, `reviewed`, `selectedLayer`; outputs
  `select`, `toggleReviewed`, `swap`; Source column from 1440, Why from 1920, table max 92 rem,
  Technology 22 rem; Reviewed column sized to its content), `ChoiceDetailsComponent` (rationale,
  evidence quotes, swap), `ReviewActionBarComponent` (inputs `reviewedCount`, `total`,
  `swapCount`, `busy`; output `approve`). Approve with `openItems` non-zero opens `ConfirmDialog`
  "Approve with open items?", "Keep reviewing" (default focus), "Approve anyway". After a
  successful approve the frame navigates to `plan`. The existing swap dialog is reused.
- **Documents:** document table with live status chips, upload and paste in a `DetailsPanel`
  (existing `FileDropZone` and intake store), start-planning action in the action bar.
- **Plan:** summary line (B10 adds "v{number}" later; `PlanVersion.number` already exists),
  task table (Status: `NoQualifiedMember` → "Skill gap" chip, `InsufficientCapacity` →
  "Unassigned"), task panel with existing fields only, pencil opens the existing inline estimate
  editor, utilisation table. While the run is in a post-approval stage the tab shows live progress.
  Not built (no API): Export deck, Re-plan, Reassign, over-capacity highlight.
- **Resource pool:** table of name, skills count, weekly hours (the spec's role column has no
  field and is left out); panel with skill chips and edit form; Add member in the action bar.
- **Skills:** skills table with a "Suggestions (n)" filter; suggestion rows show Confirm, pencil,
  More → Reject; "Suggest aliases" and "Create alias group" stay as header buttons. The
  suggestion cards are retired.

Patterns: *Frame page* owning per-project stores (ADR 0035), *stretched link* for rows,
*Composite layout* via content-projection slots in `rm-view`.

## 3. Contracts

No endpoint or DTO changes. Angular models are unchanged. New internal type:
`type ProjectTab = 'documents' | 'blueprint' | 'plan'`, and `interface OpenItems { gaps: number;
unreviewed: number; swaps: number }`.

## 4. Flow

Main: user opens `/projects/42` → guard calls `GET planning-runs/latest` → `AwaitingBlueprintReview`
→ replace URL with `/projects/42/blueprint` → frame loads project, run and blueprint → table
shows first gap selected → user marks rows, swaps one, presses Approve → `openItems` non-zero →
confirm → "Approve anyway" → `approve()` → navigate to `plan` → progress until `PlanReady` → plan
loads.

Failure: the latest-run call fails → guard redirects to `documents`; the frame's own load shows
the error in the error slot; approve fails → error stays in the action bar, focus on the message,
draft kept.

## 5. Tests

Vitest (test-engineer, `write-frontend-tests`):

- `view.spec`: exactly one `[data-scroll-root]`; slots render; no `<details>`.
- `IconButton`, `OverflowMenu`, `DetailsPanel`, `RouteTabs`: names, tooltip on focus and Escape,
  keyboard, sheet vs column by mocked `matchesMedia`, focus return.
- `projects.routes.spec`: child routes, guard on frame, `defaultTabFor` table, `replaceUrl`,
  error → documents.
- Frame: stores survive tab switch, title per tab, `canLeave` only on leaving the project.
- `BlueprintReviewStore`: toggle, reset on load, `openItems` with swapped gap rows.
- Blueprint tab: B11 default selection, confirm shown only with open items, default focus on
  "Keep reviewing", navigation to plan after approve.
- Each feature: pencil/trash names, row link, empty/loading/error states.

Browser layout audit (ADR 0036; 390/1280/1920/2560, light and dark, all routes):
C1 one scroll root, document does not scroll; C2 Blueprint table scrolls at 2560×1440 with 30
rows; C3 sticky backgrounds alpha 1, no backdrop-filter; C4 row children centred ±1 px; C5 link
decoration at rest and on hover/focus; C6 icon buttons named with tooltip; C7 no
`details`/`summary`; C8 at most 4 computed font sizes, weights 400/600 only; C9 Reviewed and
Technology headers not truncated from 1280 px; C10 no horizontal overflow at 320 and 390 px; C11
no `role="alert"` error states.

WCAG 2.2 AA: Angular template a11y lint, contrast table of the D tokens, keyboard checklist at
sprint review, ux-review. axe-core is not added (MPL-2.0, §7 Q4).

## 6. Work breakdown

0. [user · scrum-master] Merge `main` (planning UI and endpoints) into `feat/ux-redesign`; needed
   before step 9.
1. [ux-designer · create-wireframe] Addendum in redesign.md: Blueprint tab during a running plan,
   Skills header actions, icon set source and licence. Parallel with 2-3.
2. [devex-engineer · author-agent-workflow] `audit-app.mjs`, check module with `node --test`,
   fixtures, permission rule (ADR 0036). Parallel with 3-5.
3. [frontend-dev · build-ui-component] Tokens, type scale, breakpoints, `_data-table.scss`.
4. [frontend-dev · build-ui-component] Shared UI of §2.2.
5. [frontend-dev · add-angular-feature] Shell, sidebar, rail, drawer.
6. [test-engineer · write-frontend-tests] Specs for 3-5; audit run.
7. [frontend-dev · add-angular-feature] Projects.
8. [test-engineer · write-frontend-tests] Projects specs; audit.
9. [frontend-dev · add-angular-feature] Frame page, child routes, guard, store and effect move.
10. [frontend-dev · add-signal-store] Review marks and `openItems`.
11. [frontend-dev · add-angular-feature] Blueprint tab and approve confirm.
12. [test-engineer · write-frontend-tests] Specs for 9-11; audit.
13. [frontend-dev · add-angular-feature] Documents tab.
14. [frontend-dev · add-angular-feature] Plan tab.
15. [test-engineer · write-frontend-tests] Specs for 13-14; audit.
16. [frontend-dev · add-angular-feature] Resource pool.
17. [test-engineer · write-frontend-tests] Specs; audit.
18. [frontend-dev · add-angular-feature] Skills.
19. [test-engineer · write-frontend-tests] Specs; audit.
20. [frontend-dev · build-ui-component] Cleanup: `FitPanel`, `_fit-panel.scss`, alias tokens,
    project-list, planning-section, blueprint-choice, alias-suggestion cards,
    potential-gap-badge, origin-tag, the unused font package.
21. [ux-designer · define-design-system] Mark D tokens current in design-system.md.
22. [docs-sync · update-codebase-tour, update-adr-index] Tour entries for `rm-view`, the frame
    page and the audit; ADR index.

## 7. Risks and open questions

Risks:

- **Merge conflicts with `main`:** `styles.scss`, `_breakpoints.scss`, app-shell, `app.routes.ts`,
  `projects.routes.ts`, project-detail page, planning-section and planning components, `shared/ui`,
  `package.json`/lock (only if fonts change), design-system.md. Mitigation: merge `main` before
  each slice; keep old shared APIs until step 20; no reformatting of untouched files; tell the
  developers on `main` which files are moving.
- **Table semantics** lost when rows become grids below 600 px: explicit ARIA roles, spec-tested.
- **Fixture drift** in the audit: it fails on error states; fixtures change with models.
- **Default-tab redirect** adds one request per project open; acceptable, errors fall back.

Open questions for the user:

- Q1: Approve merging `main` into this branch (step 0).
- Q2: Font. Default Inter only; or add `@fontsource/source-sans-3` (OFL-1.1) to match the
  preview, which needs evaluate-dependency and an ADR amending 0028.
- Q3: B10 can ship at no backend cost because `PlanVersion.number` exists; keep it out?
- Q4: axe-core (MPL-2.0) for automated WCAG checks: approve or keep it out?
- Q5: Root `/` redirect: Resource pool (today) or Projects?
- Q6: Export deck, Re-plan, Reassign and over-capacity need APIs; confirm they stay out.

## 8. ADRs written

- [0035 Project sections as child routes with one scroll root](../adr/0035-project-sections-as-child-routes-with-one-scroll-root.md) (Proposed)
- [0036 Layout audit of built screens in a real browser](../adr/0036-layout-audit-of-built-screens-in-a-real-browser.md) (Proposed)
