# 0070. Sequence flows in the blueprint, proposed by the Solution Architect and verified in C#

- **Status**: Accepted (2026-12-16; flows design approved at gate 1, replaces item B)
- **Date**: 2026-12-16
- **Extends**: [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md) (C# decides),
  [ADR 0067](0067-hand-built-c4-container-diagram-with-banded-layout.md) (diagram context in the
  blueprint, display-only, hand-built SVG with HTML buttons). It replaces the planned item B
  ("Functional flow", an activity diagram with swimlanes) named in ADR 0067.

## Context

The Blueprint tab shows *what* the solution is made of (the Architecture diagram). Reviewers also
ask *how* a user goal moves through those parts: "what happens when a customer places an order?".
The user chose a UML sequence diagram per key user flow, in a second "Flows" view beside
"Architecture", with the notation of their reference (lifelines, numbered messages, solid calls,
dashed replies, self-calls, a flow-title note).

Forces:

- Golden rule 3: the LLM may propose flows, but C# decides what is shown. A flow must come from the
  requirements, not from the model's imagination, and must only use parts that exist in the
  blueprint.
- Flows are display-only, like the system context (people, external systems, arrows). A bad flow
  must never cost a repair round, fail a run or block approval.
- Changing the workflow topology makes paused runs unresumable ("start a new run").
- Blueprints are stored as jsonb (`StoredPlanningBlueprint.ProposedJson` and `ApprovedJson`,
  read by `PlanningRunRepository.DeserializeBlueprint`); older rows have no flows.
- A sequence diagram layout is simple and fixed: one column per participant, one row per step.

## Decision

1. **The Solution Architect proposes flows in its existing answer.** `BlueprintProposal` gains
   `Flows`: name, actor (kind and name), evidence ids and ordered steps
   `{fromKind, from, toKind, to, label, kind: Call|Reply|Self}`. Participant names are the same
   names the same answer uses for people, layers and external systems. No new agent, executor or
   topology change.
2. **C# verifies them** in a new internal `SequenceFlowVerifier` (`Blueprint/`), called by
   `BlueprintVerifier` right after `SystemContextVerifier`. It keeps a flow only when its name is
   valid and unique, its actor is a kept person or external system, a cited digest passage
   contains the actor's name (the same evidence rule as people; digest quotes are already checked
   verbatim against the document), and at least two steps survive. A step survives when both ends
   resolve to a kept person, a chosen layer or a kept external system and its label is 1-60
   characters. From equal to To makes a `Self` step; a `Self` step with two ends is dropped.
   C# numbers the kept steps 1..n. Caps: 8 flows, 16 steps per flow, as named constants beside
   the context caps. The element-name resolution moves from `SystemContextVerifier` into a shared
   internal `DiagramElementResolver` (two users now).
3. **The contract** lives in `SystemContext`: `IReadOnlyList<SequenceFlow>? Flows { get; init; }`,
   `null` for blueprints made before flows and empty when none was found. New Abstractions records
   `SequenceFlow`, `FlowStep` and enum `FlowStepKind`. Stored in the blueprint JSON: **no
   migration**.
4. **Decisions keep flows consistent.** `BlueprintDecisionApplier` re-filters flows against the
   decided choices with the same step rule, so a removed layer drops its steps and renumbers.
   Swaps keep the layer, so a swap only changes the technology shown; the browser joins pending
   swaps live, as the Architecture diagram does.
5. **The app builds a view, the browser draws it.** `FlowViewBuilder` (`Application/Helpers/Planning`)
   turns flows into participants in a fixed order (people, containers, external systems) and steps
   that point at participant indexes. The web draws hand-built SVG with an HTML header layer, as
   ADR 0067 does. No layout package: the layout is two loops (columns, rows).

## Alternatives considered

- **A new FlowDesigner agent step after the blueprint**: a smaller prompt per call, but a new
  agent name, model config, prompt, executor and topology 6, which restarts paused runs. Names
  would also drift from the ones the Solution Architect chose. Rejected for now; revisit if the
  architect's answer gets too long for small models.
- **Derive flows in C# from the architecture arrows**: deterministic, but arrows carry no order
  and no goal, so every "flow" would be the same picture. Not useful.
- **Mermaid or ELK (ADR 0069) for the drawing**: Mermaid renders its own SVG without our tokens,
  buttons or numbered list; ELK solves crossing minimisation that a sequence diagram does not have.
- **Activity diagram with swimlanes (item B)**: shows steps but hides who calls whom; the user
  picked the sequence notation from their reference.

## Consequences

- Positive: reviewers see each key journey, step by step, tied to a requirements quote; every
  shown participant and number is checked by C#. Old blueprints load and show an empty state.
- Negative: the Solution Architect's answer grows (bounded by the caps); a model that omits flows
  produces a blueprint with an empty Flows view, never an error. Flows depend on the quality of the
  digest evidence: a flow the document does not name is dropped.
- Later: the deck (item C) can draw the same `FlowViewResponse`.
- Enforcement: unit tests for `SequenceFlowVerifier` and the applier re-filter; `FlowViewBuilder`
  tests; prompt tests that the caps reach the prompt; review checks no layout package is added.
