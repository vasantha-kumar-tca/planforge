# UX spec: Skills page

- **Status**: Draft, for Gate 1 (2026-11-30)
- **Plan**: backlog item "Skills page and fit-to-screen panels" (frontend only). No API or
  contract change: every value comes from the Day 2 contract in
  [the skill-aliases plan's §3](../plans/skill-aliases.md#3-contracts) (`PoolSkill`,
  `PoolSkillsResponse`, `SkillAliasGroup`, `SkillAliasGroupRequest`,
  `SkillAliasSuggestionsResponse`, ProblemDetails with `extensions.code`).
- **Module**: Resource Pool Manager ([blueprint, core module 1](../product/blueprint.md#core-modules),
  FR-2, FR-3)
- **Design system**: [design-system.md](design-system.md), new pattern
  [*Fit-to-screen panel*](design-system.md#fit-to-screen-panel)

**What this spec owns and what it reuses.** The *Skills and aliases* section designed on Day 2
([resource-pool.md §8](resource-pool.md#8-skills-panel-and-alias-suggestions-day-2)) moves off
the Resource pool page to its own page at `/skills`. This file is the source of truth for the
page: route, nav, layout, heading levels, panel behaviour, focus targets, tab order and the new
or changed copy. Resource-pool §8 stays the source of truth for everything the move does not
change: the suggestion flow, the alias group form (§8.5.3), the delete confirm (§8.5.4), the
error and recovery table (§8.4), the status messages and the settled decisions U2 to U5 and S1
to S7. Where the two disagree, this file wins.

**Retired 2026-12-08** ([layout audit fixes](../plans/layout-audit-fixes.md), ADR 0035): the
fit-to-screen behaviour below is gone. `/skills` renders `rm-view`; its content area is the one
scroll root and the two columns scroll together (user decision). `rm-fit-panel` is a plain
panel: no `labelledBy`, no internal scroll, no focusable region, no `reveal()`, no fit media
query, no `--size-fit-content-min` or `--size-sticky-head-offset`. `revealRow` stays and calls
`scrollIntoView({ block: 'nearest' })`; `rm-view` content keeps `scroll-padding-top`. Items marked
"Retired" below are history; the checklist at the end of §6 is current.

**Fixed by the user (2026-11-30)**:

- Skills and aliases get their own top-level nav item. The nav is **Resource pool · Skills ·
  Projects**; the route is `/skills`.
- Sections are **fit-to-screen panels**: each panel is sized to the viewport, a long list
  scrolls inside its panel, and the panel's header, count and actions stay in view.

## 1. Users and jobs

- **User role**: the delivery manager (backlog item; settled in resource-pool.md Q1). In demos,
  the delivery manager or a delivery lead presents.
- **Jobs to be done** (the Day 2 jobs, resource-pool.md §8.1, plus this item's):
  - "When I want to tidy the team's skill names, I want to open one page that holds the skill
    counts and alias groups, so I do not scroll past the team list to reach them."
  - "When I confirm a suggestion, I want the suggestion and the changed count both in view, so
    the demo shows the effect at once."
  - "When the pool has many skills, I want the list to scroll inside its panel, so the page
    actions stay where I can reach them."

## 2. Journey

```mermaid
flowchart TD
    Nav["Entry: nav link 'Skills' or a bookmark of /skills"] --> Load["Skills: loading (GET skills + GET skill-alias-groups)"]
    Old["Entry: old bookmark /resource-pool#skills-aliases-heading"] -- "redirect, replaces the history entry" --> Load
    Load -- "both loaded" --> Page["Skills: suggestions panel + skills panel"]
    Load -- "a request failed" --> Err["Error state: 'Could not load skills and aliases'"]
    Err -- "Try again" --> Load
    Page -- "Suggest aliases / Confirm / Edit / Reject / Create / Delete" --> Flow["Day 2 flow, resource-pool.md §8.2"]
    Flow --> Page
    Page -- "nav 'Resource pool'" --> Pool["Resource pool (team members only)"]
    Pool -- "nav 'Skills'" --> Load
```

No workflow checkpoint is passed. "Suggest aliases" is one on-demand agent call inside one HTTP
request (resource-pool.md §8.2): it shows progress while open, and leaving the page cancels it;
it cannot be resumed (the plan does not support that). The user can suggest again later.

**Fresh counts on every visit.** The page's stores are provided by its route, so they are
created when `/skills` opens and dropped when the user leaves. Each visit loads
`GET /api/resource-pool/skills` and `GET /api/resource-pool/skill-alias-groups`, so a team
member added on the Resource pool page shows in the counts the next time Skills opens. The Day 2
rule "after a team member change, reload skills" (S4) is no longer needed and is removed from
the Resource pool page: there is no skills panel there to update.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Skills | `/skills` (lazy, `SKILLS_ROUTES` exported from `features/resource-pool/resource-pool.routes.ts`, loaded by a new `skills` entry in `app.routes.ts`) | `features/resource-pool/pages/skills-page/` | review alias suggestions, see pool skill counts, create, edit and delete alias groups |
| Resource pool | `/resource-pool` (unchanged) | `features/resource-pool/pages/resource-pool-page/` | team members only ([resource-pool.md §5.1](resource-pool.md#51-resource-pool-resource-pool-pagesresource-pool-page)) |

**Feature folder decision: a route within `resource-pool`, not a new feature folder.** Skills
uses the same API service (`resource-pool-api.service.ts`, endpoints under
`/api/resource-pool/`), the same models, `SkillAliasStore`, `ResourcePoolStatusStore` and the
alias components already in `features/resource-pool/`, and it is the same blueprint module. A
new `features/skills/` folder would have to move all of these, or import across features,
which `.claude/rules/angular.md` forbids. The URL is still the top-level `/skills` the user
chose: `app.routes.ts` lazy-loads `SKILLS_ROUTES` under the path `skills`, next to
`RESOURCE_POOL_ROUTES` under `resource-pool`.

- `SKILLS_ROUTES`: one route, `path: ''`, `title: 'Skills · ReqMapper'`,
  `providers: [ResourcePoolStatusStore, SkillAliasStore]`, component `SkillsPageComponent`.
- `RESOURCE_POOL_ROUTES` drops `SkillAliasStore` from its providers; `ResourcePoolStore` no
  longer injects `SkillAliasStore` (it called `reloadSkills()` after each member change).
- The `skills-aliases-section` component is folded into `skills-page` (it already behaves like a
  page: it injects the store, owns the dialogs and moves focus). Its folder is removed.

**Nav**: the app shell's links become Resource pool (`/resource-pool`), Skills (`/skills`),
Projects (`/projects`), in that order. Skills is current (`aria-current="page"`) on `/skills`
only. `''` keeps redirecting to `/resource-pool`.

**Old links** (AC 6):

| Old address | What happens |
|---|---|
| `/resource-pool` | unchanged: the Resource pool page, team members only |
| `/resource-pool#skills-aliases-heading` (the only fragment a bookmark of the old section could hold; the app has no anchor scrolling, so it never scrolled there, but a copied link may carry it) | redirect to `/skills`, replacing the history entry, so Back does not bounce. A route-level check on the Resource pool route (for example a `canActivate` that returns a `UrlTree`) reads the fragment; the page component holds no redirect logic |
| `/resource-pool` with any other fragment | the Resource pool page; the fragment is ignored |
| `/skills/anything` | not a route; the app's existing behaviour for unknown routes applies (no new handling) |

The alias group form and the delete confirm stay **dialogs on this page, not routes**, for the
Day 2 reasons (resource-pool.md §8.3).

## 4. Errors and recovery

Every case in [resource-pool.md §8.4](resource-pool.md#84-errors-and-recovery) applies
unchanged, with the same copy. Two changes that come from the move:

| Situation (API status / case) | What the user sees | What they can do |
|---|---|---|
| `GET skills` or `GET skill-alias-groups` fails (network, 5xx) | Page-level error state (a panel under the page header): "Could not load skills and aliases" + "The ReqMapper API did not respond. Check that it is running, then try again." The member list is no longer on this page, so the Day 2 note "the member list still works" is dropped | **Try again** reloads both; focus moves to the `h1` "Skills" when it settles |
| Reload after a change fails | The change was saved (its toast runs its normal time); the page shows the same error state in place of both panels | **Try again**; focus moves to the `h1` |

## 5. Screens

### 5.1 Skills (`/skills`, `pages/skills-page/`)

**Wide (≥ 1024 px) and at least 640 px tall: fit-to-screen mode**, populated, with a long skills
list (30 rows)

```
+------------------------------------------------------------------------------------------+
| [Skip to main content]                                                                    |
| ReqMapper (serif)     Resource pool  [Skills]  Projects                       56 px bar   |
+------------------------------------------------------------------------------------------+
| h1 Skills (serif)                                  [Suggest aliases] [Create alias group] |
| Skills that mean the same thing count as one once you confirm them as an alias group.     |
| Planning uses confirmed groups only.                                                      |
| (toast over the sheet top: "Confirmed the alias group .NET. Skill counts are updated.")   |
|                                                                                           |
| .-------------------------------------------.  .---------------------------------------. |
| | h2 Alias suggestions to review            |  | h2 Skills in the pool                 | |  <- panel headers:
| | 1 suggestion                              |  | Holders count every team member with  | |     never scroll
| |-------------------------------------------|  | the skill, at any proficiency. ...    | |
| | .---------------------------------------. |  |---------------------------------------| |
| | | h3 .NET                               | |  | .NET                        3 holders | |  <- panel bodies:
| | | Same skill as: C#, ASP.NET Core       | |  | Alias group. Also counts: C#, ...     | |     scroll inside
| | | [Confirm] [Edit] [Reject]             | |  |                         Edit  Delete  | |     when the list is
| | '---------------------------------------' |  | Angular                     3 holders | |     taller than the
| '-------------------------------------------'  | Azure                       3 holders | |     space left
|   (short list: the panel ends after its        | ...                                 | | |
|    content; no empty box below it)             | Kubernetes                  2 holders v |
|                                                '---------------------------------------' |
|                                                             (--space-6 to the window edge)|
+------------------------------------------------------------------------------------------+
```

The page never scrolls in this mode unless the window is smaller than the panels' minimum (see
*Responsive*). Each panel is as tall as its content and at most as tall as the space left under
the page header; the left panel above is short because it holds one card.

**Wide or medium, short window or zoomed in: page-scroll mode** (below 1024 px wide, or below
640 px tall). The panels size to their content, nothing scrolls inside a panel, and the page
scrolls as before. Wide keeps the two columns; medium stacks them, suggestions first.

**Narrow (< 600 px)**: page-scroll mode, as the Day 2 narrow layout
(resource-pool.md §8.5.1) with the new heading levels:

```
+------------------------------+
| ReqMapper                    |
| Resource pool [Skills] Proj..|
+------------------------------+
| h1 Skills                    |
| Skills that mean the same... |
| [     Suggest aliases      ] |
| [    Create alias group    ] |
| (no status line; toast)      |
| .--------------------------. |
| | h2 Alias suggestions to  | |
| |    review                | |
| | 1 suggestion             | |
| | h3 .NET                  | |
| | Same skill as: C#, ...   | |
| | [Confirm][ Edit ][Reject]| |
| '--------------------------' |
| .--------------------------. |
| | h2 Skills in the pool    | |
| | Holders count every ...  | |
| | .NET          3 holders  | |
| | Alias group. Also counts:| |
| | C#, ASP.NET Core         | |
| | [   Edit   ] [  Delete  ]| |
| | Angular       3 holders  | |
| | ...                      | |
| '--------------------------' |
+------------------------------+
```

**Regions** (reading order; DOM order = visual order):

1. **App shell**: skip link, product name, nav with "Skills" current.
2. **Page header**: `h1` "Skills" (`tabindex="-1"`, focus target after Try again and after a
   failed reload) with the intro under it, and the two page actions right-aligned on the `h1`
   line: **Suggest aliases** (primary) and **Create alias group** (secondary). The actions show
   only when the page has loaded (not while loading or in the error state), as on Day 2.
3. **Progress region**: the persistent, visually hidden `role="status"` container that holds the
   loading label and the suggesting label (the Day 2 "section status region", now the page's).
   The visible loading panel sits outside it and has no role.
4. **Outcomes (2026-12-03)**: no visible status line. An outcome ("Confirmed the alias group
   .NET. …") from `ResourcePoolStatusStore` is shown as a *Toast* (design system) and written
   into the progress region (3), which announces it. The toast is not a live region and never
   takes focus.
5. **Content** (one of): loading panel, error panel, or the two panels:
   - **Alias suggestions to review** (*Fit-to-screen panel*): header with `h2` (`tabindex="-1"`)
     and the count line; body with the suggestion alert (when present), then the cards or the
     "No suggestions to review" text.
   - **Skills in the pool** (*Fit-to-screen panel*): header with `h2` (`tabindex="-1"`) and the
     explanation; body with the skills list (*Record list*, compact variant) or the "No skills
     yet" empty state.
6. **Dialogs**: alias group form (resource-pool.md §8.5.3) and delete confirm (§8.5.4), closed by
   default.

**Heading levels** (changed by the move; S1 no longer applies to this page): `h1` "Skills";
`h2` "Alias suggestions to review" and "Skills in the pool"; each suggestion card's name is an
`h3` (was `h4`). The error state, the suggestion alert and the skills empty state use heading
level 2 when they replace the panels, and level 3 inside a panel (was 3 and 4).

**What each value is**: unchanged from resource-pool.md §8.5.1 ("What each value is"): card
heading `SkillAliasGroup.canonicalName`, aliases line `SkillAliasGroup.aliases`, row name
`PoolSkill.name`, alias line `PoolSkill.aliases`, holders `PoolSkill.holderCount`, row order
`PoolSkillsResponse.skills`, suggestion count = number of shown cards, suggest result message
from `SkillAliasSuggestionsResponse`. Nothing new is shown.

**Components**

| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `skills-page` | page (smart), `features/resource-pool/pages/skills-page/` (replaces `pages/skills-aliases-section/`) | `SkillAliasStore`: pool skills (`PoolSkill[]`), suggested groups (`SkillAliasGroup[]`, `status === 'Suggested'`), groups, load status, suggest status and failure code, busy card, card errors, form field errors, form error, group gone, saving, deleting, delete error; `ResourcePoolStatusStore`: status message | none (no navigation); calls the store methods the section calls today (`loadSkillsAndGroups()`, `suggestAliases()`, `confirmGroup(id)`, `rejectGroup(id)`, `createGroup(request)`, `updateGroup(id, request)`, `deleteGroup(id)`, `reloadSkillsAndGroups()`, the clear methods) |
| `alias-suggestions` | presentational, existing, `features/resource-pool/components/alias-suggestions/` | unchanged (groups, suggest alert, busy card, card errors). **Changed**: renders its content in an `rm-fit-panel` (header: `h2` + count; body: alert and cards); card names are `h3` | unchanged; exposes `focusCardAction(groupId, action)` and `focusHeading()` as today |
| `skills-panel` | presentational, existing, `features/resource-pool/components/skills-panel/` | unchanged (skills `PoolSkill[]`). **Changed**: renders in an `rm-fit-panel` (header: `h2` + explanation; body: the list); heading `h2` | unchanged; exposes `focusRowAction(aliasGroupId, action)`, `focusHeading()`, and **new** `revealRow(aliasGroupId)` (scrolls that row into view in the panel body without moving focus; returns `false` when the row is not shown) |
| `alias-group-form` | presentational, existing | unchanged | unchanged |
| `rm-fit-panel` | presentational, **new**, `shared/ui/fit-panel/` (design system *Fit-to-screen panel*) | heading id (`string`, the id of the `h2` projected into the header, used as the scroll region's name) | none; exposes `reveal(element)` (scroll an element in the body into view, `block: 'nearest'`, no smooth scrolling) |
| `rm-confirm-dialog`, `rm-dialog`, `rm-error-summary`, `rm-text-field`, `rmButton`, `rm-empty-state`, `rm-loading-state`, `rm-error-state` | presentational, `shared/ui/` | see the design system | see the design system |
| `ToastService` | singleton, `core/toast/` (shown by `rm-toast-host`) | `ResourcePoolStatusStore.show(text)` also calls `show(text)`, kind standard | none |

The page decides which dialog is open, maps `extensions.code` to the alert copy and moves focus,
as the section does today. No component counts holders or compares skill names.

**States**

| State | When | What is shown |
|---|---|---|
| Loading | `GET skills` and `GET skill-alias-groups` in flight | Page header with `h1` and intro, no actions; loading panel "Loading skills and aliases…" (label in the progress region). The loading panel is as tall as its content, never stretched |
| Error | either request failed | Page header with `h1` and intro, no actions; error state (heading level 2) "Could not load skills and aliases", message, Try again (§4) |
| Empty | loaded, `skills` is empty | Header with both actions; suggestions panel with "No suggestions to review. …"; skills panel with the empty state "No skills yet" / "Skills appear here when team members have them." Both panels are as tall as their content: two short panels, no empty boxes |
| One item | loaded, one skill and no suggestions, or one card | Panels as tall as their content (one row or one card); no scroll region (nothing overflows, so the body is not focusable) |
| Populated | loaded, skills present | The wireframe above |
| Populated, long list | the list is taller than the space in the panel (fit-to-screen mode only) | The panel reaches the bottom of the content area (`--space-6` from the window edge); its body scrolls; its header stays; the body becomes a focusable, named scroll region (design system) |
| Suggesting, card busy, card error, not configured, suggest failed, reloading after a change | as resource-pool.md §8.5.1 | as there; the alert and inline alerts sit inside the suggestions panel body |

**Interactions**: as resource-pool.md §8.5.1 "Interactions", without the row "A team member is
added, edited or deleted" (no longer on this page). Additions for the panels:

| Action | Visible result | Output / store method |
|---|---|---|
| Confirm (card) succeeds | as Day 2; after the reload, the skills panel scrolls the confirmed group's row into view (`revealRow(aliasGroupId)` with the confirmed group's `id`), so the new total is visible next to the card list. Focus follows the Day 2 rule (next card's Confirm) and does not move to the row | `confirmGroup(id)`, then `revealRow` |
| Save in the alias group form succeeds (create, or edit of a confirmed group) | as Day 2; the group's row is scrolled into view in the skills panel | `createGroup` / `updateGroup`, then `revealRow` |
| Scroll a panel with the keyboard | Tab to the panel body (only when it overflows), then Arrow Up / Down, Page Up / Down, Home, End, Space scroll it (native) | none |

**Keyboard and focus**

- **Tab order**: skip link → nav (Resource pool, Skills, Projects) → Suggest aliases → Create
  alias group → **suggestions panel body** (only when it overflows) → suggestion alert button
  (when shown) → per card: Confirm, Edit, Reject → **skills panel body** (only when it
  overflows) → per confirmed group row: Edit, Delete. Loading: … → nav. Error: … → nav → Try
  again.
- **Focus targets that changed**: every Day 2 rule that sent focus to the `h2` "Skills and
  aliases" now sends it to the `h1` "Skills" (Try again, failed reload, an action finishing
  while the page is in its error state). Rules that sent focus to the `h3` "Alias suggestions to
  review" or "Skills in the pool" now send it to the `h2` of the same name. All other focus
  rules in resource-pool.md §8.5.1 are unchanged.
- **Focus moved into a panel scrolls into view** (AC 4): when focus moves to a button inside a
  panel body (after a dialog closes, after Confirm or Reject, after Delete is cancelled), the
  browser's `focus()` scrolls it into view inside the body; the body keeps a scroll padding so
  the element is never hidden under anything sticky (design system). No smooth scrolling.
- **Keys**: Enter or Space activate buttons; the scroll keys above scroll a focused panel body.
  No custom shortcuts.
- **Announced**: progress region for loading, suggesting and outcomes (outcomes are also shown
  as a toast); `role="alert"` for load and suggest failures and card errors. Scrolling a row into
  view is not announced: the outcome already says what changed.

**Responsive** (breakpoints and the fit rule from the design system)

- **Fit-to-screen mode: wide (≥ 1024 px) and at least 640 px tall.** Content column at most
  `--size-content-max`, padding `--space-6` on all sides (bottom `--space-6`, not `--space-8`,
  so the panels can reach lower). The page is a grid that fills the space under the app bar:
  rows header and progress region (no status line; the toast floats over the sheet), then the panels row
  (`minmax(var(--size-fit-content-min), 1fr)`). The panels row is a two-column grid
  (`minmax(0, 1fr) minmax(0, 1fr)`, gap `--space-6`), suggestions left, skills right, each
  panel top-aligned, as tall as its content and at most the row's height. Skills list rows keep
  the one-line grid (`minmax(0, 1fr) auto auto`).
- **Page-scroll mode, wide but shorter than 640 px**: the same two columns; panels size to their
  content; the page scrolls.
- **Medium (600–1023 px)**: page-scroll mode. Same header; the two panels stack, suggestions
  first, `--space-6` apart; padding `--space-5`.
- **Narrow (< 600 px)**: page-scroll mode. Padding `--space-4`; header stacks, both actions full
  width (Suggest aliases first); card and row layouts as Day 2 narrow. Nothing scrolls sideways
  at 320 px.
- **200 % zoom and reflow** (WCAG 1.4.10): at 200 % on a 1920 × 1080 screen the viewport is about
  960 CSS px wide, so the page is in page-scroll mode with the medium layout; at 400 % (320 px)
  the narrow layout applies. No content is ever clipped: in the rare case that a fit-mode window
  is smaller than the panels' minimum, `<main>` scrolls (design system).

**Copy** (new or changed; everything else is resource-pool.md §8.5.1 "Copy")

| Element | Text |
|---|---|
| Document title | Skills · ReqMapper |
| Nav link | Skills |
| Page heading (`h1`) | Skills |
| Page intro | Skills that mean the same thing count as one once you confirm them as an alias group. Planning uses confirmed groups only. (the Day 2 section intro) |
| Page actions | Suggest aliases (busy: Suggesting…) · Create alias group |
| Panel headings (`h2`) | Alias suggestions to review · Skills in the pool |
| Scroll region names (from the headings) | Alias suggestions to review · Skills in the pool |
| Loading | Loading skills and aliases… |
| Load error | Could not load skills and aliases · The ReqMapper API did not respond. Check that it is running, then try again. · Try again |

## 6. Acceptance checklist

Checked by reading templates, SCSS and TypeScript (`ux-review`) or by a DOM-level test
(test-engineer). Layout items are judged from code, not a rendered screen.

**Route, nav and old links (AC 1, AC 6)**

- [ ] `app.routes.ts` has a lazy `skills` entry that loads `SKILLS_ROUTES` from
      `features/resource-pool/resource-pool.routes.ts`; the route title is "Skills · ReqMapper"
      and it provides `ResourcePoolStatusStore` and `SkillAliasStore`.
- [ ] The app shell nav renders three links in the order Resource pool, Skills, Projects; on
      `/skills` only Skills has `aria-current="page"`.
- [ ] `/skills` renders the `h1` "Skills", the suggestions panel and the skills panel.
- [ ] `/resource-pool` renders no skills panel, no alias suggestions and no "Skills and aliases"
      heading; `RESOURCE_POOL_ROUTES` no longer provides `SkillAliasStore` and
      `ResourcePoolStore` no longer injects it.
- [ ] `/resource-pool#skills-aliases-heading` ends on `/skills` with the history entry replaced;
      the redirect lives in route configuration, not in a page component. `/resource-pool` with
      any other fragment shows the Resource pool page.
- [ ] `pages/skills-aliases-section/` no longer exists; no feature imports from another feature.

**Skills page states and copy**

- [ ] Loading: "Loading skills and aliases…" is in a `role="status"` element that exists before
      loading starts; the page actions are not rendered.
- [ ] Error: `role="alert"` panel with heading level 2 "Could not load skills and aliases", the
      message and Try again; Try again reloads both and focuses the `h1`.
- [ ] Empty: both panels render with their empty copy; neither panel has a fixed or minimum
      height that makes it taller than its content.
- [ ] No panel body has `tabindex` or `role="region"` at any list length.
- [ ] Heading levels: `h1` Skills; `h2` Alias suggestions to review and Skills in the pool; card
      names `h3`.
- [ ] Every Day 2 checklist item in resource-pool.md §8.6 still passes, read with the heading
      levels and focus targets of this file.

**Panels in one scroll root (AC 2 to AC 5; revised 2026-12-08, replaces the fit-panel items)**

- [ ] Both panels use a plain `rm-fit-panel` (no `labelledBy`); each `h2` names its panel.
- [ ] SCSS: no panel body has a max height or `overflow-y: auto`; there is no fit media query
      and no `--size-fit-content-min`; the two columns scroll together in the `rm-view` content.
- [ ] With 30 skill rows, only the `rm-view` content area scrolls; the sticky table head and the
      page summary stay in view, and `scroll-padding-top` keeps focused rows clear of them.
- [ ] After Confirm or a successful save, `revealRow(aliasGroupId)` scrolls the row with
      `scrollIntoView({ block: 'nearest' })`; focus still follows the Day 2 rules.
- [ ] Focus moved into a panel uses `focus()` without `preventScroll`; no smooth scrolling.
- [ ] The whole task can be done with the keyboard; tab order as specified, with no extra stops
      for panel bodies.

## 7. Open questions

None blocking. For the user at Gate 1:

- **Q1 Page heading "Skills"**: the `h1` matches the nav label ("Skills"); the intro sentence
  names alias groups. Say if you prefer the `h1` "Skills and aliases".
- **Q2 Fit threshold**: fit-to-screen mode starts at 1024 px wide and 640 px tall, so a
  1366 × 768 demo laptop (about 650 px of browser viewport) gets fixed panels. If your demo
  browser shows bookmarks or other toolbars and has less height, panels fall back to page
  scroll; say if the threshold should be lower.
- **Q3 Link from Resource pool to Skills**: not added; the nav is enough. Say if the Resource
  pool page should point to the Skills page.
