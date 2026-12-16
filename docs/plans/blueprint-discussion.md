# Plan: Blueprint discussion (backlog item 11)

## 1. Goal

At checkpoint 1 the reviewer can open **Give feedback** next to Approve, ask why a choice was
made, push back, and get revised choices for any layer. C# cleans every proposed change, counts pool
holders and derives the tag it would get; Mandated layers are never changed here. **Accept** turns a
change into an ordinary pending swap; Approve sends the draft through the existing decision.
User request: "There should be another option like provide feedback ... and we initiate a
discussion with the system."

Proposed ACs (lead to confirm): AC1 Discuss beside Approve. AC2 answer + 0-3 changes. AC3 holders,
tag and gap from C#. AC4 no Mandated change offered; left-out layer named. AC5 Accept = pending
swap, Undo removes, Approve applies. AC6 configured limits. AC7 no model → clear message, review
works. AC8 injected text stays data. AC9 320 px.

Decision: [ADR 0055](../adr/0055-blueprint-discussion-through-an-advisor-agent-whose-changes-become-swaps.md).
UX spec: [docs/ux/blueprint-discussion.md](../ux/blueprint-discussion.md).

## 2. Design

- **Agents.Abstractions** (`BlueprintDiscussion/`): `IBlueprintAdvisor`, request/result records,
  `BlueprintAdviceOutcome`, `BlueprintAdviceLimits`; `AgentNames.BlueprintAdvisor`; catalog entry
  `new(AgentNames.BlueprintAdvisor, RequiresToolCalling: false, AcceptsExternalTools: false)`.
- **Agents** (`Agents/BlueprintAdvisor/`):
  - `BlueprintAdvisor`: facade, modelled on `SwapSuggester` (resolver → `LlmNotConfigured`, pool
    index, one `AgentStepRunner` call, policy).
  - `BlueprintAdviceProposal`, `BlueprintAdviceProposalItem`: internal LLM output (`AgentsJsonContext`).
  - `BlueprintAdvicePolicy`: deterministic gate (§3.3).
  - `BlueprintAdvisorOptions` under `PlanForgeAgentsOptions.BlueprintAdvisor`.
  - `Prompts/BlueprintAdvisor.md` with the ADR 0053 guard.
  - Extract the private `Block(...)` and `PoolSkillNames(...)` of `SwapSuggester` into one internal
    `Agents/PromptBlocks` (JSON block) and a `PoolSkillIndex.MostHeldSkillNames(int max)` method, used
    by both facades (no duplication; same behaviour, existing tests stay green).
- **Application.Contracts**: `BlueprintChatLimits(int MaxTurns, int MaxMessageCharacters)`.
- **Application** (`Services/BlueprintDiscussion/`): `DiscussBlueprintHandler`,
  `DiscussBlueprintValidator`, `BlueprintDiscussionErrors`; models in `Models/BlueprintDiscussion/`.
- **Infrastructure**: `BlueprintChatOptions` (section `BlueprintChat`) + validator, registers
  `BlueprintChatLimits` (pattern: `SwapChatOptions`).
- **Api**: one endpoint in `PlanningRunEndpoints`, request record in `Endpoints/Planning/`.
- **Domain**: no change. **Workflow, `BlueprintDecision`, checkpoints**: no change.
- **src/web**: models, `PlanningApiService.discussBlueprint`, `BlueprintDiscussionStore`,
  components `blueprint-discussion-dialog`, `blueprint-change-card`; `review-action-bar` gains
  `discuss`; page wiring.

Patterns: facade + outcome enum (0023), `...Policy` gate (0014), client-held chat (0054), swap path.

## 3. Contracts

### 3.1 Library (`PlanForge.Agents.Abstractions.BlueprintDiscussion`)

```csharp
public interface IBlueprintAdvisor
{
    Task<BlueprintAdvice> DiscussAsync(BlueprintDiscussionRequest request, CancellationToken cancellationToken);
}
public sealed record BlueprintDiscussionRequest(
    IReadOnlyList<DiscussedChoice> Choices,          // every layer, blueprint order
    IReadOnlyList<BlueprintDiscussionTurn> EarlierTurns, // oldest first
    string Message);
public sealed record DiscussedChoice(
    string Layer, string Technology, string SkillName, OriginTag Origin, bool PotentialGap,
    string Rationale, IReadOnlyList<string> EvidenceQuotes,   // proposed choice
    PendingChoice? PendingSwap);                               // user's pending swap, if any
public sealed record PendingChoice(string Technology, string SkillName);
public sealed record BlueprintDiscussionTurn(string Message, string Answer, IReadOnlyList<BlueprintChangeIdea> ProposedChanges);
public sealed record BlueprintChangeIdea(string Layer, string Technology, string SkillName, string Reason);
public sealed record ProposedBlueprintChange(
    string Layer, string CurrentTechnology, string Technology, string SkillName, string Reason,
    int PoolHolderCount, OriginTag OriginIfAccepted, bool PotentialGap);
public sealed record BlueprintAdvice(
    BlueprintAdviceOutcome Outcome, string Answer,
    IReadOnlyList<ProposedBlueprintChange> Changes, IReadOnlyList<string> MandatedLayersLeftOut);
public enum BlueprintAdviceOutcome { Completed, LlmNotConfigured, LlmUnavailable, InvalidModelResponse }
public static class BlueprintAdviceLimits
{
    public const int MaxChanges = 3;
    public const int MaxNameLength = 100;    // = BlueprintVerifier.MaxNameLength
    public const int MaxReasonLength = 300;
    public const int MaxAnswerLength = 1500;
}
```

Options: `PlanForgeAgents:BlueprintAdvisor: { MaxPoolSkillNames: 200, MaxEvidenceQuotesPerChoice: 3 }`
(validated 1-1000 and 0-10).

### 3.2 Prompt (`Prompts/BlueprintAdvisor.md`)

Blocks, each JSON-escaped: `<blueprint>` (per layer: layer, technology, skill, origin, gap,
rationale, up to N evidence quotes, pending swap), `<mandated_layers>`, `<pool_skills>`,
`<conversation>`, `<message>`. Rules: plain-text answer, about 800 characters; explain from the
given rationale and evidence only; 0-3 changes, only when asked or argued for; never a Mandated
layer (say so); prefer pool skill names; never state holder counts. Guard paragraph from `IntakeChecker.md`. Output:
`{ answer, changes: [{ layer, technology, skillName, reason }] }`.

### 3.3 `BlueprintAdvicePolicy` (deterministic, in order)

1. Answer: trim; empty or over `MaxAnswerLength` → `InvalidModelResponse`. Null output → same.
2. Changes: trim fields; drop null/empty/overlong; drop unknown layer (`OrdinalIgnoreCase`, layer
   name normalised to the blueprint's spelling); drop a change whose technology equals the layer's
   current one (pending swap if any, else proposed); drop a second change for the same layer.
3. Drop changes to layers whose proposed `Origin` is `Mandated`; collect those layer names
   (distinct, blueprint spelling) in `MandatedLayersLeftOut`.
4. Take `MaxChanges`. 5. `holders = pool.CountHolders(pool.KeyOf(skillName))`;
   `OriginIfAccepted = OriginTagPolicy.Derive(documentTechnology: null, holders)`;
   `PotentialGap = OriginTagPolicy.IsPotentialGap(holders)`; `CurrentTechnology` = current one.
Logs (Information) kept/dropped/left-out counts only, never content.

### 3.4 Endpoint

`POST /api/projects/{projectId}/planning-runs/{runId}/blueprint/discussion`

```json
{ "message": "Why Kubernetes?",
  "pendingSwaps": [ { "layer": "Backend", "technology": "Go", "skillName": "Go" } ],
  "earlierTurns": [ { "message": "...", "answer": "...",
      "proposedChanges": [ { "layer": "Hosting", "technology": "...", "skillName": "...", "reason": "..." } ] } ] }
```
200 `BlueprintDiscussionResponse`:
```json
{ "answer": "...", "proposedChanges": [ { "layer": "Hosting", "currentTechnology": "Kubernetes",
    "technology": "Azure Container Apps", "skillName": "Azure", "reason": "...",
    "poolHolderCount": 3, "originIfAccepted": "PoolAligned", "potentialGap": false } ],
  "mandatedLayersLeftOut": ["Backend"], "remainingTurns": 7, "maxMessageCharacters": 500 }
```
`remainingTurns = MaxTurns - (earlierTurns.Count + 1)`.

| Status | Code | When |
|---|---|---|
| 400 | `BlueprintDiscussion.MessageEmpty` / `.MessageTooLong` (errors.message) | blank, or over `MaxMessageCharacters` |
| 400 | `BlueprintDiscussion.TooManyTurns` (top-level `code`) | `earlierTurns.Count + 1 > MaxTurns` |
| 400 | `BlueprintDiscussion.EarlierTurnInvalid` (errors.earlierTurns) | message/answer/change field empty or over its limit, over `MaxChanges` |
| 400 | `BlueprintDiscussion.PendingSwapInvalid` (errors.pendingSwaps) | unknown layer, duplicate layer, name empty or over 100 |
| 404 | existing codes | project or run missing |
| 409 | `Planning.RunNotAwaitingReview`, `Planning.NoBlueprintYet` | not at checkpoint 1 |
| 503 | `BlueprintDiscussion.LlmNotConfigured` / `.LlmUnavailable` / `.InvalidModelResponse` | outcome |

Missing `pendingSwaps`/`earlierTurns` bind as empty lists.

### 3.5 Application

```csharp
public sealed record DiscussBlueprintCommand(Guid ProjectId, Guid RunId, string Message,
    IReadOnlyList<PendingSwapInput> PendingSwaps, IReadOnlyList<BlueprintTurnInput> EarlierTurns);
public sealed record PendingSwapInput(string Layer, string Technology, string SkillName);
public sealed record BlueprintTurnInput(string Message, string Answer, IReadOnlyList<BlueprintChangeInput> ProposedChanges);
public sealed record BlueprintChangeInput(string Layer, string Technology, string SkillName, string Reason);
public sealed record BlueprintDiscussionResponse(string Answer, IReadOnlyList<ProposedBlueprintChangeResponse> ProposedChanges,
    IReadOnlyList<string> MandatedLayersLeftOut, int RemainingTurns, int MaxMessageCharacters);
public sealed record ProposedBlueprintChangeResponse(string Layer, string CurrentTechnology, string Technology,
    string SkillName, string Reason, int PoolHolderCount, OriginTag OriginIfAccepted, bool PotentialGap);
```
Handler: find run → validate → status check → `FindBlueprintAsync` → check pending swaps against
`Proposed` → build `DiscussedChoice` per proposed choice (evidence quotes from `Evidence.Quote`) →
facade → map outcome. Config: `"BlueprintChat": { "MaxTurns": 8, "MaxMessageCharacters": 500 }`
(validated 1-20, 1-2000); optional model `Llm:Agents:BlueprintAdvisor`.

### 3.6 Angular models (`models/planning.model.ts`)

Readonly interfaces mirroring the §3.4 JSON exactly: `BlueprintDiscussionRequest`,
`PendingSwapInput`, `BlueprintDiscussionTurn`, `BlueprintChangeIdea` (layer, technology, skillName,
reason), `ProposedBlueprintChange extends BlueprintChangeIdea` (+ currentTechnology,
poolHolderCount, originIfAccepted: `OriginTag`, potentialGap), `BlueprintDiscussionResponse`. View: `BlueprintChatView { entries; asking; remainingTurns | null; limitReached; messageError }`;
entry = user | reply (`answer`, `changes: { change, accepted }[]`, `mandatedLayersLeftOut`) |
error. `accepted` is computed from `BlueprintReviewStore.swaps` (same layer, technology, skill).

## 4. Flow

Main: 1. Give feedback opens the dialog. 2. Send → `store.ask(text)` → POST with message,
current `swaps` (without `mandatedSwapConfirmed`) and answered turns. 3. Handler validates, loads
blueprint, calls `IBlueprintAdvisor`; facade calls the LLM once and applies the policy. 4. 200 →
reply entry. 5. Accept → page calls `blueprint.swapChoice({ layer,
technology, skillName, mandatedSwapConfirmed: false })`; Undo → `blueprint.undoSwap(layer)`. 6.
Close → table shows pending swaps. 7. Approve → existing `DecideBlueprint` → applier recomputes.
Store `reset()` on approve, refresh, run change and page destroy.

Failure: LLM throws (not caller cancellation) → `LlmUnavailable` → 503 → error entry with Try
again; `retry()` resends message, current swaps and history. A forged accept of a Mandated layer is
rejected at Approve by `DecideBlueprintHandler` (`MandatedSwapNotConfirmed`).

## 5. UX

Full spec: [docs/ux/blueprint-discussion.md](../ux/blueprint-discussion.md) (journey, errors,
wireframes, states, keyboard, 320 px, copy, checklist). No new tokens.

## 6. Tests

- **Agents.Tests**: policy (each drop rule; Mandated left out and named once; pending swap is the
  "current"; reverting to the proposed technology allowed; 5 → 3; holders via alias, 0 holders →
  `Recommended` + gap; answer empty/overlong → `InvalidModelResponse`). Facade with fake
  `IChatClient`: each outcome; caller cancellation propagates; prompt has every block escaped, quotes
  capped, no document text; hostile message, rationale, quote and pool skill stay in blocks and
  hostile output is bounded (AC8). Catalog entry; all-prompts guard; options validation;
  `SwapSuggester` tests unchanged after the extraction.
- **Application.Tests**: validator (empty/limit message, turns, earlier turn, pending swaps);
  handler (404, 409s, request built with pending swaps and quotes, outcomes mapped, `remainingTurns`).
- **Infrastructure.Tests**: `BlueprintChatOptions` ranges; keyed client for `BlueprintAdvisor`.
- **Api.Tests**: 200 shape (enum as string); each 400; 409; 503; span tagged `BlueprintAdvisor`
  without content; an accepted change sent at Approve is applied.
- **web**: store (history excludes errors, swaps sent, retry, limit, startOver, reset cancels,
  `accepted`); API; card; dialog (states, errors, Enter/Shift+Enter, status, focus); action bar;
  page (accept, undo, close focus). 320 px audit. Cases: UX spec §6.

## 7. Work breakdown (one developer brief, in order)

1. [developer · add-maf-agent] Abstractions (§3.1), `AgentNames`, catalog, `BlueprintAdvisor`,
   proposal records, `BlueprintAdvicePolicy`, options, registration; extract `PromptBlocks` and
   `MostHeldSkillNames`; [write-agent-prompt] `BlueprintAdvisor.md`;
   [test-agents-with-fake-llm] Agents tests.
2. [developer · configure-llm-provider] `BlueprintChatOptions`, validator, limits, appsettings;
   Infrastructure tests.
3. [developer · add-use-case] handler, validator, errors, models (§3.5); Application tests.
4. [developer · add-api-endpoint] endpoint (§3.4); Api tests.
5. [developer · add-signal-store] models, `discussBlueprint`, `BlueprintDiscussionStore`; specs
   (can start after gate 1, parallel with 1-4).
6. [developer · build-ui-component] card, dialog, action bar, page wiring;
   [write-frontend-tests] specs and 320 px audit (with the fixture below).
7. [developer · update-codebase-tour] `docs/architecture.md` agent list, codebase tour, Agents and
   Abstractions READMEs.

Follow-ups (not developer): **devex-engineer**: add `BlueprintAdvisor`/`IBlueprintAdvisor` to
`.claude/rules/agents-contracts.md` and `app-layers.md`; add to
`.claude/tools/preview-shots/audit-fixtures.mjs` a `POST .../blueprint/discussion` fixture (answer,
2 changes incl. one 0-holder gap, one left-out Mandated layer, `remainingTurns: 0`) and a scenario
`/projects/{id}/blueprint#blueprint-discussion` that clicks **Give feedback**, types and clicks
**Send**. **lead**: after gate 1, update FR-10 in `docs/product/blueprint.md` ("swap, discuss and
approve").

## 8. Risks and open questions

- Risks: a wrong fact in the free-text answer (cards show only C# values); forged history (only
  steers the user's own chat; changes re-cleaned; Approve re-checks).
- Decided at gate 1 (lead, the user asked to complete without stopping): limits 8 messages /
  500 characters (configurable); the chat is kept across close/reopen; evidence quotes are sent;
  button label "Give feedback" (the user's wording).

## 9. ADRs written

- [0055 Blueprint discussion through an advisor agent whose changes become swaps](../adr/0055-blueprint-discussion-through-an-advisor-agent-whose-changes-become-swaps.md) (Proposed)
