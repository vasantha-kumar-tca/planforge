# Plan: Blueprint Flows view (UML sequence diagrams per key user flow)

## 1. Goal

A blueprint reviewer opens "Flows" beside "Architecture" on the Blueprint tab and sees, for each
key user flow the requirements describe, a UML sequence diagram: who calls which part, in what
order, with replies and internal steps, plus a numbered list of the same steps and the quote it
came from. It shows whether the proposed parts can carry each journey. **This replaces item B**
(the "Functional flow" activity diagram with swimlanes in ADR 0067 and
[architecture-diagram.md](../ux/architecture-diagram.md)).

Acceptance criteria (Given/When/Then):

- **AC1 Flow shown**: Given a blueprint with a verified flow "Customer places an order" of 9 steps,
  when the reviewer selects Flows and that flow, then the diagram shows its participants and steps
  numbered 1-9 in order, and the steps list shows the same 9 steps with the source quote.
- **AC2 Invalid participant step dropped**: Given a proposed step whose `to` is "Warehouse robot"
  (no person, layer or external system of that name), when the blueprint is verified, then that
  step is dropped and the kept steps are renumbered 1..n.
- **AC3 Unverified flow dropped**: Given a proposed flow whose cited evidence ids resolve to no
  digest passage naming its actor (or with fewer than 2 valid steps), when the blueprint is
  verified, then the flow is not in the blueprint and the run still succeeds.
- **AC4 Legacy empty state**: Given a blueprint stored before flows existed, when the Blueprint
  tab loads, then Flows shows "No flows found in the requirements" with the "made before flows"
  hint and nothing fails.
- **AC5 Advisor change keeps flows consistent**: Given an approved decision that changes the
  choices, when the decision is applied, then steps touching a layer that is no longer chosen are
  dropped, steps renumber, flows under 2 steps are dropped; and a pending swap shows the new
  technology on the header at once.
- **AC6 Keyboard and selection**: Given the Flows view, when the reviewer tabs through it, then
  focus goes switch → flow picker → diagram region → container headers → table, each operable with
  Enter/Space; activating a container header highlights and reveals that layer's choices row.

## 2. Design

- **PlanForge.Agents.Abstractions**: `SequenceFlow`, `FlowStep`, `FlowStepKind` records/enum;
  `SystemContext` gains `Flows` (init property, nullable).
- **PlanForge.Agents**:
  - `BlueprintProposal` gains `Flows` (`ProposedFlow`, `ProposedFlowStep`), in the same answer as
    choices and context. No new agent, executor or topology (stays 5).
  - `Blueprint/DiagramElementResolver` (internal, extracted from `SystemContextVerifier`):
    kind text + name → canonical `DiagramElementRef` or null. Two users now.
  - `Blueprint/SequenceFlowVerifier` (internal static): `Verify(proposed, context, choices,
    digest)` keeps verifiable flows and numbers their steps; `KeepConsistent(flows, context,
    choices)` re-filters existing flows (no evidence check) for decisions.
  - `BlueprintVerifier` attaches the flows to the context it builds;
    `BlueprintDecisionApplier` re-filters against the decided choices.
  - `Prompts/SolutionArchitect.md`: new "Key user flows" output section and rule; caps filled
    from constants in `SolutionArchitectStep`.
- **PlanForge.Application**: `Helpers/Planning/FlowViewBuilder` (pure static, like
  `ArchitectureViewBuilder`) builds `FlowsViewResponse`; `BlueprintMappings.ToResponse` adds it.
- **PlanForge.Infrastructure / Api / Domain / Contracts**: no change. Blueprints are jsonb
  (`StoredPlanningBlueprint.ProposedJson`, `ApprovedJson`; `PlanningRunRepository.DeserializeBlueprint`),
  so the new property serialises with the blueprint. **No migration.** Old rows have no `flows`
  key and deserialise to `Flows == null`.
- **src/web** (`features/projects`): view switch on `blueprint-tab-page`; new dumb components
  `flows-panel`, `flow-picker`, `flow-sequence-diagram` (+ pure `sequence-layout.ts`),
  `flow-steps-list`. No new package: the layout is two loops (ADR 0070).

Patterns: the verifier follows `SystemContextVerifier` (display-only, drop silently, caps in
proposal order); the view builder follows `ArchitectureViewBuilder`; the header buttons and swap
join follow `rm-architecture-diagram`.

## 3. Contracts

Abstractions (public, XML docs):

```csharp
public enum FlowStepKind { Call, Reply, Self }
public sealed record FlowStep(int Number, DiagramElementRef From, DiagramElementRef To, string Label, FlowStepKind Kind);
public sealed record SequenceFlow(string Name, DiagramElementRef Actor, IReadOnlyList<FlowStep> Steps, IReadOnlyList<Evidence> Evidence);
// SystemContext: null = made before flows; empty = none found.
public IReadOnlyList<SequenceFlow>? Flows { get; init; }
```

Agents (internal, `[JsonRequired, Description]` like the existing members; registered by
`AgentsJsonContext` through `BlueprintProposal`):

```csharp
internal sealed record ProposedFlow(string Name, string ActorKind, string Actor, IReadOnlyList<int> EvidenceIds, IReadOnlyList<ProposedFlowStep> Steps);
internal sealed record ProposedFlowStep(string FromKind, string From, string ToKind, string To, string Label, string Kind);
```

Verification rules (`SequenceFlowVerifier`, constants beside the context caps):
`MaxFlows = 8`, `MaxStepsPerFlow = 16`, `MinFlowNameLength = 3`, `MaxFlowNameLength = 80`,
`MinStepsPerFlow = 2`, labels reuse `MaxLabelLength = 60`.

1. Flows are read in proposal order; stop at `MaxFlows` kept.
2. Name trimmed, 3-80 characters, unique (case-insensitive); else drop.
3. Actor resolves to a kept **Person or ExternalSystem**; else drop.
4. Evidence: cited ids resolve to digest passages (unknown ids ignored); at least one quote
   contains the actor's name (OrdinalIgnoreCase), the same rule as people. Digest quotes are
   already verified verbatim against the document. Else drop.
5. Steps, in order, at most `MaxStepsPerFlow` kept: both ends resolve (Person, Container by
   layer, ExternalSystem); label trimmed 1-60; kind parses to `FlowStepKind`
   (case-insensitive) else drop the step; From == To → `Self` whatever was proposed; `Self` with
   different ends → drop.
6. Fewer than 2 kept steps, or no kept step touches the actor → drop the flow.
7. C# numbers kept steps 1..n. The LLM never sends numbers.

`KeepConsistent` applies 5-7 to stored flows against the decided choices and kept context.

Application DTOs (`Models/Planning/`):

```csharp
public sealed record FlowsViewResponse(bool MadeBeforeFlows, IReadOnlyList<FlowViewResponse> Items);
public sealed record FlowViewResponse(string Name, IReadOnlyList<FlowParticipantResponse> Participants,
    IReadOnlyList<FlowStepResponse> Steps, IReadOnlyList<BlueprintEvidenceResponse> Evidence);
// Type: Person | Container | ExternalSystem. Layer and ContainerKind set for containers only.
public sealed record FlowParticipantResponse(string Type, string Name, string? Layer, string? ContainerKind);
// From/To: index into Participants. Kind: Call | Reply | Self.
public sealed record FlowStepResponse(int Number, int From, int To, string Label, string Kind);
// BlueprintResponse gains: FlowsViewResponse Flows (last parameter).
```

`FlowViewBuilder` participant order: the actor first if a person, other people by first
appearance; containers by first appearance (contiguous, drawn inside "Proposed solution"); then
external systems by first appearance (an external actor goes first among them). Steps whose ends
no longer resolve against the shown choices are skipped defensively and the rest keep C# numbers
renumbered 1..n. Endpoint: unchanged `GET` blueprint route; the response grows by `flows`.

Angular (`models/planning.model.ts`): `FlowsView { madeBeforeFlows: boolean; items: FlowView[] }`,
`FlowView { name; participants: FlowParticipant[]; steps: FlowStep[]; evidence: BlueprintEvidence[] }`,
`FlowParticipant { type: 'Person' | 'Container' | 'ExternalSystem'; name; layer: string | null;
containerKind: string | null }`, `FlowStep { number; from; to; label; kind: 'Call' | 'Reply' | 'Self' }`.
Every value on screen comes from these fields, plus technology joined from `choices`/`swaps` by
`layer`.

## 4. Flow

1. `SolutionArchitectStep` runs; the model returns choices, context and flows in one answer.
2. `BlueprintVerifier` verifies choices (repair rounds only for choice errors), then
   `SystemContextVerifier.Verify`, then `SequenceFlowVerifier.Verify` with the kept context.
3. Checkpoint 1 stores the proposed blueprint (jsonb); the reviewer opens the tab;
   `BlueprintMappings` builds `Architecture` and `Flows`.
4. The reviewer approves (with swaps); `BlueprintDecisionApplier` builds the approved blueprint
   and calls `KeepConsistent`.

Failure: the model returns a flow citing evidence id 99 (unknown) and a step to "Warehouse
robot" → the step is dropped, the flow has no evidence naming its actor → the flow is dropped, no
error is added, the run continues; the UI shows the remaining flows or the empty state.

## 5. UX

Spec: [flow-sequence-diagrams.md](../ux/flow-sequence-diagrams.md) (screen map, wireframe,
notation, states, keyboard order, copy, WCAG). Preview:
[flow-sequence-v1.html](../ux/visual-directions/flow-sequence-v1.html). Summary: a
`rm-segmented-control` "Diagram view" (Architecture · Flows (n)) above both diagrams; a flow
picker (`aria-pressed` buttons); the diagram with participant headers (person icon, containers
in a dashed "Proposed solution" boundary, grey external systems), dashed lifelines, a flow-title
note, numbered circles, solid calls, dashed replies, self-call loops; a legend; a numbered steps
list as the text alternative. Six participants fit 1280 px; more scroll inside the diagram
region. No new tokens: C4 tokens from ADR 0067 plus `--color-surface-muted` for the note.

## 6. Tests

- **Agents.Tests**: `SequenceFlowVerifier`: keeps a valid flow and numbers 1..n; drops a step
  with an unknown participant (AC2) and renumbers; drops unknown kind; From == To becomes Self;
  Self with two ends dropped; label empty or > 60 dropped; flow with unresolved evidence or quote
  not naming the actor dropped (AC3); actor not a kept person/external dropped; < 2 steps dropped;
  duplicate name dropped; caps 8/16 in proposal order; null items and null lists tolerated.
  `DiagramElementResolver` cases moved with their existing tests. `BlueprintVerifier`: flows attached;
  a bad flow adds no error. `BlueprintDecisionApplier`: a removed layer drops its steps and
  renumbers; a flow falling under 2 steps is dropped (AC5); `Flows == null` stays null.
  `SolutionArchitectStep`/prompt: caps reach the prompt; fake LLM answer with flows round-trips
  through the checkpoint JSON context.
- **Application.Tests**: `FlowViewBuilder`: participant order, indexes, container layer/kind,
  `MadeBeforeFlows` when context or flows is null (AC4), empty list, stale ref skipped.
  `BlueprintMappings` includes flows.
- **Infrastructure.Tests**: a blueprint with flows round-trips through `ProposedJson`; a stored
  JSON without `flows` reads as `Flows == null` (AC4).
- **Web (Vitest)**: `sequence-layout.spec.ts` (fake `measure`: column gaps, label widening, row
  heights, six participants within 940 px, self rows); `flow-sequence-diagram` (headers by type,
  only containers are buttons, `participantActivated` on Enter/click, swap shows new technology,
  highlighted ring); `flow-picker` (`aria-pressed`, `selected`); `flow-steps-list` (text per kind);
  `flows-panel` empty states (AC4); `blueprint-tab-page` view switch and header → `revealRow` (AC6).
  Layout audit (ADR 0036) on the Blueprint tab with Flows selected at 1280 and 2560.

## 7. Work breakdown

1. **[developer · add-agent-tool, write-agent-prompt, test-agents-with-fake-llm]** Abstractions
   records and `SystemContext.Flows`; `ProposedFlow*`; extract `DiagramElementResolver`;
   `SequenceFlowVerifier` with constants; wire into `BlueprintVerifier` and
   `BlueprintDecisionApplier`; prompt section "Key user flows" (name, actor, evidence ids, steps
   with `fromKind/from/toKind/to/label/kind`, use exactly the names used above, no numbers, at most
   {max_flows} flows and {max_steps_per_flow} steps, rule: "a program keeps only flows whose quote
   names the actor and whose steps use known parts"); placeholders from constants; tests §6
   Agents. Covers AC2, AC3, AC5.
2. **[developer · add-use-case, write-backend-tests]** DTOs, `FlowViewBuilder`,
   `BlueprintMappings`; Application and Infrastructure round-trip tests. Covers AC1, AC4.
3. **[developer · build-ui-component, add-angular-feature, write-frontend-tests]** models,
   view switch, `flows-panel`, `flow-picker`, `flow-sequence-diagram` + `sequence-layout.ts`,
   `flow-steps-list`, page wiring (`participantActivated` → `panel.highlight` +
   `table.revealRow`); reuse the architecture diagram's choice/swap join (extract a small shared
   function in `components/` if both need it); specs and layout audit. Parallel with 2 after §3
   is agreed. Covers AC1, AC4, AC5 (live swap), AC6.
4. **[developer · update-codebase-tour]** tour entry for `SequenceFlowVerifier`,
   `FlowViewBuilder`, `flow-sequence-diagram`; `docs/architecture.md` cross-cutting row
   "Flow sequence diagrams → ADR 0070"; design-system change log line (sequence diagram pattern,
   no new tokens).

## 8. Risks and open questions

- **Answer size**: flows add output to the Solution Architect's answer. Caps bound it; if small
  local models start truncating, the fallback is a separate FlowDesigner step (ADR 0070,
  rejected for now because it changes the topology).
- **Evidence rule strength**: "the quote names the actor" proves the journey's actor is in the
  document, not every step. Steps are checked against the blueprint's parts only. Open: should a
  flow also need its name's main verb in the quote? Proposed answer: no (too brittle).
- **Decided**: the Flows design ([flow-sequence-v1.html](../ux/visual-directions/flow-sequence-v1.html),
  ADR 0070) is approved at gate 1; Flows replaces the planned "item B" activity diagram.
- **Coordination**: the Architecture plan (ADR 0069) is being revised in parallel; both share
  the page and `highlightedLayer`. The view switch belongs to this plan; the other plan owns only
  the Architecture panel content. ADR number 0070 assumes the other run takes no new number.
- **Today no decision removes a layer** (swaps keep layers), so AC5's removal path is covered by
  unit tests rather than a demo.
- **Many participants**: beyond six the diagram scrolls inside its region; at 9-10 participants
  the reviewer scrolls; accepted for a review screen.

## 9. ADRs written

- [0070 Sequence flows in the blueprint, verified in C#](../adr/0070-sequence-flows-in-the-blueprint-verified-in-csharp.md) (Accepted)
