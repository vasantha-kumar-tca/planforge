# UX spec: Blueprint Flows view (UML sequence diagrams)

Plan: [flow-sequence-diagrams.md](../plans/flow-sequence-diagrams.md). Decision:
[ADR 0070](../adr/0070-sequence-flows-in-the-blueprint-verified-in-csharp.md). Preview:
[flow-sequence-v1.html](visual-directions/flow-sequence-v1.html). Replaces item B ("Functional
flow", an activity diagram with swimlanes) in [architecture-diagram.md](architecture-diagram.md).

## 1. User and goal

**Who:** the person reviewing a blueprint before approval (the same user as the Blueprint tab;
no new role). **Goal:** check that the proposed parts can carry each key journey the
requirements describe ("can a customer place an order with these parts?"), then find a part in
the choices to discuss or swap it.

**Entry:** Blueprint tab → view switch "Flows (n)". **Exit:** a participant header → the matching
choices row; or back to "Architecture".

## 2. Screen map

```
Blueprint tab
 ├─ Diagram view: [ Architecture | Flows (5) ]      rm-segmented-control (shared)
 │   ├─ Architecture → rm-architecture-diagram     (owned by docs/plans/architecture-diagram.md)
 │   └─ Flows        → rm-flows-panel
 │        ├─ rm-flow-picker            one button per flow
 │        ├─ rm-flow-sequence-diagram  SVG + HTML header layer
 │        └─ rm-flow-steps-list        source quote + numbered steps (text alternative)
 └─ rm-blueprint-table (choices)       a container header reveals and highlights its row
```

The view switch sits above both diagrams and remembers nothing between visits: Architecture is
the default. The choice of flow resets to the first flow when the blueprint reloads.

## 3. Wireframe (1280 px, content about 944 px)

```
Blueprint
[ Architecture | Flows (5) ]

Key user flows found in the requirements
[|Customer signs in ] [▌Customer places an order ] [ Store manager updates stock ] [ ... ]
[ 5 steps          ] [▌9 steps                  ] [ 6 steps                     ]

Customer places an order                     Select a part of the solution to find it in the choices.
              ┌ Proposed solution ─────────────────────────────────────────┐
 [Customer ]  │ [Frontend] [Backend API] [Database] [Messaging]            │ [Payment gateway]
 [ Person  ]  │ [Angular ] [ASP.NET Core] [PostgreSQL] [RabbitMQ]          │ [External system]
     ┊     ┌──┴─────────── Flow 2 · Customer places an order ──────────────┴────────┐
     ┊        ┊          ┊                                                       ┊
     ❶─Submit order──▶   ┊                                                       ┊
     ┊        ❷──Send order──▶                                                   ┊
     ┊        ┊         ❸┐ Check stock and prices                                 ┊
     ┊        ┊          ◀┘                                                      ┊
     ┊        ┊          ❺────────────── Request card payment ─────────────────▶ ┊
     ┊        ┊          ◁- - - - - - - - - - Payment authorised - - - - - - - -❻
     ◁- - Show confirmation - -❾                                                 ┊
 ── Call   - -▷ Reply   ⮌ Self-call: a step inside one part   ❶ Step order

Steps
│ "A customer places an order ... confirmed on screen."  Requirements.pdf, p. 3
❶ Submit order              ❹ Save order                ❼ Publish order placed
  Customer to Frontend · call  Backend API to Database · call ...
```

From a 1520 px panel (about 1920 px screens) the panel has three columns: picker (232 px,
stacked buttons) · diagram · steps (360 px, one column). Below 1520 px the picker wraps on top
and the steps sit under the diagram in up to three columns that read downwards.

## 4. Components (pages smart, components dumb)

| Component | Inputs | Outputs | Notes |
|---|---|---|---|
| `blueprint-tab-page` (existing, smart) | store | | Adds the view switch; passes `loaded.flows`, `choices`, `swaps`, `highlightedLayer`. Handles `participantActivated` exactly like `containerActivated`. |
| `rm-flows-panel` (new, dumb) | `flows: FlowsView`, `choices`, `swaps`, `highlightedLayer` | `participantActivated(layer)` | Holds the selected flow index (local signal). Shows the empty states. |
| `rm-flow-picker` (new, dumb) | `flows`, `selectedIndex` | `selected(index)` | `<ul>` of `<button aria-pressed>`; name + "N steps". |
| `rm-flow-sequence-diagram` (new, dumb) | `flow`, `choices`, `swaps`, `highlightedLayer`, `flowNumber` | `participantActivated(layer)` | Layout from pure `sequence-layout.ts`; SVG `aria-hidden`; header layer in HTML. |
| `rm-flow-steps-list` (new, dumb) | `flow` | | `<ol>`, the text alternative; source quote on top. |

Technology on a container header is looked up from `choices` by `layer`, with pending `swaps`
applied, exactly as `rm-architecture-diagram` does; so a swap shows at once.

## 5. Diagram notation (matches the user's reference)

| Element | Drawing | Tokens |
|---|---|---|
| Participant header | 148 × 56 px box, name (md, semibold) and a second line: "Person" with a person icon, the technology, or "External system". | `--color-c4-person`, `--color-c4-container`, `--color-c4-external`, `--color-on-c4`, `--shadow-c4-node` |
| Our parts | Container columns are contiguous inside a dashed rounded boundary labelled "Proposed solution". | `--color-c4-boundary`, `--color-c4-boundary-fill` |
| Lifeline | 1 px dashed (5 5) vertical line from the header to the bottom. | `--color-text-muted` |
| Flow-title note | Folded-corner note spanning first to last lifeline: "Flow {n} · {name}". | `--color-surface-muted`, `--color-divider` |
| Call | Solid 1.5 px line, filled triangle head. | `--color-c4-arrow` |
| Reply | Dashed (6 4) line, open V head. | `--color-c4-arrow` |
| Self-call | Loop 44 × 22 px to the right of the lifeline, filled head back; label right of the loop. | `--color-c4-arrow` |
| Step number | 20 px filled circle 20 px from the start of the message, on the line (left of the lifeline for a self-call). Number in 12 px semibold. | `--color-text` fill, `--color-surface` text |
| Label | 13 px, centred above the message between the circle and the head; up to 2 lines at 176 px; a surface-coloured halo so lifelines never cross the text. | `--color-text`, `--color-surface` |

Line style and head shape tell Call from Reply; colour is never the signal. The legend under the
diagram repeats them in words.

**Layout (deterministic, `sequence-layout.ts`, pure, takes a `measure(text)` callback):** one
column per participant in DTO order; the centre-to-centre gap is the available width shared out,
clamped to 152-232 px; a message whose label does not fit between its circle and head widens the
last gap it spans. One row per step: label lines × 16 px + 32 px (self-call: loop or label height
+ 26 px). **Width:** six participants fit the 1280 px content area without scrolling (148 + 5 ×
152 + 24 = 932 px). From seven, the diagram scrolls horizontally inside its own region (the page
never scrolls sideways); the steps list stays fully readable.

## 6. States

| State | When (DTO) | Shows |
|---|---|---|
| Loading / error | page-level, as today | `rm-skeleton-rows` / `rm-error-state`; the view switch is hidden. |
| Made before flows | `flows.madeBeforeFlows` | Switch label "Flows". Panel: **No flows found in the requirements.** Hint: "This blueprint was made before flows. Start a new run to look for them." |
| None found | `flows.items` empty | Switch label "Flows (0)". **No flows found in the requirements.** Hint: "The requirements did not describe a user flow that could be checked against a quote." |
| Populated | ≥ 1 flow | Picker, diagram of the selected flow, steps list. First flow selected. |
| Participant selected | `highlightedLayer` equals a header's layer | 3 px primary ring around that header; the choices row is highlighted and scrolled into view (existing `revealRow`). |

## 7. Keyboard and focus order

1. View switch (Architecture, Flows): Tab to each button, Enter/Space selects.
2. Flow picker buttons, in list order; Enter/Space selects; `aria-pressed` reports the choice.
   Focus stays on the button; the diagram heading text updates (`aria-live="polite"` on the
   diagram heading only).
3. Diagram scroll region (`tabindex="0"`, `role="region"`, labelled by the flow name) when it
   overflows, so arrow keys scroll it.
4. Container header buttons, left to right. Enter/Space → `participantActivated(layer)`: the
   page highlights the layer and reveals the table row (focus stays on the header). Person and
   external headers are not focusable: they have no row.
5. Steps list (read, no controls), then the choices table.

Accessible name of a container header: "{Layer}, {Technology}. Find in choices". The SVG is
`aria-hidden`; the `<ol>` is the text alternative ("Step 5: Request card payment. Backend API to
Payment gateway, call").

## 8. Copy

| Where | Text |
|---|---|
| Switch | "Architecture" · "Flows ({count})" |
| Picker label | "Key user flows found in the requirements" |
| Picker button | `{name}` / "{n} steps" |
| Diagram hint | "Select a part of the solution to find it in the choices." |
| Boundary | "Proposed solution" |
| Note | "Flow {index} · {name}" |
| Header second line | "Person" · `{technology}` · "External system" |
| Legend | "Call" · "Reply" · "Self-call: a step inside one part" · "Step order" |
| Steps heading | "Steps" |
| Step meta | "{from} to {to} · call" · "{from} to {to} · reply" · "{part}, self-call" |
| Empty | see §6 |

## 9. WCAG 2.2 AA checks

- Contrast: label text `--color-text` on a surface halo (16:1 light, 15:1 dark); step number
  circle text 15:1; header text on C4 fills uses the ADR 0067 pairs (≥ 4.5:1); arrows and
  lifelines ≥ 3:1 against surface and boundary fill.
- Targets: picker buttons 44 px high; headers 148 × 56 px.
- Nothing hover-only: hover only brightens; focus ring 2 px (picker) or 3 px (headers).
- Reduced motion: no animation besides a 120 ms colour change, removed under
  `prefers-reduced-motion`.
- Forced colours: buttons keep their borders; the selected picker button uses `Highlight`.

## 10. Acceptance checklist

- [ ] The diagram shows every participant and step of the DTO, numbered 1..n as given.
- [ ] Call, Reply and Self-call are distinguishable in greyscale.
- [ ] Six participants fit 1280 px without scrolling; seven or more scroll inside the region.
- [ ] Both empty states show the copy above; no error.
- [ ] Keyboard order matches §7; a container header highlights its choices row.
- [ ] Light and dark screenshots at 1280 and 2560 match the preview.
