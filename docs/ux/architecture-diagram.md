# UX spec: Architecture diagram on the Blueprint tab

- **Status**: Draft
- **Plan**: [Architecture diagram on the Blueprint tab](../plans/architecture-diagram.md); the
  contract is in the plan's §3
- **Module**: Guided Planning Wizard, checkpoint 1 (tech blueprint review). The blueprint
  review itself is specified in [planning-run.md §5.4](planning-run.md), and the origin tag
  and gap badge in §5.5 of the same file.
- **Rendering**: [ADR 0067](../adr/0067-hand-built-c4-container-diagram-with-banded-layout.md)
  (revision 2: C4 shapes, orthogonal arrows, numbered steps; revision 3: grid router, delivery
  band)
- **Citations**: [ADR 0068](../adr/0068-scaled-external-call-budget-and-configured-citation-limits.md)
- **Preview (revision 2)**: [architecture-diagram-v2.html](visual-directions/architecture-diagram-v2.html).
  It is the visual reference; the wireframe below gives structure only.
- **Revision 4 (proposed)**: layout by ELK layered,
  [ADR 0069](../adr/0069-elk-layered-layout-for-the-c4-container-diagram.md); preview
  [architecture-diagram-v4.html](visual-directions/architecture-diagram-v4.html); research
  [c4-diagram-rendering.md](research/c4-diagram-rendering.md). §6b lists what changes.
- **Revision 5 (proposed, replaces the look of revision 4)**: cloud reference style, preview
  [architecture-diagram-v5.html](visual-directions/architecture-diagram-v5.html); conventions in
  [research §5-§6](research/c4-diagram-rendering.md). §6c wins over §5 and §6b.

## 1. Users and jobs

- User role: delivery manager reviewing the proposed blueprint (from the backlog item).
- Job: "When the blueprint is waiting for my review, I want to see the proposed solution as
  one picture, so I can grasp the stack and its risks before I approve it."
- Job: "When a part of the picture looks odd, I want to jump to its row, so I can read why it
  was chosen and the evidence."

## 2. Journey

```mermaid
flowchart LR
    Entry["Entry: project frame, Blueprint tab"] --> D["Architecture view (diagram)"]
    D -- "click / Enter on a container" --> R["Matching row selected and scrolled into view"]
    R -- "Details button on row" --> Dlg["Choice details dialog (existing)"]
    R --> Adv["Blueprint advisor or swap (existing)"]
    Adv -- "swap pending" --> D
    D --> C1{{"Checkpoint 1: approve blueprint?"}}
    C1 -- approve --> Plan["Plan tab"]
```

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Blueprint tab (changed) | `/projects/:projectId/blueprint` | `blueprint-tab-page` | Adds the Architecture view above the existing choice table |

## 4. Errors and recovery

The diagram uses data from the existing `GET .../planning-runs/{runId}/blueprint` request, so
it has no request of its own and no error of its own.

| Situation | What the user sees | What they can do |
|---|---|---|
| Blueprint request fails | The existing page error state; no diagram is shown | Retry (existing) |
| Blueprint stored before diagrams (`architecture.legacy` is true) | Containers only, plus the note "Made before diagrams: people and connections are not shown." in the heading row | Nothing is needed; the table works as before |
| The model proposed nothing that passes the checks (no people, externals or arrows) | Containers only, with no note | Ask the advisor or start a new run |
| A container's layer is not in `choices` (should not happen) | The node is not drawn; nothing fails | n/a |

## 5. Screens

### Blueprint tab: Architecture view (`/projects/:projectId/blueprint`, `pages/blueprint-tab-page/`)

```
+----------------------------------------------------------------------------------+
| (existing) run warnings | external tools summary                                 |
+----------------------------------------------------------------------------------+
| h2 Solution view   [legacy note, if any]   [ Architecture ] (room: "Functional flow") |
| Proposed containers, people and connections. Select a part to see its row.       |
| +------------------------------------------------------------------------------+ |
| |   ( o )  Customer            ( o )  Delivery manager                         | |
| |    /|\   Person               /|\   Person                                   | |
| |      | "Places orders"          | "Reviews plans"                            | |
| | +- Proposed solution ------------------------------------+  +- - - - - - -+  | |
| | | +-----------------+                                    |  | Payment     |  | |
| | | | Frontend        |                                    |  | gateway     |  | |
| | | | Angular         |                                    |  | External    |  | |
| | | | Customer portal |                                    |  | system      |  | |
| | | | [lock Mandated] |                                    |  +- - - - - - -+  | |
| | | +-----------------+                                    |        ^          | |
| | |         | "Calls (JSON/HTTPS)"                         |        |"Charges"  | |
| | | +-----------------+   +-----------------+              |--------+          | |
| | | | Backend API     |   | Messaging       |              |                   | |
| | | | ASP.NET Core    |   | RabbitMQ        |              |                   | |
| | | | Order rules     |   | Order events    |              |                   | |
| | | | [star Preferred]|   | [bulb Recomm.]  |              |                   | |
| | | |                 |   | [! Potential gap]              |                   | |
| | | +-----------------+   +-----------------+              |                   | |
| | |         | "Reads and writes"                           |                   | |
| | |   ( Database   )  cylinder                             |                   | |
| | |   ( PostgreSQL )                                       |                   | |
| | +--------------------------------------------------------+                   | |
| |                                                                              | |
| | +- Delivery and operations . outside the solution -----------------------+  | |
| | | [Tooling . Playwright]  [Tooling . GitHub Actions]  (no arrows)        |  | |
| | +------------------------------------------------------------------------+  | |
| +------------------------------------------------------------------------------+ |
| Legend: [person] Person  [box] Container  [cylinder] Database  [dashed] External  |
|         system  [frame] Proposed solution  [arrow] Interaction                   |
| [> Connections and people] (toggle button, closed by default)                    |
+----------------------------------------------------------------------------------+
| (existing) blueprint table: the selected row is highlighted                       |
| (existing) action bar: Discuss blueprint | Approve                               |
+----------------------------------------------------------------------------------+
```

**Regions**, in reading order:

1. The heading row is `h2` "Solution view" with a view switch. In item A the switch has one
   segment, "Architecture", and is hidden while only one view exists. This row is where item
   B's "Functional flow" view switch (`rm-segmented-control`) will go, so keep space for it.
   The legacy note (see Legacy state) also sits in this row, not under the figcaption.
2. The figure: the diagram, with a figcaption summary for screen readers and as a visible
   subtitle.
3. The legend, always visible.
4. A region "Connections and people", opened by a toggle `<button>` with `aria-expanded` and
   `aria-controls` (closed by default). It is not `<details>`/`<summary>`, because layout
   audit check C7 forbids them. The region lists every arrow as text ("Customer → Frontend:
   Places orders"). It also lists each person and external system with its description and
   evidence quote.
5. The existing table, unchanged except for the highlighted row.

**Components**

| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `blueprint-tab-page` | page (smart) | `BlueprintReviewStore.blueprint()` (`architecture`, `choices`), `swaps()`, `BlueprintPanelStore.highlightedLayer()` | calls `panel.highlight(layer)`, then `table.revealRow(layer)` |
| `architecture-diagram` | presentational, `features/projects/components/architecture-diagram/` | `view` (`ArchitectureView`), `choices` (`TechChoice[]`), `swaps` (`ChoiceSwap[]`), `highlightedLayer` (string or null) | `containerActivated` (layer) |
| `architecture-legend` | presentational, same folder level as `architecture-diagram` (`components/architecture-legend/`) | none (fixed entries; wraps below 600 px) | none |
| `architecture-details` | presentational, `components/architecture-details/` | `connections` (relationship step, from, to, label), `people`, `externalSystems` (name, description, evidence) | none (owns only its open/closed toggle) |
| `architecture-layout.ts` and routing files | pure functions, `architecture-diagram/` (grid router, priority queue, shapes, pills) | `ArchitectureView` | node boxes, arrow paths, label points, tooling panel, canvas size |
| `blueprint-table` | presentational (existing) | adds `highlightedLayer` | adds the public method `revealRow(layer)` (scroll into view, focus the technology button) |
| `rm-origin-tag`, `rm-potential-gap-badge`, `rm-status-chip` | shared (existing) | origin, gap, "Swap pending" | none |

**Delivery and operations band** (built, plan §11.1): one box per choice, so tooling choices
keep their own selectable box. `node.band` "Delivery" (testing, CI/CD, hosting, monitoring,
source control, build; rule in `DeliveryLayerClassifier`) draws a compact card in a panel below
the boundary labelled "Delivery and operations · outside the solution". The card shows the layer,
`choice.technology`, the text "Tooling" with the cog icon, and the same origin and gap chips. It
has no arrows and no step number, and is clicked, focused and highlighted like a container.
Legacy blueprints have no such band.

Each container shows these values, joined in the component by `layer`:

- **Layer**: `node.layer` (the bold title).
- **Technology**: `swap.technology` when a swap is pending, else `choice.technology`.
- **Responsibility**: `node.description`, clamped to 2 lines with the full text in `title`.
- **Origin**: `rm-origin-tag` from `choice.origin`. A swapped choice instead shows the text
  "Your choice" with the neutral `rm-status-chip` "Swap pending", as the table does.
- **Gap**: `rm-potential-gap-badge` when `choice.potentialGap` is true and no swap is pending.

- **Kind and icon** (revision 2): the kind icon, then "{kind text} · {technology}", for example
  "Database · PostgreSQL". Kind text comes from `node.containerKind` (table in Visual rules).
- **Docs count** (revision 2): a book icon and "{n} docs" ("1 doc") on the title line, from
  `choice.references.length`; hidden when 0.

Persons show `node.name` and the text "Person". External systems show `node.name`, a globe icon
with "External system", and `node.description`. Arrows show a pill with
`relationship.step` in a filled circle and `relationship.label`.

**Table row (revision 2)**: under the Why text, a muted line with a book icon, "{n} doc pages
cited" ("1 doc page cited"), from `choice.references.length`; hidden when 0. The pages stay in
the choice details dialog.

**References summary (revision 2; heading renamed from "External sources" and made collapsible in §6c)**: on the Blueprint tab, after "Pages cited: {n}", the
text "across {c} of {t} choices", where `c` counts choices with at least one reference and `t`
is `choices.length` (a `computed` in the page, not a template method).

**States**

| State | When | What is shown |
|---|---|---|
| Loading | blueprint request in flight | The existing page skeleton; no diagram placeholder |
| Error | blueprint request fails | The existing page error with Retry |
| Empty | `choices` is empty (only for a failed run, which has no blueprint view) | Not reachable: the page shows the run view instead |
| Legacy | `architecture.legacy` is true | Containers only, plus the note in the heading row |
| Populated | otherwise | The wireframe above |
| Approved | `status` is approved | Same picture, read-only. Highlighting still works; swap chips are gone |

**Interactions**

- Click or Enter/Space on a container: the panel store highlights the layer. The table row
  gets `is-selected`, scrolls into view (`block: 'nearest'`, smooth unless
  `prefers-reduced-motion`) and its technology button takes focus. The live region announces
  "Selected {layer}: {technology}". The details dialog does not open (open question 2).
- Hover on a container: a border change and a pointer cursor. Hover is never needed: the same
  information is in the box and the table.
- People, external systems and arrows are not interactive. Their full text is in the
  Connections list, which lists arrows in `step` order as a numbered list ("1. Customer →
  Frontend: Places orders"), matching the pills.
- A swap made through the advisor or the swap dialog redraws the container at once, because
  the technology and chips come from `swaps()`.

**Keyboard and focus**

- Tab order: the containers in band order (Front, Services, Data), then left to right in each
  band, then the Delivery cards, then the Connections toggle button, then the table. The HTML layer is in DOM order, so no
  `tabindex` values above 0 are needed.
- Each container is a `<button type="button">` with no `aria-label`. Its accessible name is
  its visible text: layer, technology, origin and gap chips (chip icons are `aria-hidden`).
  A label that differs from the visible text fails axe `label-content-name-mismatch`
  (WCAG 2.5.3). `aria-pressed` is true while it is highlighted, and conveys the selected
  state. There is no "Show row." hint.
- The focus ring is `--color-focus-ring`, 2 px with an offset, and is never clipped by the
  scroll region.
- The SVG is `aria-hidden="true"`. The figure is described by its figcaption: "{n} containers,
  {p} people, {x} external systems, {r} connections. The connections are listed below."

**Responsive**

- The figure sits in a region that scrolls horizontally (`overflow-x: auto`, `tabindex="0"`,
  `role="region"`, labelled "Architecture diagram") when the canvas is wider than the
  viewport or zoomed to 400%.
- Below 600 px the legend wraps, and the diagram keeps its size and scrolls. The table and
  the Connections list are the reflow alternative (WCAG 1.4.10 permits this for diagrams).
- Fit to width (as built): the canvas is shown at
  `min(1, max(0.8, regionWidth / canvasWidth))` with CSS `zoom`. Cards are 208 × 192 px
  (tooling 160 × 120), at most 3 per row. At a 1280 px viewport 4 containers plus 1 external
  system fit without horizontal scroll. Only below that does it stay at 0.8 and the region
  scrolls. Canvas text is the `--font-size-md` token (15 px), 12 px at the minimum scale. A
  0.75 minimum failed layout audit check C8 (at most 4 font sizes), hence 0.8. The Connections
  list and table hold the same text at full size.
- Wide screens: the canvas is centred, up to its natural width.

**Visual rules** (revision 2; tokens in [design-system.md](design-system.md), "C4 diagram"
colour tokens and the "C4 architecture diagram" pattern)

- Colour roles (C4 convention): persons `--color-c4-person` (dark blue), containers
  `--color-c4-container` (blue), externals `--color-c4-external` (grey), all with
  `--color-on-c4` text (at least 5.3:1). In dark theme a 1 px `--color-c4-outline` keeps the
  shapes at 3:1 against the canvas.
- Depth: `--shadow-c4-node` (soft double drop shadow) on shapes only, never on pills or text.
  Shapes have 12 px corners; persons a 30 px body radius and a 22 px head.
- Shapes per `containerKind`, each with a Lucide icon (no brand logos):

  | Kind | Shape | Icon | Kind text |
  |---|---|---|---|
  | WebApp | box with a browser bar (3 dots, address pill) | `app-window` | Web app |
  | MobileApp | box with a browser bar | `smartphone` | Mobile app |
  | Api | box | `server` | API |
  | Service | box | `cog` | Service |
  | Identity | box | `key-round` | Identity |
  | Other | box | `box` | Container |
  | Database | cylinder (top rim) | `database` | Database |
  | Cache | cylinder | `zap` | Cache |
  | Queue | horizontal pipe (right rim) | `inbox` | Queue |
  | FileStorage | cylinder | `hard-drive` | File storage |
  | external | grey box | `globe` | External system |

- Marks drawn on a shape (browser bar, rims, dots, hover wash) use the `--color-c4-detail-*`,
  `-bar`, `-dot`, `-rim` and `-hover` tokens.
- Boundary: a 1.5 px dashed `--color-c4-boundary` frame on `--color-c4-boundary-fill`, 16 px
  corners, label "Proposed solution" in `--color-c4-boundary`, semibold.
- Arrows: 1.5 px `--color-c4-arrow`, right angles with 8 px rounded corners, 10 px filled
  arrowheads, found by a grid A* router that keeps clear of cards (ADR 0067 revision 3). Label pill:
  `--color-surface` with a 1 px `--color-border` border, a 20 px circle in `--color-c4-arrow`
  with the step in `--color-on-c4-arrow`, then the label in `--color-text`, 13 px.
- Chips inside shapes keep their own surface (`--color-surface-muted` etc.), so origin and gap
  colours stay as specified in planning-run.md §5.5.
- Highlighted container: a 3 px `--color-surface` gap and a 3 px `--color-primary` ring outside
  the shape (the text is already white). Focus: a 2 px `--color-focus-ring` outline at 8 px
  offset, so it never merges with the highlight.

**Copy**

| Place | Text |
|---|---|
| Heading | Solution view |
| View switch (item B) | Architecture · Functional flow |
| Subtitle | Proposed containers, people and connections. Numbers give the order of the flow. Select a part to see its row. |
| Docs count (container) | {n} docs · 1 doc |
| Docs line (table) | {n} doc pages cited · 1 doc page cited |
| Pages cited (summary) | Pages cited: {n} across {c} of {t} choices |
| Boundary | Proposed solution |
| Delivery panel | Delivery and operations · outside the solution |
| Delivery card kind | Tooling |
| Person caption | Person |
| External caption | External system |
| Legacy note | Made before diagrams: people and connections are not shown. |
| Connections toggle | Connections and people ({r} connections, {p} people, {x} external systems) |
| Connection line | {from} → {to}: {label} |
| Legend | Person · Container · Web app · Database · Queue · External system · Proposed solution · Step in the flow |
| Figcaption end | … {r} connections. The connections are listed below in step order. |

## 6. Acceptance checklist

- [ ] Blueprint tab: the populated, legacy, approved, loading and error states render with
      the copy above.
- [ ] Blueprint tab: one container per `choices` entry, showing layer, technology and
      responsibility.
- [ ] Blueprint tab: origin is shown by `rm-origin-tag` text and icon, the gap by
      `rm-potential-gap-badge` text and icon, and external systems by the "External system"
      text. Colour is never the only signal.
- [ ] Blueprint tab: every container is a button reachable by Tab, with a visible focus ring,
      at least 24 × 24 px, and the accessible name (visible text, no `aria-label`) specified
      above.
- [ ] Blueprint tab: the Connections toggle is a button with `aria-expanded`, and the page
      has no `details` or `summary`.
- [ ] Blueprint tab: Enter, Space or a click highlights and reveals the row, moves focus to
      it, and announces it.
- [ ] Blueprint tab: a pending swap changes the container's technology and chips without a
      reload.
- [ ] Blueprint tab: the SVG is `aria-hidden`, and the Connections list holds every arrow,
      person and external system as text.
- [ ] Blueprint tab: the scroll region and template implement the wireframe at narrow, medium
      and wide widths, and the layout audit (ADR 0036) passes.
- [ ] Blueprint tab: no animation under `prefers-reduced-motion`. Colours come only from
      design-system tokens, including the new `--color-c4-*` set.
- [ ] Revision 2: each `containerKind` draws its shape and icon from the Visual rules table;
      persons, containers and externals use the C4 colours in light and dark themes.
- [ ] Revision 2: arrows are right-angled, never pass through a shape, and each pill shows
      `step` and the label; the Connections list is numbered in the same order.
- [ ] Revision 2: the docs count shows on containers and table rows when above 0; the summary
      shows "across {c} of {t} choices".
- [ ] Revision 2: at 1280 px a band of 4 containers + 1 external system fits without horizontal
  scroll (fit to width, minimum scale 0.8, text ≥ 12 px effective); scroll only below that.
- [ ] The legend is the `architecture-legend` component and reads "Proposed solution"; the
      Connections toggle and list are the `architecture-details` component.
- [ ] Revision 3: one box per choice; runtime parts inside the boundary, tooling in the
      "Delivery and operations" panel outside it with no arrows, still selectable by click and
      keyboard.

## 6a. Known limitations (accepted by the user for now)

A follow-up item polishes these; the Connections list is the text alternative meanwhile.

- Arrow routing is still visually busy: segments hug cards and some label pills sit away from
  their line.
- The layout is two columns and tall.

Revision 4 resolves both (§6b).

## 6b. Revision 4 (proposed, ADR 0069)

Where this section and earlier sections differ, this section wins. The v4 preview is the
visual reference.

- **Layout**: top-down layers computed by ELK (people, then front ends, services, data);
  external systems in a column to the right of the boundary; the boundary label sits
  bottom-left. Arrows are orthogonal, never cross a card, and each label pill sits on its own
  arrow segment. Five boxes per rank fit 984 px at scale 1; a wider rank scrolls horizontally
  below the 0.8 minimum scale.
- **Cards**: name; "Kind · Technology" (the kind word is dropped when it equals the layer name);
  responsibility clamped to 2 lines with the full text in the details; docs count only when
  above 0; the gap badge reads "Gap" with an icon, its accessible name and title keep
  "Potential gap". Origin badge unchanged.
- **Delivery and operations**: no longer boxes in the SVG. It is an HTML list of buttons
  (`architecture-delivery-list`): a side rail beside the diagram when the content area is at
  least 1380 px wide, otherwise a grid below the diagram. Click or Enter selects the blueprint
  row, as before.
- **Loading** (layout running, usually under 300 ms): the frame keeps its last height and shows
  "Drawing the diagram..." with `aria-busy="true"`.
- **Error** (layout failed or its chunk did not load): "The diagram could not be drawn. The
  connections are listed below." The Connections list opens expanded; the delivery list still
  shows.
- Empty and populated states, keyboard order, focus and the Connections list are unchanged.

## 6c. Revision 5: cloud reference style (proposed, ADR 0069)

Where this section and earlier sections differ, this section wins. The v5 preview, drawn on
the audit fixture, is the visual reference. The style follows Azure Architecture Center
diagrams: logos carry the colour, everything else is grey, white and one accent.

```
Solution view                                                  Key: [M] Mandated [P] Preferred ...
 ┌ Proposed solution ─────────────────────────────────────────────────┐
 │ ┌ Clients ──┐   ┌ Application ───────────────┐   ┌ Data ────────┐  │
 (o) ──1──►│ [logo]    │──2─►│ [logo]  [logo]  [logo]     │──6─►│ [logo] [logo]│  │  [logo]
Customer │ │ Frontend  │   │ Backend Notif.. Identity   │   │ Database ... │  │  Payment
 │ │ Angular   │   │ ASP.NET Core  [Gap]        │   │ PostgreSQL   │  │  gateway
 │ └───────────┘   └────────────────────────────┘   └──────────────┘  │
 └────────────────────────────────────────────────────────────────────┘
Flow (14 connections)   1. Customer → Frontend: browses products ...
[People and external systems (2 people, 2 external systems)]
Delivery tooling (20)  Source and CI/CD | Testing | Hosting and operations | Security
```

Blueprint tab order, top to bottom: "References · 4 pages cited" (collapsed), "Solution view"
(open; holds the diagram, Key, flow list, people toggle and "Delivery tooling"), then the
"Technology choices (n)" table.

- **Layout**: left to right. People column, then the "Proposed solution" boundary (dashed,
  `--color-diagram-boundary`, label top-left) holding three tier boxes, then external systems.
  Tiers come from the band: Clients (`Front`), Application (`Services`, Queue included), Data
  (`Data`). Tier boxes are light grey with a thin border and a label with a small icon top-left;
  all share one height. An empty tier is not drawn.
- **Container node**: a 64 px white tile (border `--color-diagram-tile-border`) with the
  technology logo at 40 px, or the generic icon of its kind when the technology is not in the
  logo table. Under it, centred, at most 96 px wide: `name` (semibold), `technology` (secondary),
  then a "⚠ Gap" pill when `potentialGap`. Top-right of the tile: a 22 px origin badge (icon
  per origin; `title` and accessible name carry the word). Responsibility and docs count are
  not on the canvas; they stay in the table row and details.
- **People and externals**: a person icon with the role name under it; an external is a grey
  tile (`--color-diagram-external-tile`) with a generic icon and its name. Not focusable.
- **Arrows**: 1.5 px orthogonal lines with a small chevron, no text. Each carries a 20 px black
  circle with its `step` on its longest segment (`--color-diagram-step`).
- **Key** (one row under the canvas): the four origin badges with their words, the Gap pill
  spelled out as "Potential skill gap", "Numbered circle: step in the flow list".
- **Text size**: step-marker, flow-number and gap-pill text is 13 px (`--font-size-sm`), not
  12 px, so the audit keeps its four-font-size rule.
- **Flow list** (replaces Connections, always visible): "Flow (n connections)", then
  "n. From → To: label" per `step`. Below it the toggle "People and external systems (x people,
  y external systems)" opens their `description`s.
- **Delivery tooling (n)** (was "Built and run with (n)"): a native `<details>`, collapsed by
  default. Delivery nodes grouped by `deliveryGroup` in the order Source and
  CI/CD, Testing, Hosting and operations, Security, Other tooling; an empty group is hidden.
  Each item is a button row: 32 px logo tile, `technology`, then "Gap · layer" or `layer`, and
  the origin icon with its word as accessible name. Below the diagram, or beside it at wide
  widths (developer decides).
- **Collapsible sections (user, 2026-12-17)**: "Solution view" is a native `<details>`, open
  by default. "References" (was "External sources") is a `<details>`, collapsed by default; its
  summary reads "References · {n} pages cited", "References · no pages cited" or "References ·
  source unavailable". The summary is a keyboard-operable disclosure with a visible focus ring.
- **Technology choices (n)**: the choices table has its own visible `<h3>` heading at the same
  level as "Solution view", with `choices.length`.
- **Horizontal scroll**: the diagram is no longer capped at 944 px. ELK spacing is larger for
  readability; the canvas scrolls horizontally inside its own region
  (`tabindex="0"`, `role="region"`, accessible name "Solution diagram, scrolls sideways"). The
  page itself never scrolls sideways. The flow list remains the text alternative.
- **States**: empty and legacy as §5. Loading and error as §6b; on error the flow list and
  tooling still show.
- **Interaction**: a container tile is a `<button aria-pressed>` whose accessible name
  follows its visible text (WCAG 2.5.3; fixes axe `label-content-name-mismatch`), for example
  "Notifications, Azure Functions, Gap, Preferred"; a tooling row with a gap reads "xUnit, Gap,
  Unit testing, Pool-Aligned". Click or Enter selects and reveals the row, the
  selected tile gets a 2 px accent ring plus `aria-pressed="true"`. Tooling rows behave the
  same. Focus ring `--color-focus-ring` 2 px, offset 2 px.
- **Keyboard order**: diagram tiles in band then order, then the flow toggle, then tooling rows
  by group, then the table.
- **Tokens** (new, light and dark in [design-system.md](design-system.md)): `--color-diagram-tier-fill`,
  `-tier-border`, `-tier-label`, `-boundary`, `-line`, `-step`, `--color-on-diagram-step`,
  `-tile`, `-tile-border`, `-generic`, `-external-tile`. Tiles stay light in dark theme so brand
  logos keep their colour; a logo whose brand colour is below 2:1 on the tile is drawn in the
  text colour.
- **Logos**: only from `tech-logos.ts` (simple-icons, Azure architecture icons; ADR 0069), never
  from the model. Each logo is decorative (`aria-hidden`); the name text is the label.

## 7. Open questions

1. Should a person or external system be kept only when a cited evidence quote contains its
   name? The plan's default is yes: it is stricter, but people may be dropped more often.
2. Should activating a container also open the details dialog? The default is no: it selects
   and reveals the row, and the row's Details button opens the dialog.
3. Should the boundary label be "Proposed solution" or the project name? The default is
   "Proposed solution", because the project name is not in the blueprint DTO.
