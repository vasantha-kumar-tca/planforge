# 0069. ELK layered layout and cloud reference style for the C4 container diagram

- **Status**: Accepted (2026-12-16; revision 5 approved at gate 1, see "Gate 1 decisions")
- **Date**: 2026-12-16
- **Supersedes in part**: [ADR 0067](0067-hand-built-c4-container-diagram-with-banded-layout.md):
  the browser layout and routing (fixed bands as pixel rows, the grid A* router, label nudging),
  the text-card look and the "ELK and dagre rejected" reasoning. Still standing from 0067:
  structure, kinds and step numbers in C#, an HTML `<button>` per container, the Delivery
  classification.

## Context

Four rounds of the Blueprint "Solution view" were rejected. Revisions 2 and 3 (built) are about
2,400 px tall with arrows that hug cards. Revision 4 (ELK, top-down, inline labels; preview only)
fixed the geometry, but the user rejected all of them for the same reason: they read as uniform
blue text boxes. The user chose the **cloud architecture reference style** of the Azure and AWS
Architecture Centers: a large product logo with the name under it, nested tier boxes, little
text, numbered steps explained in a list. Research and sources:
[c4-diagram-rendering.md §5-§6](../ux/research/c4-diagram-rendering.md).

Two questions follow. Is a layout engine still needed when the style puts nodes into tier
columns? Where do logos come from, under which licence, and who picks them?

Forces that still hold: same blueprint, same picture; each container is a keyboard `<button>`;
origin and gap stay readable without colour; the Connections list (now "Flow") is the text
alternative; the deck (item C) needs the same model; fit the 1280 px content area (about 940 px).

## Decision

### Layout: ELK layered, left to right, one partition per tier

We keep **ELK layered** (`elkjs` 0.12.2, lazy chunk) and change its job.

- **Tiers come from C# bands.** People → partition 0, Front ("Clients") → 1, Services
  ("Application") → 2, Data → 3, External → 4. `ArchitectureViewBuilder.BandOf` moves
  `ContainerKind.Queue` from Data to Services: a queue carries events between application parts,
  and in Data it forces "Messaging → worker" arrows to run backwards.
- **Options:** `elk.algorithm=layered`, `elk.direction=RIGHT`,
  `elk.partitioning.activate=true` (node property `elk.partitioning.partition`),
  `elk.edgeRouting=ORTHOGONAL`, `elk.layered.considerModelOrder.strategy=NODES_AND_EDGES`,
  `elk.layered.cycleBreaking.strategy=GREEDY_MODEL_ORDER`, `elk.randomSeed=1`,
  `elk.spacing.nodeNode=48`, `elk.layered.spacing.nodeNodeBetweenLayers=56`,
  `elk.spacing.edgeNode=16`, `elk.spacing.edgeEdge=24` (room for a 20 px step marker).
- **Nodes are the 64 px logo tile only.** Name, technology and gap pill are an outside node label
  (`elk.nodeLabels.placement="OUTSIDE V_BOTTOM H_CENTER"`, width 96, measured height), so arrows
  attach to the icon, as in the reference diagrams. **No edge labels**: each edge gets a step
  marker that TS places at the midpoint of the edge's longest segment.
- **Groups are drawn, not laid out.** The graph is flat. `toScene` draws each tier box as the
  bounding box of its partition plus 12 px, all tiers the same height, and the "Proposed
  solution" boundary around partitions 1-3; a 48 px header band holds the labels. Partitions
  keep tier x ranges apart, so boxes never overlap.

Why not a hand-written tier-column layout in TS: putting nodes in columns is easy, but deciding
the column inside a tier (Messaging before Notifications), the row order that avoids crossings
and the orthogonal routes that miss other tiles is the layered-layout problem our A* router
already failed at. The cloud style removes inline edge labels, the riskiest part of revision 4.
Fallback if EPL-2.0 is refused: `@dagrejs/dagre` (MIT) with `rankdir=LR` and straight
polylines, which this style tolerates; dagre has no partitions, so tiers come from rank
constraints we enforce by post-sorting, and the spike measures crossings.

### Logos: a vendored, curated table, chosen by C#-independent TS lookup

- **Source:** a single TS file `tech-logos.ts` in the diagram folder holds about 40 entries:
  brand marks from **simple-icons** 16.41.0 (path data and hex) and Azure service icons from the
  **Microsoft Azure architecture icon set** (official V25 download). Each entry records source,
  version, licence and the original file name. No npm package.
- **Lookup is deterministic** (never the LLM): normalise the technology (lower case, punctuation
  to spaces), exact match on a key or alias, else the longest key found as whole words (leftmost
  wins: "Ionic with Angular" → Ionic, "OpenAPI with Swagger UI" → Swagger), else a generic
  outline icon by `ContainerKind` or delivery group. A logo whose brand colour has less than 2:1
  contrast with the tile is drawn in the text colour (Swagger, Vitest); the name next to it is
  the information, the logo is decoration (`aria-hidden`).
- **Tiles are light in both themes** (white, dark theme `#f4f3f8`) so brand colours keep their
  meaning; Microsoft's terms forbid recolouring Azure icons.

```
Package: simple-icons (npm) 16.41.0   Verdict: AVOID (vendor a curated subset instead)
Need / alternatives: about 25 brand marks today. The package ships 3,300+ icons (about 4 MB
  unpacked) and changes slugs between majors. Copying the path data we need keeps the bundle
  small and the list reviewable.
Licence: CC0-1.0 for the SVG data. Trademarks stay with their owners; the project's disclaimer
  says use must follow each brand's guidelines. Our use is nominative (naming the technology the
  plan proposes), the mark unmodified next to its name.
Maintenance: very active, releases every week or two; we refresh the vendored table by hand.
Compatibility: plain SVG path data, no runtime code.
Allowed in: src/web, architecture-diagram folder only.
Conditions: file header per entry (source, version, licence); a spec checks every entry has one.

Asset set: Microsoft Azure architecture icons (V25)   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: Azure services are not in simple-icons (Microsoft brands were removed).
Licence: Microsoft terms allow the icons "in architectural diagrams, training materials, or
  documentation"; do not crop, flip, rotate or distort them; show the product name near the
  icon. Shipping them inside an application bundle is not stated either way.
Allowed in: src/web, architecture-diagram folder only.
Conditions: the user approves bundling; if refused, Azure services use the generic kind icon
  (the preview shows both kinds of fallback).

AWS architecture icons: not vendored now (no AWS technology in the fixtures; terms cover
  diagrams and presentations, not apps). Devicon (MIT) not used: fewer services, same trademark
  limits.
```

elkjs evaluation (unchanged from revision 4): EPL-2.0 OR GPL-3.0-or-later, weak copyleft used
unmodified; about 420 KB gzip as a lazy chunk on the Blueprint tab; no dependencies; plain JS
with TS types. Verdict ADOPT WITH CONDITIONS: the user approves EPL-2.0, dynamic import only,
exact pin, option table kept here.

## Gate 1 decisions (user, 2026-12-16, final)

1. **Design approved as previewed** ([architecture-diagram-v5.html](../ux/visual-directions/architecture-diagram-v5.html)).
   `ContainerKind.Queue` moves from the Data tier to the Application tier. A new nullable
   `DeliveryGroup` field on `DiagramNodeResponse` groups delivery choices, decided by a
   deterministic C# `DeliveryGroupClassifier` (not one flat list, not the LLM).
2. **elkjs (EPL-2.0) approved**, loaded only by dynamic import when the diagram opens; exact pin
   kept. The dagre fallback stays documented but is not needed unless the spike fails.
3. **Official Azure architecture icons are bundled** as vendored, curated SVGs in
   `tech-logos.ts`. Basis: the app draws architecture diagrams, which Microsoft's icon terms
   permit. If Microsoft objects, replace them with the generic icon per kind. Other brands use
   simple-icons (CC0); unknown technologies get a generic icon per kind. This resolves the
   "Azure icons: conditions" and elkjs "user approves" conditions above.

## Alternatives considered

- **Keep revision 4's look (text cards, top-down, inline labels)**: geometry was fine, the user
  rejected the look.
- **Tier columns in TS without an engine**: see above; re-creates the router problem.
- **@dagrejs/dagre (MIT)**: kept as the fallback.
- **MSAGL in .NET, Mermaid, LikeC4, D2, Cytoscape**: rejected in revision 4 for losing the
  `<button>` layer and tokens or for known label and padding faults; unchanged.
- **npm `simple-icons`, Devicon, an icon font, logos fetched at runtime**: larger, network
  dependent or fewer services; a curated table is smaller and reviewable.
- **The LLM names the logo**: not deterministic and not checkable; rejected (golden rule 3).

## Consequences

- Positive: the diagram looks like the reference diagrams people already know; colour comes
  from the logos, the chrome stays neutral. The canvas for the audit fixture is about
  936 × 784 px. About 900 lines of router code are removed.
- Negative: an EPL-2.0 lazy chunk, a hand-maintained logo table, and a licence question on
  bundling Azure icons. Unknown technologies show a generic icon. Layout is async (a short
  "Arranging diagram" state).
- C#: Queue moves to the Services band (one line plus a test). A new
  `DeliveryGroupClassifier` and a nullable `DeliveryGroup` on `DiagramNodeResponse` group the
  tooling list (additive DTO change).
- Later: item C reuses the option table and the logo table.
- Enforcement: review checks the `elkjs` pin and dynamic import, the logo table headers, and
  specs for `toElkGraph`, `toScene`, `logoFor` and the fixture properties (no edge through a
  tile, markers do not overlap, deterministic scene).
