# 0067. Hand-built C4 container diagram with a banded layout

- **Status**: Superseded in part by [0069](0069-elk-layered-layout-for-the-c4-container-diagram.md)
  (browser layout and routing, and the "ELK and dagre rejected" reasoning; structure, steps,
  shapes, button layer and Delivery classification still stand)
- **Date**: 2026-12-16
- **Extends** (optional): [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md),
  [ADR 0040](0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md)

## Context

The Blueprint tab lists each technology choice as a table row. A delivery manager wants to see
the proposed solution as a C4 container diagram before approving it. The diagram shows a
person per user role, one container per choice (a database as a cylinder), external systems
in grey, a boundary around our parts and labelled arrows. Origin and skill gap must show as
badge plus text, never colour alone. A click or Enter on a container selects its row.

Forces:

- **Small and fixed**: at most 12 containers (`BlueprintVerifier.MaxChoices`), a few people and
  external systems. No zoom, pan, drag or editing.
- **Accessible**: each container is a keyboard target with a visible focus ring. It reuses
  `rm-origin-tag` and `rm-potential-gap-badge` and the design tokens. The table stays as the
  text alternative.
- **Deterministic**: the same blueprint draws the same picture. A demo cannot depend on a
  layout engine's random tie-breaks.
- **Reusable**: item B adds a "Functional flow" view next to this one, and item C puts
  diagrams in the PowerPoint deck. Both need the node and edge model, not browser pixels.
- **Precedent**: the plan charts are plain SVG with no chart package (ADR 0040). Application
  computes the data and the browser only draws it.

## Decision

We draw the diagram by hand: an SVG layer for shapes, the boundary and arrows, and an HTML
layer on top. In the HTML layer each container is a real `<button>` holding the existing
shared chips. We add no npm or NuGet package.

The layout is split in two:

1. **Structure in C#.** `ArchitectureViewBuilder` in `PlanForge.Application`
   (`Helpers/Planning/`) turns the stored `TechBlueprint` and its `SystemContext` into
   `ArchitectureViewResponse` nodes and relationships. It puts each node in a fixed band:
   People, Front (web and mobile apps), Services (APIs, services, other), Data (database,
   queue, file storage), External. It orders the nodes inside each band by the mean position
   of their neighbours in earlier bands, with ties broken by name. This is a one-pass
   barycentre ordering that a newcomer can read in one method and unit-test.
2. **Pixels in the browser.** A pure TypeScript function, `architecture-layout.ts`, turns
   bands and orders into coordinates. Nodes have a fixed size and a band wraps after 4
   nodes. The boundary is drawn around Front, Services and Data, with people above it and
   external systems in a column on the right. Arrows are straight, clipped to the box edges,
   and carry a label at the midpoint on a surface background.

The persons, external systems and relationships come from the LLM. C# keeps only what it can
verify. This is described in the plan and follows golden rule 3.

## Alternatives considered

- **Mermaid (C4 diagrams)**: it has the notation, but its C4 support is marked experimental
  and its layout gives little control. It renders a whole SVG from text, so containers are
  not focusable buttons and our chips and tokens cannot be reused inside them. It adds about
  1 MB to the bundle, lazily loaded, and needs its `securityLevel` set so that
  model-written labels cannot inject markup. It also cannot be reused by the deck, which
  renders Open XML.
- **dagre or ELK (elkjs) for layout, with our own drawing**: they give better edge routing on
  dense graphs. But this is a new dependency for at most about 26 nodes, ELK is large, dagre
  is barely maintained, and the result is still only coordinates for us to draw. Fixed C4
  bands already give a readable layering.
- **JointJS, Cytoscape.js or GoJS**: these are full diagram editors with their own rendering
  and interaction models. That is far more than a static view needs, and GoJS is commercial.
- **Layout fully in C# (pixel coordinates in the DTO)**: one less browser function, but it
  ties the API to screen sizes and font metrics. The deck would need different pixels anyway.

## Consequences

- Positive: no dependency, and the diagram is fully keyboard accessible with the same chips
  as the table. Banding and ordering are deterministic and unit-tested. The view model
  (nodes, bands, orders, relationships) can be reused by item C's deck slide and is
  independent of item B's functional view.
- Negative: straight arrows can cross or overlap their labels on dense diagrams. We accept
  this for at most 12 containers. A simple label nudge handles the common case, and the
  "Connections" list under the diagram is the full text alternative. A much bigger diagram
  would need this ADR revisited (a layout library).
- Negative: if item C needs the banding inside the Presentation add-on, which references only
  Abstractions, then the builder must move into the agents library or the host must pass the
  view in. That is decided in item C.
- Enforcement: the review checks that `package.json` and the `*.csproj` files gain no diagram
  package, that `ArchitectureViewBuilder` has unit tests for banding and ordering, and that
  the layout audit (ADR 0036) passes on the Blueprint tab.

## Revision 2 (2026-12-16, before acceptance)

After seeing the built diagram, the user asked for the quality of an engineering explainer
diagram: C4 shapes, an icon per kind, C4 colours with depth, right-angled arrows, and numbered
steps. Preview: [architecture-diagram-v2.html](../ux/visual-directions/architecture-diagram-v2.html).

Decision changes (the split between C# structure and browser pixels stays):

- **Shapes per `ContainerKind`**: a person is a head and a rounded body; a web or mobile app has a
  browser bar; a database or cache is a cylinder; a queue is a horizontal pipe; anything else is a
  rounded box. Externals are grey boxes. Shapes are SVG paths drawn by the same layer; the
  `<button>` above each container keeps the text and chips, padded clear of the bar or rim.
- **Orthogonal routing, hand-built.** `architecture-layout.ts` routes each arrow with right
  angles through fixed channels: the gaps between band rows, the boundary's inner padding and one
  lane between the boundary and the external column. Lanes inside a channel are ordered by step
  number, so the routes are deterministic. Corners are rounded, arrowheads are 10 px, and the label
  sits in a pill on the longest segment, nudged along it when it hits another pill.
- **Step order in C#.** `ArchitectureViewBuilder` numbers the relationships: a breadth-first walk
  from the people (by band order), each node's outgoing arrows sorted by target band, target order
  and label; arrows not reached come last in band order. The number is a DTO field (`Step`), so the
  Connections list, the pills and a later deck slide read the same order.
- `ContainerKind` gains `Cache` and `Identity`, appended so stored values do not shift.

**ELK and dagre were reconsidered and rejected again.** The fixed C4 bands leave only a few
routing cases (straight down, dog-leg through a channel, out to the external column), which fit a
~150-line pure function with unit tests. elkjs is about 1.4 MB, EPL-2.0, asynchronous (a worker
in practice), and still returns only coordinates for us to draw; dagre does not route
orthogonally. No package is added, so no dependency evaluation is needed.

## Revision 3 (2026-12-16, before acceptance)

Built and shown to the user, two decisions changed:

- **Grid A* router replaces the lane and port router.** The fixed lanes could not keep arrows
  off cards once rows wrapped and a tooling panel was added. `architecture-layout.ts` now hands
  the cards and closed areas to an 8 px occupancy grid; `GridRouter` (A* with a small
  `PriorityQueue`) leaves and enters a card straight for two cells, and charges for bends,
  shared edges, crossings and reused ports. Arrows are routed in step order, so earlier steps get
  straighter lines. `architecture-lanes.ts` and `architecture-ports.ts` are removed. It is still
  our own code and still adds no package, so the "ELK and dagre rejected" reasoning stands: the
  graph is at most about 26 nodes and the result is only coordinates. Same view, same pixels.
- **One box per choice, tooling outside the boundary.** The user decided that every choice keeps
  its own box, but tooling and delivery choices (testing, CI/CD, hosting, monitoring, source
  control, build) are not runtime parts of the solution. `DeliveryLayerClassifier`
  (`Helpers/Planning/`, pure) puts them in a sixth band, `Delivery`, drawn as a panel "Delivery
  and operations" below the boundary. They have no arrows (arrows that touch one are dropped)
  and stay selectable. Legacy blueprints without a `Context` keep the old bands. The rule is
  keyword-based on the layer name for `Service` and `Api`; the kind decides for the rest.

Fit: container cards 208 × 192 px, minimum scale 0.8, canvas text `--font-size-md` (15 px, 12 px
at minimum scale). A 0.75 scale failed layout audit check C8 (at most 4 font sizes).

Known limitation, accepted for now: routes still hug cards, some label pills sit away from their
line, and the layout is two columns and tall. A follow-up
item polishes routing and layout; this ADR is revisited only if that needs a layout library.

Further consequences: the router has more code than straight lines and its cases need tests
(straight, dog-leg, external lane, label nudge). Very dense diagrams can still share a lane; the
step numbers and the Connections list keep them readable. New C4 colour tokens are recorded in
`docs/ux/design-system.md`.
