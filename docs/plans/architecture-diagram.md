# Plan: Architecture diagram on the Blueprint tab (item A of 3)

Revisions 1-3 are built on `feat/architecture-diagram` and summarised in §1-§11. Revision 4
(§12, ELK top-down with text cards) was approved in geometry but rejected in look and is not
built. **Revision 5** (§13) keeps ELK, draws the diagram in the cloud reference style the user
chose, and supersedes the §12 UI work
([ADR 0069](../adr/0069-elk-layered-layout-for-the-c4-container-diagram.md)).

> **Progress (2026-12-17, architect)**: branch `feat/architecture-diagram`, nothing committed; gate 1
> approved for this plan and [flow-sequence-diagrams.md](flow-sequence-diagrams.md).
> - Revision 5 §13.5: steps 1-6 built; review findings fixed. The user's post-review UI changes
>   (§13.7) are in progress with the developer.
> - Flows plan §7: steps 1-2 on disk (`SequenceFlowVerifier`, `FlowViewBuilder`, DTOs, models).
>   Step 3 (UI, view switch) and step 4 (docs) are next, after §13.7 lands.
> - Then: one review covering both, gate 2.

## 1. Goal

A delivery manager sees the proposed blueprint as a C4 container diagram above the choice
table: a person per user role, one node per runtime choice inside the "Proposed solution"
boundary, external systems, and numbered arrows. Tooling choices are listed outside the
diagram. Origin and gap show as icon plus text. Click or Enter on a node reveals its table row.
The model proposes people, externals and arrows; C# keeps only what it can verify. Old
blueprints still render. AC1-AC10 (built), AC11-AC14 (§12), AC15-AC20 (§13).
Out of scope: editing, the functional view (item B), deck diagrams (item C).

## 2. Design (built, revisions 1-3)

- **Agents.Abstractions**: `SystemContext`, `ContextPerson`, `ExternalSystem`, `Relationship`,
  `DiagramElementRef`, `ContainerKind` (WebApp, MobileApp, Api, Service, Database, Queue,
  FileStorage, Other, Cache, Identity); `TechChoice` gains `Kind` and `Responsibility`;
  `TechBlueprint.Context` is null for old blueprints.
- **Agents**: `SystemContextVerifier` drops what it cannot verify; `BlueprintVerifier` calls it;
  scaled external call budget and configured citation limits (`ExternalCallBudget`,
  `ExternalToolLimitsOptions`, ADR 0068).
- **Application** (`Helpers/Planning/`): `ArchitectureViewBuilder` bands and orders nodes,
  `ArrowStepNumberer` numbers arrows (breadth-first from the people; ties by target band, order,
  id, label), `DeliveryLayerClassifier` moves tooling choices to band `Delivery` and their arrows
  are dropped.
- **src/web**: models, `architecture-diagram` (+ legend, details), grid A* router,
  `BlueprintPanelStore.highlight`, `blueprint-table.revealRow`, C4 tokens and icons.

## 3. Contracts (built; revision 5 adds one nullable field, §13.3)

```
ArchitectureViewResponse     (Nodes, Relationships, Legacy: bool)
DiagramNodeResponse          (Id, Type, Name, Description, Band, Order, Layer?, ContainerKind?, Evidence)
DiagramRelationshipResponse  (FromId, ToId, Label, Step)
Bands: People, Front, Services, Data, External, Delivery
```

Angular: `ArchitectureView`, `DiagramNode`, `DiagramRelationship` in `planning.model.ts`. A
container's chips come from the `TechChoice` with the same `layer`: `technology`, `origin`,
`potentialGap`, `references.length`.

## 4-9. Flow, UX, tests, open questions, ADRs (built)

UX: [docs/ux/architecture-diagram.md](../ux/architecture-diagram.md). ADRs:
[0067](../adr/0067-hand-built-c4-container-diagram-with-banded-layout.md) (superseded in part by
0069), [0068](../adr/0068-scaled-external-call-budget-and-configured-citation-limits.md).
Revision 1 defaults kept: people and externals need a cited quote; a click only reveals the row;
boundary label "Proposed solution".

## 10-11. History of revisions 2 and 3 (built)

- **Revision 2**: C4 shapes and icons per kind, C4 colour tokens (AC7); right-angled arrows with
  numbered pills, step order in C# (AC8); scaled call budget, configured citation limits (AC9);
  docs count per choice (AC10). Preview v2.
- **Revision 3**: grid A* router; one box per choice with tooling in a Delivery band below the
  boundary; cards 208 × 192, minimum scale 0.8. Known limitation: routes hug cards, pills drift,
  layout about 2,400 px tall.

## 12. Revision 4: ELK layered (approved geometry, not built)

Research: [c4-diagram-rendering.md](../ux/research/c4-diagram-rendering.md) §1-§4. Preview
[v4](../ux/visual-directions/architecture-diagram-v4.html). What carries into revision 5:

- **AC11** No arrow segment passes through a node other than its own ends; nodes do not overlap.
  (The label clauses are replaced by AC17.)
- **AC12** Delivery choices sit outside the canvas. (The 944 px width cap is replaced by §13.7.)
- **AC13** The same view gives the same scene (deep-equal) on every run.
- **AC14** While ELK runs the diagram shows a loading state; on failure an error line, and the
  flow list stays.
- `elkjs` 0.12.2 exact pin, lazy `import('elkjs/lib/elk.bundled.js')`, only in the diagram
  folder, after the user approves EPL-2.0. Pure `toElkGraph` and `toScene`; one
  `layoutArchitecture` that imports ELK; component `resource()` with idle, loading, error,
  ready. Remove the A* router files (`architecture-grid*.ts`, `priority-queue.ts`,
  `architecture-routing.ts`, `architecture-pills.ts`, `architecture-layout.ts`) and their specs.
- Dropped by revision 5: direction DOWN, inline edge labels, text cards 200 × 140, the
  `architecture-delivery-list` as a flat list.

## 13. Revision 5: cloud reference style

### 13.1 Goal and criteria

The diagram looks like an Azure Architecture Center diagram: product logos with names under
them, tier boxes, users on the left, externals on the right, numbered steps explained in a list.
Research: [c4-diagram-rendering.md §5-§6](../ux/research/c4-diagram-rendering.md). UX:
[architecture-diagram.md §6c](../ux/architecture-diagram.md). Preview on the audit fixture:
[architecture-diagram-v5.html](../ux/visual-directions/architecture-diagram-v5.html).

- **AC15** Each container is a 64 px tile with its technology's logo (or the generic icon for its
  kind), its name and technology under it. Same technology text, same logo, on every run.
- **AC16** Nodes sit in tier boxes Clients (Front), Application (Services, now including Queue)
  and Data inside the "Proposed solution" boundary; people left of it, externals right of it.
  Tier boxes share one height and never overlap.
- **AC17** Each arrow shows only its step number in a 20 px marker on its longest segment;
  markers do not overlap each other or a tile. The "Flow" list under the diagram shows every
  step as "n. From → To: label".
- **AC18** Origin shows as an icon badge on the tile with the origin word in its accessible name
  and tooltip; a gap shows as a visible "Gap" pill. The Key explains both. Neither uses colour
  alone.
- **AC19** Tooling choices show in "Delivery tooling (n)", grouped Source and CI/CD, Testing,
  Hosting and operations, Security, Other tooling, each a button that reveals its row.
- **AC20** Light and dark themes use only `--color-diagram-*` tokens; tiles stay light so brand
  colours keep their meaning.

### 13.2 Design delta

- **C#** `ArchitectureViewBuilder.BandOf`: `ContainerKind.Queue` → `Services` (was `Data`).
  New `DeliveryGroupClassifier` in `Helpers/Planning/` (first match wins on the lower-cased
  layer): Security (`secur`, `secret`, `vault`, `dependency update`, `scan`), Testing (`test`,
  `quality`), SourceAndCiCd (`source`, `version control`, `ci/cd`, `cicd`, `pipeline`,
  `infrastructure as code`, `build`, `release`), HostingAndOps (`hosting`, `deploy`,
  `registry`, `monitor`, `observab`, `logging`, `feature flag`, `configuration`), else
  OtherTooling. The builder sets `DeliveryGroup` on Delivery nodes only.
- **`tech-logos.ts`** (data): entries `{ key, aliases[], source: 'simple-icons'|'azure', version,
  licence, viewBox, svg, brandHex? }`; about 25 today (the preview's set). Header comment per
  source with licence and trademark note.
- **`tech-logo.ts`** (pure): `logoFor(technology, fallback: ContainerKind | DeliveryGroup):
  TechLogo` with the lookup of ADR 0069 and the 2:1 brand-colour rule.
- **`toElkGraph`**: flat graph; node = 64 × 64 tile with `elk.partitioning.partition` from the
  band (People 0, Front 1, Services 2, Data 3, External 4) and one outside label sized from the
  name, technology and gap pill (width 96); edges without labels; options in ADR 0069.
- **`toScene`**: absolute tiles and label boxes, orthogonal points, one marker per edge at the
  midpoint of its longest segment, tier rectangles (partition bounds + 12 px, equal height), the
  boundary around partitions 1-3, a 48 px header band for the labels.
- **`architecture-diagram` component**: draws tier boxes, boundary, lines, chevrons and markers
  in SVG; tiles as `<button aria-pressed>` (accessible name "Backend API, ASP.NET Core,
  Preferred, potential skill gap"); people and externals as plain elements. Key row under it.
- **`architecture-flow-list`** (new, presentational) replaces the Connections list: numbered
  steps plus the toggle "People and external systems (2 people, 2 external systems)" with their
  descriptions.
- **`architecture-tooling`** (new, presentational): inputs `items` (delivery nodes joined with
  their choices), `highlightedId`; output `selected(id)`. Groups in the order above; each item a
  32 px tile, technology, "Gap · layer" or layer, origin icon.
- **Tokens**: the `--color-diagram-*` set in
  [design-system.md](../ux/design-system.md). The `--color-c4-*` fills stay for the sequence
  diagram; the revision 3 mark tokens and `--shadow-c4-node` go once unused.

### 13.3 Contract change

`DiagramNodeResponse` gains `DeliveryGroup?: string` (`SourceAndCiCd`, `Testing`,
`HostingAndOps`, `Security`, `OtherTooling`), null for every non-Delivery node. Additive; the
Angular model gets `deliveryGroup?: DeliveryGroup`.

### 13.4 Tests

- C#: `BandOf` puts Queue in Services; `DeliveryGroupClassifier` per keyword and for each of
  the 20 fixture layers (grouping as in the preview); builder sets `DeliveryGroup` only on
  Delivery nodes; API contract test for the new field.
- `logoFor`: exact, alias, longest whole word ("Ionic with Angular" → ionic, ".NET Worker
  Service" → dotnet, "GitHub Releases" → github), fallback by kind and by group; every table
  entry has source, version and licence; low-contrast hex falls back to the text colour.
- `toElkGraph`: partitions by band, delivery excluded, no edge labels, model order.
- Fixture spec (real ELK): AC11, AC13, AC16 (tier x ranges disjoint, equal heights), AC17
  (markers do not overlap each other or tiles); the canvas may exceed the page width and is
  scrolled inside its own region (§13.7).
- Components: tile button per container with the accessible name; Enter selects; gap pill;
  origin badge title; flow list rows; tooling groups and `selected`; loading and error states.
- Layout audit (ADR 0036) on the Blueprint tab at 1280 and 1920, both themes.

### 13.5 Work breakdown (one developer brief; each step ships its tests)

1. [developer · add-use-case, write-backend-tests] Queue band move; `DeliveryGroupClassifier`;
   `DeliveryGroup` on the DTO and the Angular model.
2. [developer · build-ui-component] **Spike, gate** (after EPL-2.0 approval): `npm install
   elkjs@0.12.2 --save-exact`; `toElkGraph`, `toScene`, fixture spec. Tune spacing only. If AC11
   or AC17 fail, stop and report (fallback dagre, ADR 0069).
3. [developer · build-ui-component] `tech-logos.ts` from simple-icons 16.41.0 and the official
   Azure icon download (after the bundling answer), `logoFor` and its spec.
4. [developer · build-ui-component] Component redraw, `architecture-flow-list`,
   `architecture-tooling`, page placement (tooling below the diagram, or beside it at wide
   widths; see §13.7), tokens.
5. [developer · write-frontend-tests] Delete router files and unused C4 mark tokens; lint, tests,
   build (lazy chunk), layout audit.
6. [developer · update-codebase-tour] Tour entry for the diagram folder and the logo table.

### 13.6 Open questions and risks

- **Decided**: `elkjs` under EPL-2.0 approved, lazy chunk loaded only when the diagram opens.
- **Decided**: official Azure architecture icons are bundled (vendored in `tech-logos.ts`); replace
  with generic icons if Microsoft objects. Other brands simple-icons; unknown get a generic icon.
- **Decided**: Queue moves from Data to Application (gate 1, ADR 0069 accepted).
- **Decided**: tooling groups use `DeliveryGroup`, set by a deterministic C# `DeliveryGroupClassifier`.
- **Gap**: Azure App Configuration and the current Entra ID art are not in the mirror; take them
  from the official V25 download. k6 and PostgreSQL hex values to confirm from simple-icons.
- **Risk**: a wide diagram scrolls inside its own region; the flow list is the text
  alternative. ELK upgrades can move pixels; tests assert properties.

### 13.7 Post-review UI changes (user, 2026-12-17)

1. "External sources" is now **"References"**: native `<details>`/`<summary>`, collapsed by
   default. The collapsed summary reads "References · 4 pages cited", "· no pages cited" or
   "· source unavailable".
2. "Built and run with (n)" is now **"Delivery tooling (n)"**: collapsible, collapsed by default.
3. "Solution view" (the diagram section) is collapsible, open by default.
4. The choices table has its own visible heading **"Technology choices (n)"**, same level as
   "Solution view".
5. The 944 px cap is gone. ELK spacing is larger for readability; the diagram scrolls
   horizontally inside its own keyboard-focusable region and the page never scrolls sideways.
   Tooling sits below the diagram, or beside it at wide widths (developer decides).
