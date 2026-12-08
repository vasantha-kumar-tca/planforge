# Plan: Fix pre-existing layout audit failures

## 1. Goal

The layout audit (ADR 0036, `.claude/tools/preview-shots/audit-app.mjs`) fails on main at
2023f28. Some failures are real bugs: two pages scroll the whole document, and two links never
underline. The rest are false positives: C4 reads a two-line mobile row as one misaligned
line. This plan fixes the pages and makes C4 judge a multi-line row per line. C4 stays strict ([ADR 0050](../adr/0050-layout-audit-judges-a-multi-line-row-per-line.md)).

Acceptance criteria:

1. `/resource-pool` and `/skills` have exactly one `[data-scroll-root]` at every width, and the
   document does not scroll.
2. On `/resource-pool` at 390 px with many rows, only the scroll root scrolls and the page
   header stays put.
3. The listed rows are centred within 1 px. Each false positive has a written reason (§2.1),
   and the check is fixed.
4. "Back to projects" and the project-name link underline on hover and keyboard focus, not at
   rest.
5. Pass A and Pass B (`AUDIT_RUNNING=1`) both report PASS, with no new axe or C10 failures.
6. An empty pool or empty skills list still has one scroll root and no document scroll.

## 2. Design

No backend change. Two owners work in parallel on separate files:

- **devex-engineer** owns `.claude/tools/preview-shots/**` (C4).
- **developer** owns `src/web/**` (C1, C5).

### 2.1 C4 triage

Each verdict says what confirms it. **Browser** means the developer confirms it in the first
Pass A run and reports it in `Checks:`.

| # | Row (390 px) | Verdict | Reason | Confirmed by |
|---|---|---|---|---|
| 1 | `/projects` body rows | False positive | Below 600 px `.row` is a two-line grid: `.name` on line 1, `.facts` on line 2, and `.actions-cell` spans both lines and is centred. The centres sit about 12 to 24 px apart by design. | Code; browser shows the numbers |
| 2 | Header rows of every reflowing table | False positive | The `thead` is visually hidden (1×1 px, `clip-path: inset(50%)`). `visible()` ignores `clip-path`, so it measures a box nobody sees. On `/projects`, `th.facts` even turns `display: block`. | Browser |
| 3 | `/projects/:id/documents` rows | False positive | Below 600 px `rmDocumentRow` is a grid with areas `'name actions' 'stage size'` and `align-items: center`, so each line is centred on its own track. A name that wraps makes line 1 taller, which is still correct per line. | Browser |
| 4 | Blueprint rows (`/blueprint`, and `/projects/:id` if it redirects there) | False positive | A two-line grid. `.reviewed-cell` spans both lines; `.layer` and `.link` sit on separate lines; `.chip` spans both and is centred. `.technology` is `display: contents`, so today C4 never measures the link or chip at all: a coverage gap that ADR 0050 closes. | Code |
| 5 | Plan tree rows | False positive | Below 1024 px `.row` is a two-line grid: name and hours on line 1, people and status on line 2, `align-items: center`. | Code |
| 5a | Plan tree level-3 rows | **Possible real issue** | `.row[data-level='3'] > *` sets `height: var(--size-row-height-compact)` at (0,2,0), which beats the media query's `height: auto`. Level-3 cells keep a fixed height with top-aligned text, which may sit about 4 px off-centre where a box check cannot see it. | Browser: compare text baselines on a level-3 and a level-2 row |

`/projects/:id` may land on the Blueprint, plan or documents tab (`projectDefaultTabGuard`);
rows 3 to 5 cover all three.

### 2.2 C4 rule change (devex-engineer)

This is ADR 0050, stated precisely:

1. **Hidden rows.** Skip a row if the row or any ancestor is visually hidden. Visually hidden
   means a border box of at most 1×1 px with `overflow: hidden` or a `clip-path` other than
   `none`.
2. **Cells.**
   - A cell is a visible direct child of the row.
   - A `display: contents` child is replaced by its own children, recursively.
   - A child of at most 1×1 px is not a cell.
3. **One-line rows** are judged as today: all cell centres within 1 px of each other.
4. **Multi-line rows.** A row is multi-line when its computed `display` is `grid` or
   `inline-grid` and `grid-template-rows` resolves to 2 or more tracks.
   - **Bands.** Track bands start at the content-box top and follow the track sizes and
     `row-gap`. They are shifted by the `align-content` free space:
     - `normal`, `start` or `stretch`: no shift.
     - `center`: half the free space.
     - `end`: all of it.
     - Any other value: judge the row as one-line.
   - **A cell's band** is the run of tracks it overlaps by more than 1 px.
   - **Failure.** A cell fails when its vertical centre is more than 1 px from its band's
     centre, or when it overlaps no track.
5. **Split.**
   - `audit-app.mjs` only reads numbers: the cell rects, the row's content box, the track
     sizes, `row-gap` and `align-content`.
   - `audit-checks.mjs` holds the pure judgement, `checkRowCentres(snapshot)`, and keeps its
     name and its failure message format (it adds the line number).

The 1 px tolerance and every width stay; a cell 2 px off its line still fails.

### 2.3 C1: move both pages onto `rm-view` (developer)

Reuse `shared/ui/view-layout/` (`rm-view`, ADR 0035). The projects page is the reference:
`rmViewHeader`, then `rm-summary-line rmViewSummary`, then `rmViewError`, then content. The
host is `display: block; height: 100%`.

- **Resource pool page** (`resource-pool-page.component.*`):
  - **Header:** h1 "Resource pool"; "Add team member" when the pool has loaded.
  - **Summary:** `rm-summary-line` with the existing count.
  - **Content:**
    - The two intro paragraphs.
    - Then `rm-fit-panel` with h2 "Team members" and the loading, error, empty or list state.
  - **Kept:** the `role="status"` region, form dialog and confirm dialog, outside `rm-view`.
  - **Removed:** the host padding and the `bp.fit-to-screen` block.
  - **`reveal(row)`:** becomes `row.scrollIntoView({ block: 'nearest' })`, the same as in
    `document-list`.
- **Skills page** (`skills-page.component.*`):
  - **Header:** h1 "Skills".
  - **Summary:**
    - The intro.
    - The actions "Suggest aliases" and "Create alias group", shown once loaded. Below 600 px
      they stack full-width, Suggest first.
    - The suggesting `rm-loading-state`.

    These stay visible while the lists scroll.
  - **Content:** loading, or error, or `.regions` (`rm-alias-suggestions` and
    `rm-skills-panel`; two columns from 1024 px, with a max width as today).
  - **Removed:** the fit-to-screen block.
- **`rm-fit-panel`:** becomes a plain panel.
  - Keep the header and body slots; drop `labelledBy`.
  - Change `overflow: hidden` to `overflow: clip`, so the rounded corners still clip and the
    sticky table head sticks to the view's scroll root.
  - Remove `isOverflowing`, the ResizeObserver, the region role and tabindex, `reveal()`,
    `stickyHead` and the fit-mode block.
  - `skills-panel` (`reveal`) and `alias-suggestions` switch to `scrollIntoView`.
  - Renaming or removing it is a follow-up (§8).
- **`team-member-list`:** drop the fit-mode sticky `thead` override; `data-table.head-cell` is
  already sticky.
- **Styles:** delete what becomes unused:
  - the `fit-to-screen` mixin and `$breakpoint-fit-height` in `_breakpoints.scss`;
  - the two tokens in `styles.scss`;
  - the fit-mode parts of `_fit-panel.scss` (keep `header`/`body` mixins only if still used).

  Update the comments in `styles.scss` and `app-shell.scss` that name pages not yet on
  `rm-view`.

**Why `/resource-pool` scrolls the document at 390 px (confirm in the browser):** visually
hidden, absolutely positioned elements have no positioned ancestor outside `rm-view`, so their
static position below the fold stretches the document. Inside `rm-view`, `.content` is
`position: relative` for this reason. If the cause differs, fix that cause; never add
`overflow: hidden` on the page.

### 2.4 C5: one source for link style (developer)

The source is the global `a` rule in `styles.scss`: no underline at rest; underline on
`:hover` and `:focus-visible`, plus `data-table.row-link` (default `$underline: true`). Two
components override it:

- `project-header.component.scss`, `.back`: delete `text-decoration: none` and the
  commented-out line, so the global rule applies (emulated encapsulation made the override
  win at specificity (0,2,0)). Keep the colour change on hover.
- `project-table.component.scss`, `.link`: use `@include data-table.row-link;` (drop
  `$underline: false`).

There is no new token. The plan-tree and node-dialog link buttons keep their no-underline
rule (user decision 2026-12-03). They are `<button>`s, and C5 checks only `a[href]`.

## 3. Contracts

No DTO, endpoint or Angular model changes. The screens show the same fields as today (pool
count, members and skills from the existing stores).

## 4. Flow

1. A user opens `/resource-pool`. `rm-view` renders the header, then the summary count, then
   the content.
2. Only `.content[data-scroll-root]` scrolls. The header and summary stay put.
3. The user saves a member; the page scrolls the new row into view (`nearest`). The sticky
   head stays above it thanks to the scroll root's `scroll-padding-top`.
4. Failure: the list fails to load. The error state renders in the content slot, with one
   scroll root and no document scroll.

## 5. UX

The content and copy do not change; only the frame does.

**Resource pool, 390 px:**

```
+--------------------------------------+
| Resource pool       [Add team member]|  rmViewHeader (fixed)
| 9 team members                       |  rmViewSummary (fixed)
|--------------------------------------|
| intro paragraph 1                    |  ^ scroll root
| intro paragraph 2                    |  |
| +-Team members-------------------+   |  |
| | card / row ...                 |   |  |
| +--------------------------------+   |  v
+--------------------------------------+
```

**Skills, 1280 px:**

```
+-------------------------------------------------------------+
| Skills                                                      |  header
| intro ...       [Suggest aliases] [Create alias group]      |  summary
|-------------------------------------------------------------|
| +-Alias suggestions--------+ +-Skills--------------------+  |  scroll root
| | ...                      | | sticky head / rows ...    |  |  (both columns
| +--------------------------+ +---------------------------+  |   scroll together)
+-------------------------------------------------------------+
```

- **States:** empty, loading and error render inside the panel in the content slot, as today.
  Every state has one scroll root (AC 6).
- **Keyboard order:** h1, header action, summary actions, then the content in reading order.
  Focus is never hidden under the sticky head (WCAG 2.4.11).
- **Trade-off (decided):** the two Skills columns scroll together in one root, as ADR 0035
  requires. This removes a nested scroll region, which also helps keyboard and zoom users.
- **Links:** underline on hover and `:focus-visible`, not at rest; the underline and focus
  ring mean colour is not the only signal.
- **Tokens:** none new. Two retired, and the fit breakpoint retired
  ([design system change log](../ux/design-system.md#change-log)).

## 6. Tests

**developer (load `write-frontend-tests`), Vitest/DOM:**

- `resource-pool-page.component.spec.ts`:
  - Exactly one `[data-scroll-root]` in the populated, empty, loading and error states.
  - The h1 sits inside `[rmViewHeader]`.
  - No element has the old panel region role or tabindex.
  - Saving a member calls `scrollIntoView` on the row.
- `skills-page.component.spec.ts`:
  - The same one-root checks for the populated, empty, loading and error states.
  - The actions sit in the summary.
- `skills-panel` and `alias-suggestions` specs: `reveal` paths use `scrollIntoView`.
- `fit-panel` spec: remove the overflow and `reveal` cases; it renders the slots.
- `project-header` and `project-table` specs: the link markup is unchanged (`routerLink`,
  hidden label). jsdom cannot compute the hover style; the audit's C5 covers it.

**devex-engineer, `node --test` in a new `audit-row-centres.test.mjs`** (pattern:
`audit-rows.test.mjs`):

- A visually hidden row is skipped.
- `display: contents` cells are flattened; a 1×1 child is ignored.
- A one-line row within 1 px passes; one at 2 px fails, as today.
- A two-line grid with each line centred passes.
- A cell 2 px off its line fails, and the message names the line.
- A cell spanning two tracks passes when centred and fails at 2 px off.
- `align-content: center` and `end` shift the bands correctly.
- An unknown `align-content` value is judged as one-line.
- A cell overlapping no track fails.

**Final check (developer, after both briefs merge):**

- `node audit-app.mjs` and `AUDIT_RUNNING=1 node audit-app.mjs` both print PASS.
- There are no new axe or C10 failures.
- Report triage rows 2, 3 and 5a with what the browser showed.

## 7. Work breakdown

The two briefs run in parallel and share no file.

1. [devex-engineer · build-hook] C4 per ADR 0050:
   - `audit-app.mjs` collects the row grid numbers and the flattened cells, and skips hidden
     rows.
   - `audit-checks.mjs` holds the pure judgement.
   - New `audit-row-centres.test.mjs`.
   - Run `node --test` in `.claude/tools/preview-shots/`.
2. [developer · add-angular-feature] Resource pool and Skills pages on `rm-view` (§2.3), with
   specs.
3. [developer · build-ui-component] `rm-fit-panel` simplified; `skills-panel`,
   `alias-suggestions` and `team-member-list` updated; unused fit styles and tokens removed;
   specs.
4. [developer · build-ui-component] C5 link fixes in `project-header` and `project-table`
   (§2.4).
5. [developer · write-frontend-tests] Lint, `test:ci` and build, then both audit passes once
   step 1 has landed. If plan tree row 5a is confirmed, scope the level-3 height rule to
   `min-width: 1024px` and re-run.

## 8. Risks and open questions

- **Decided at gate 1 (2026-12-08):** ADR 0050 is accepted; the fit-to-screen panel mode is
  retired; the two Skills columns scroll together in one scroll root (§5).
- **Follow-up:** rename or remove `rm-fit-panel`, now a plain panel. Left out to keep this
  fix small.
- **Browser confirmation needed:** triage rows 2, 3 and 5a; the `/projects/:id` redirect tab
  in the fixture; the cause of the `/resource-pool` document scroll.
- **Risk:** a sticky `thead` inside an `overflow: hidden` ancestor (for example a
  `.table-frame`) stops sticking. The developer checks the team and skills tables at 1280 px.

## 9. ADRs written

- [docs/adr/0050-layout-audit-judges-a-multi-line-row-per-line.md](../adr/0050-layout-audit-judges-a-multi-line-row-per-line.md)
  (Accepted 2026-12-08, extends 0036)
