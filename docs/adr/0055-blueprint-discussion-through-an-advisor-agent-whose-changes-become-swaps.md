# 0055. Blueprint discussion through an advisor agent whose changes become swaps

- **Status**: Accepted
- **Date**: 2026-12-09
- **Extends**: [ADR 0054](0054-swap-suggestions-from-an-on-demand-agent-with-a-client-held-conversation.md)
  (client-held conversation, C# cleans and counts), [ADR 0023](0023-application-calls-on-demand-library-facades.md)
  (on-demand facades), [ADR 0053](0053-intake-scope-check-as-first-workflow-stage.md) (untrusted-data
  guard), [ADR 0052](0052-information-logs-export-over-otlp-and-agent-tagged-llm-spans.md) (keyed
  client and spans per agent), [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md)
  (C# decides)

## Context

At checkpoint 1 the user can only swap one layer at a time (optionally with suggestions for that
layer) and approve. Users ask for a way to give feedback: ask why a choice was made, push back
("we cannot run Kubernetes"), and get revised choices across the whole blueprint before approving.

Forces: answering "why" and proposing revisions is judgement, so a model does it; anything that
must be correct (pool holder counts, origin tags, the Mandated rule) stays in C# (golden rule 3).
Checkpoint 1 is a `RequestPort<BlueprintReviewRequest, BlueprintDecision>` pause stored in
checkpoints; changing its message types would break resume of runs already waiting. The agents
library stays host-independent. Every text in the chat (message, earlier answers, rationale,
evidence quotes, pool skill names) may carry injected instructions.

## Decision

1. **A new library agent `BlueprintAdvisor` behind a new on-demand facade `IBlueprintAdvisor`**
   (`ReqMapper.Agents.Abstractions/BlueprintDiscussion/`). `AgentDescriptor(BlueprintAdvisor,
   RequiresToolCalling: false, AcceptsExternalTools: false)`. One structured-output call per
   message, no tools. The reply is a short plain-text answer plus at most
   `BlueprintAdviceLimits.MaxChanges` (3) proposed changes (layer, technology, skill name, reason).
   It sees each layer's current choice with its origin, gap flag, rationale and evidence quotes,
   the user's pending swaps, the pool's skill names and the conversation; never the full
   requirements documents.
2. **C# cleans and decides (`BlueprintAdvicePolicy`).** It trims, drops changes with an unknown
   layer, a field that is empty or too long, the layer's current technology, or a duplicate layer;
   it drops every change to a layer whose proposed origin is `Mandated` and reports those layers
   (`MandatedLayersLeftOut`), because Mandated technology wins in this chat; it counts holders
   with the same `PoolSkillIndex` and derives the origin and gap a change would get with
   `OriginTagPolicy`, exactly as `BlueprintDecisionApplier` does after approval. An empty or
   overlong answer is `InvalidModelResponse`.
3. **An accepted change is an ordinary swap.** The client adds it to the draft with the existing
   `ChoiceSwap` (`MandatedSwapConfirmed: false`); Approve sends the draft through
   `DecideBlueprint` unchanged, and `BlueprintDecisionApplier` recomputes everything. No change to
   `BlueprintDecision`, the request port, the checkpoint or the workflow topology.
4. **Stateless endpoint, client-held conversation**, as ADR 0054: each request carries the earlier
   turns and the pending swaps; the server re-reads blueprint and pool, validates every turn and
   bounds turns and message length from `BlueprintChat:MaxTurns` and
   `BlueprintChat:MaxMessageCharacters`. No model configured is the outcome `LlmNotConfigured`
   (503), never an exception.
5. **Every block of the user message is JSON-escaped untrusted data** with the ADR 0053 guard; the
   answer is rendered as plain text, never HTML or Markdown.

## Alternatives considered

- **Extend `ISwapSuggester`**: it answers for one layer with a list and no answer text; making it
  whole-blueprint would change a published facade's contract and mix two jobs in one prompt. The
  swap chat stays as it is for a single layer. Not chosen.
- **Reuse the `SolutionArchitect` agent name and model**: its descriptor requires tool calling and
  accepts external tools, its prompt carries evidence-citation rules for the workflow, and sharing
  the name would mix chat cost with workflow cost in traces and stop the host from giving the chat
  a cheaper model. Not chosen.
- **Re-run the Solution Architect with the feedback** (a new `BlueprintDecision` kind that loops
  the workflow): regenerates the whole blueprint with full evidence, but it needs a new request-port
  message type (breaking resume of waiting runs), costs a full workflow step per message and gives
  no conversation. Not chosen; a later "regenerate blueprint" can build on this ADR.
- **Let the model propose Mandated changes and ask for the Mandated confirmation on accept**:
  possible with the existing confirm, but the user ruled that Mandated technology wins in the
  discussion; the manual Swap still replaces a Mandated choice with confirmation. Not chosen.

## Consequences

- Positive: no workflow, checkpoint or decision change; one approval path; counts and tags the
  user sees before Approve match the approved blueprint; the chat is traced as its own agent and
  can use its own model (`Llm:Agents:BlueprintAdvisor`).
- Negative: prompt size grows with turns (bounded); evidence quotes (already shown in the UI) reach
  the model; a free-text answer can still state a wrong fact or number, which no C# check catches,
  so the cards show C# numbers and the copy says the answer is advice. Two chats now exist at
  checkpoint 1 with overlapping use; the prompt-block helpers are shared to avoid duplication.
- Enforcement: `BlueprintAdvicePolicy` unit tests; facade tests with a fake `IChatClient` (outcomes,
  blocks, hostile input); the all-prompts guard test; catalog test; Application and Api tests for
  the limits; `DecideBlueprintHandler` still rejects an unconfirmed Mandated swap.
