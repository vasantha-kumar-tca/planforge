# Research: how to render the C4 container diagram

Date: 2026-12-16. Question: three hand-built versions of the Blueprint "Solution view" came out
tall (about 2,400 px), with arrows hugging cards, crossing, and label pills floating away from
their lines. What do good tools do, which layout engine fits an Angular 22 app (and later a .NET
PowerPoint export), and where should layout run? Decision: [ADR 0069](../../adr/0069-elk-layered-layout-for-the-c4-container-diagram.md).
Preview built on the audit fixture: [architecture-diagram-v4.html](../visual-directions/architecture-diagram-v4.html).

## 1. Conventions found in good C4 tools

| Source | What it does that makes the picture readable |
|---|---|
| C4 model notation [1] | Every diagram has a title and a key (legend). Each element shows its type, a description and the technology. Relationships are one-way with a specific label ("Reads and writes", not "Uses") and the technology or protocol. Colour is consistent and never the only signal. |
| Structurizr [2] | Auto-layout through Graphviz or Dagre: you set rank direction (top-down by default), rank separation and node separation, and the engine does ranks, order and routing. The docs say Dagre is "not perfect" with nested boundaries. |
| C4-PlantUML [3] | Graphviz layout with direction macros (`LAYOUT_TOP_DOWN`, `LAYOUT_LEFT_RIGHT`, `LAYOUT_LANDSCAPE`), `LAYOUT_WITH_LEGEND`, and `Rel_D/Rel_R` or `Lay_*` hints. The guidance is to use layout hints sparingly and let the engine decide. |
| Mermaid C4 [4] | Marked experimental. No automatic layout: shapes are placed in statement order, `c4ShapeInRow` (default 4) and `c4BoundaryInRow` (default 2). No legend or sprites. In practice it gets messy beyond a handful of relationships. |
| LikeC4 [5] | Model as code; layout with Graphviz compiled to WebAssembly (`@likec4/layouts`). The interactive view is React and XY Flow, so it is not usable in Angular as is. |
| D2 [6] | Layout engines are pluggable: dagre by default, ELK bundled and described as "more mature, better maintained"; TALA (orthogonal, designed for software architecture) is paid. |
| IcePanel, draw.io C4 shapes | Hand-placed. IcePanel deliberately limits formatting so all diagrams look alike: same card, same colours, labels on the line. |
| Explainer diagrams (ByteByteGo style) and the CloudForge style guide [7] | Follow the request path in one direction; one icon per kind; a legend; connector labels sit on the line and never overlap the stroke; more than about 4 parts per tier means a second row. |

What the good results share:

- **One flow direction, layered.** Persons on top, then front ends, back ends, data; external
  systems to the side. Each layer is a rank; nodes in a rank share a centre line.
- **Orthogonal or straight edges, routed by an engine.** Edges leave and enter on the facing
  side, keep a fixed gap from nodes, and use channels between ranks.
- **Labels belong to the edge.** The label is centred on its own segment (ELK "inline" labels,
  Graphviz `label` on the edge), and the engine makes room for it between ranks.
- **Compact cards of one size.** Name, `[Type: Technology]`, one short description. Detail lives
  in a table or side panel.
- **Boundary as a real group.** The system boundary is a compound node the engine lays out
  around its children; edges cross it once.

## 2. Options compared

| Option | Layout quality for C4 | Licence | Size (lazy chunk) | Angular fit / a11y | Deck (.NET) reuse | Verdict |
|---|---|---|---|---|---|---|
| **ELK.js 0.12.2** (layered) [8][9] | Best: Sugiyama layers, crossing minimisation, orthogonal routing, inline edge labels as dummy nodes, compound nodes with `INCLUDE_CHILDREN`, fixed seed | EPL-2.0 OR GPL-3.0 | ~1.4 MB min, ~420 KB gzip [10]; no dependencies | Returns coordinates only: we keep our SVG and `<button>` layer | Same option table can run in Node or a JS engine; no .NET port | **Adopt with conditions** |
| @dagrejs/dagre | Good ranks and order; no orthogonal routing, no compound edges, labels approximate | MIT | ~30 KB gzip | Coordinates only | Port exists in JS only | Fallback if EPL is refused |
| Mermaid C4 [4] | No auto-layout for C4; statement order | MIT | ~1 MB | Renders its own SVG; no buttons, no tokens | No | Avoid |
| LikeC4 [5] | Good (Graphviz) | MIT | Graphviz wasm + React | React only | Its CLI exports PNG | Avoid (React) |
| D2 wasm [6] | Good with ELK; TALA paid | MPL-2.0 | Several MB wasm | Renders its own SVG | CLI only | Avoid |
| Graphviz wasm (@hpcc-js/wasm) | Good ranks; `splines=ortho` ignores ports and edge labels [11] | Apache-2.0 | ~1 MB wasm | Coordinates via JSON output | Graphviz native exists | Avoid (ortho labels) |
| @swimlane/ngx-graph | dagre inside; Angular components | MIT | dagre + d3 | Its own rendering; peers lag Angular | No | Avoid |
| Cytoscape.js / JointJS core | Editors; layouts via ELK/dagre plug-ins anyway | MIT / MPL-2.0 | 300-500 KB | Canvas or own DOM, heavy | No | Avoid |
| MSAGL (.NET, NuGet `Msagl` 1.2.1) [12] | Sugiyama + rectilinear routing in C#; known issues: edge padding ignored (edges bend close to nodes), labels in subgraphs misplaced [13] | MIT | server side | Would put pixels in the DTO | Native .NET | Avoid: the two known issues are our two complaints |
| Keep hand-built (grid A* router) | What we have: tall, hugging edges, floating labels | ours | 0 | Full control | Port needed | Replace |

## 3. Where layout runs

- **Web: in the browser, lazily.** The diagram component imports `elkjs/lib/elk.bundled.js` with
  a dynamic `import()` the first time it shows, so the chunk loads only on the Blueprint tab.
  Layout is asynchronous (a Promise) and takes milliseconds for 30 nodes; a worker is not needed.
- **Structure stays in C#.** `ArchitectureViewBuilder` keeps deciding bands, order and step
  numbers. ELK receives them as model order, so the same blueprint gives the same picture
  (fixed `randomSeed`, `considerModelOrder`).
- **Deck (item C): decided there.** The slide has its own size, so it needs its own layout run
  anyway. The ELK option table lives in one place (ADR 0069) so a Node sidecar or a JS engine
  host in .NET can apply it. A C# port does not exist; MSAGL is the native fallback with known
  label problems.

## 4. Recommendation

Use ELK layered for layout and keep drawing with our own SVG and HTML buttons. Direction DOWN,
one rank per band, the boundary as a compound node, external systems outside it on the right,
orthogonal edges with inline centred labels, fixed node sizes (card 200 × 140). Move the
20 delivery and operations choices out of the canvas into an HTML list: a side rail on wide
screens and a list under the diagram at 1280. The fixture drops from about 2,400 px to
1,316 px tall and 928 px wide, which fits the 1280 content area at scale 1.

Revision 5 keeps ELK but changes the look after the user rejected text cards (§5-§6).

## 5. Cloud reference diagram conventions (revision 5)

The user chose the style of the Azure and AWS Architecture Centers. Studied: Azure "Basic web
application" [15], "Microservices architecture on AKS" [16], "Baseline highly available
zone-redundant web application" [17], the Well-Architected guidance on diagrams [18], AWS
reference architecture diagrams and the Security Reference Architecture [19][20], and the AWS
three-tier whitepaper [21]. What they share, with the value we adopt:

| Convention seen | What we adopt |
|---|---|
| Each service is its **product icon, about 48-64 px**, with the name centred under it; no card or box around the icon | 64 px light tile, logo about 40 px, name 13 px semibold, technology 13 px muted, each at most 2 lines |
| **Group boxes** for tiers, subnets, regions: thin 1 px border, very light grey fill, the label at the **top-left with a small icon** | Tier boxes Clients / Application / Data; fill `--color-diagram-tier-fill`, 1 px border, label 13 px with a 15 px icon |
| The system's edge is a **dashed outline** (VNet, region, account) | "Proposed solution" dashed blue boundary around the three tiers |
| **Users on the left**, internet and third parties at the outer edge, flow **left to right** | Partition 0 people, 4 external systems; ELK direction RIGHT |
| **Thin dark-grey arrows**, mostly orthogonal, open arrowheads, **few or no labels** | 1.25 px `--color-diagram-line`, open chevron, no edge labels |
| **Numbered circles** on arrows, explained in a numbered "Workflow" list under the picture | 20 px dark step marker; visible "Flow" list, which is also the text alternative |
| **White background, restraint**: colour comes from the logos; chrome is grey | Neutral greys and one blue for the boundary; brand colour only inside tiles |
| Externals drawn plainly, often a generic globe or third-party box | Grey dashed tile with a globe glyph and "External system" |
| Microsoft asks to keep the product name near its icon [22] | Name always under the logo |

Status that cloud diagrams do not have (origin, skill gap) stays compact: a 22 px origin badge at
the tile's top-right (icon, accessible name and tooltip; the Key explains the icons) and a text
pill "Gap" under the name. Full detail stays in the blueprint table. Responsibility text and the
docs count leave the canvas (they are in the table and the details panel).

## 6. Logo sources and licences

| Source | Licence and terms | Covers | Verdict |
|---|---|---|---|
| simple-icons 16.41.0 [23][24] | SVG data CC0-1.0. The disclaimer says the icons are trademarks of their owners and use must follow each brand's guidelines | 3,300+ brands: Angular, Ionic, .NET, PostgreSQL, Redis, RabbitMQ, GitHub, GitHub Actions, Nx, Vitest, k6, OpenTelemetry, Dependabot, Swagger, SonarQube Cloud. Not Microsoft or AWS services, Playwright, Bicep, CodeQL | Use: vendor the paths we need |
| Azure architecture icons [22] (preview copy from a public mirror [25]) | Microsoft allows use "in architectural diagrams, training materials, or documentation"; no cropping, flipping, rotating or distorting; keep the name near the icon. Shipping inside an app is not addressed | Every Azure service | Use with user approval for bundling |
| AWS architecture icons [26] | For diagrams, whitepapers and presentations; app use not addressed | AWS services | Not now; same approval question if needed |
| Devicon | MIT code, trademarks still apply | Languages and tools, few cloud services | Not used |
| Generic outline icons (Lucide, ISC, already used in v4) | Permissive | One per `ContainerKind` and per delivery group | Fallback for unknown technologies |

Decision (ADR 0069): one vendored TS table, no npm package; each entry carries source, version
and licence. Lookup is deterministic: normalise the technology, exact key or alias, else the
longest whole-word key (leftmost wins), else the kind or group fallback. The LLM never picks a
logo. Brand colours under 2:1 contrast on the tile (Swagger `#85EA2D`, Vitest `#00FF74`) are drawn
in the text colour; the logo is decoration next to the visible name. Tiles stay light in the
dark theme so brand colours and the un-recoloured Azure icons keep working. Not verified against
the package data: the hex values for k6 (`7D64FF`) and PostgreSQL (`4169E1`); the developer
copies them from `simple-icons.json` when vendoring.

## Sources

1. C4 model, notation: https://c4model.com/diagrams/notation
2. Structurizr automatic layout: https://docs.structurizr.com/ui/diagrams/automatic-layout and
   https://structurizr.com/static/javadoc/com/structurizr/view/AutomaticLayout.html
3. C4-PlantUML layout options: https://github.com/plantuml-stdlib/C4-PlantUML/blob/master/LayoutOptions.md
4. Mermaid C4 diagrams: https://mermaid.js.org/syntax/c4.html
5. LikeC4 layouts: https://www.npmjs.com/package/@likec4/layouts
6. D2 layout engines: https://d2lang.com/tour/layouts and https://github.com/terrastruct/d2
7. CloudForge diagram style guide: https://cloudforge-docs.pages.dev/docs/DIAGRAM_STYLE_GUIDE
8. ELK Layered reference: https://eclipse.dev/elk/reference/algorithms/org-eclipse-elk-layered.html
   and the 2025 layered overview https://eclipse.dev/elk/blog/posts/2025/25-08-21-layered.html
9. elkjs repository and releases: https://github.com/kieler/elkjs ; package metadata
   https://cdn.jsdelivr.net/npm/elkjs@0.12.2/package.json
10. elkjs size and downloads: https://depscope.dev/pkg/npm/elkjs
11. Graphviz forum on `splines=ortho` and labels: https://forum.graphviz.org/
12. MSAGL on NuGet: https://www.nuget.org/packages/Msagl
13. JointJS notes on MSAGL layout: https://docs.jointjs.com/learn/features/automatic-layouts/msagl
14. Edge label placement in layered layout (Kiel): https://rtsys.informatik.uni-kiel.de/~biblio/downloads/papers/diagrams18cds.pdf
15. Azure, Basic web application: https://learn.microsoft.com/en-us/azure/architecture/web-apps/app-service/architectures/basic-web-app
    and its diagram https://learn.microsoft.com/en-us/azure/architecture/web-apps/app-service/_images/basic-app-service-architecture-flow.svg
16. Azure, Microservices on AKS: https://learn.microsoft.com/en-us/azure/architecture/reference-architectures/containers/aks-microservices/aks-microservices
    and https://learn.microsoft.com/en-us/azure/architecture/reference-architectures/containers/aks-microservices/images/microservices-architecture.svg
17. Azure, Baseline zone-redundant web app: https://learn.microsoft.com/en-us/azure/architecture/web-apps/app-service/architectures/baseline-zone-redundant
    and https://learn.microsoft.com/en-us/azure/architecture/web-apps/app-service/_images/baseline-app-service-network-architecture.svg
18. Azure Well-Architected, architecture diagrams: https://learn.microsoft.com/en-us/azure/well-architected/architect-role/design-diagrams
19. AWS reference architecture diagrams: https://docs.aws.amazon.com/reference-architecture-diagrams/
20. AWS Security Reference Architecture: https://docs.aws.amazon.com/prescriptive-guidance/latest/security-reference-architecture/architecture.html
21. AWS three-tier overview: https://docs.aws.amazon.com/whitepapers/latest/serverless-multi-tier-architectures-api-gateway-lambda/three-tier-architecture-overview.html
22. Azure architecture icons and terms: https://learn.microsoft.com/en-us/azure/architecture/icons/
23. simple-icons disclaimer: https://github.com/simple-icons/simple-icons/blob/develop/DISCLAIMER.md
24. simple-icons package and icons: https://cdn.jsdelivr.net/npm/simple-icons@16.41.0/icons/ and
    https://cdn.jsdelivr.net/npm/simple-icons/package.json
25. Mirror of the Azure icon set used for the preview: https://github.com/benc-uk/icon-collection
26. AWS architecture icons and terms: https://aws.amazon.com/architecture/icons/
