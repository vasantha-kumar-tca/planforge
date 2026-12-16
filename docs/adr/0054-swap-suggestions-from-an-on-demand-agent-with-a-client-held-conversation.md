# 0054. Swap suggestions from an on-demand agent with a client-held conversation

- **Status**: Accepted
- **Date**: 2026-12-09
- **Extends**: [ADR 0023](0023-application-calls-on-demand-library-facades.md) (on-demand facades),
  [ADR 0053](0053-intake-scope-check-as-first-workflow-stage.md) (untrusted-data guard, C# cleans the
  answer), [ADR 0052](0052-information-logs-export-over-otlp-and-agent-tagged-llm-spans.md) (keyed
  client and agent-tagged spans per agent), [ADR 0013](0013-confirmed-skill-aliases-for-matching.md)
  (one skill-matching rule)

## Context

At checkpoint 1 the user can swap a blueprint choice, but must already know the replacement
technology and its skill name. Backlog item 4 adds an "Ask for suggestions" chat to the Swap
dialog: the model proposes 2 to 3 alternatives for one layer, the user can refine them with
follow-up messages, and picking one fills the dialog's fields. Nothing is saved until Save swap.

Forces: proposing a technology is a judgement, so an LLM must do it (golden rule 3: it proposes, C#
cleans and counts). A multi-turn chat needs the earlier turns with every request. The count of
people who hold a skill must agree with the count the blueprint shows after approval. The agents
library must stay host-independent. A chat message, a pool skill name and a blueprint technology
are all text a user or a model wrote, so they can carry injected instructions.

## Decision

1. **A new library agent, `SwapSuggester`**, behind a new on-demand facade `ISwapSuggester` in
   `PlanForge.Agents.Abstractions/SwapSuggestions/`. It has its own `AgentNames` constant and an
   `AgentCatalog` entry (no tool calling, no external tools), so the host registers a keyed
   `IChatClient` for it and its spans carry `gen_ai.agent.name = SwapSuggester` (ADR 0052). One
   structured-output call per message, no tools. It sees the layer, the current choice, the other
   choices, the Mandated technologies, the pool's skill names and the conversation; never the
   requirements documents.
2. **C# cleans and counts.** `SwapSuggestionPolicy` trims every field, drops items with an empty or
   overlong technology, skill name or reason, drops the current technology and duplicate
   technologies, and keeps at most `SwapSuggestionLimits.MaxSuggestions` (3). It then counts holders
   with the same `PoolSkillIndex` that `BlueprintDecisionApplier` uses after approval, so the number
   the user sees before Save is the number the blueprint shows afterwards. Nothing left is a normal
   `Completed` outcome with no suggestions, not an error.
3. **The conversation lives in the client; the endpoint is stateless.** Each request carries the
   earlier turns (each user message and the suggestions it got, without counts). The server
   re-reads the blueprint and the pool on every request, validates every earlier turn with the same
   limits as a new one, and bounds the number of turns and the message length from configuration
   (`SwapChat:MaxTurns`, `SwapChat:MaxMessageCharacters`), answering 400 ProblemDetails beyond them.
   Closing the dialog discards the conversation.
4. **Every block in the user message is JSON-escaped untrusted data**, and the prompt carries the
   uniform guard of ADR 0053.

## Alternatives considered

- **Server-held conversation** (a table or cache keyed by a conversation ID): the server would
  own the history, but it needs storage, expiry, ownership checks and a migration for text that is
  never meant to be kept ("nothing is saved until Save"). A forged client history gains nothing: it
  only changes the user's own suggestions, every suggestion is cleaned and counted again, and Save
  still goes through `DecideBlueprint` checks. Not chosen.
- **Extend the Solution Architect** to answer swap questions: it is a workflow agent with tools,
  evidence rules and the full digest as input; reusing it would send the requirements document,
  which the user ruled out, and mix two jobs in one prompt. Not chosen.
- **A deterministic list** (pool skills not yet used for the layer): no model cost, but it cannot
  read "something lighter than Java" or give a reason, which is the feature. Not chosen.
- **Count holders in Application with `ISkillHolderCounter`**: works, but the Application would
  rebuild what the blueprint count uses at a proficiency it chooses; counting inside the library
  with `PoolSkillIndex` keeps one rule in one place. Not chosen.

## Consequences

- Positive: suggestions are cheap (one call per message), traced per agent, and never saved; the
  manual fields keep working with or without a model; counts agree with the approved blueprint.
- Negative: every follow-up resends the earlier turns, so prompt size grows with the turn count
  (bounded by `SwapChat:MaxTurns`). The conversation is lost when the dialog closes. Pool skill
  names reach the model (they already do for the Solution Architect).
- Enforcement: `SwapSuggestionPolicy` unit tests (each rule, AC4, AC5); facade tests with a fake
  `IChatClient` (outcomes, prompt blocks, hostile message, pool and blueprint text); the existing
  prompt test that every file in `Prompts/` carries the guard; catalog and keyed-client tests;
  handler and endpoint tests for the limits; `DependencyRuleTests` unchanged and green.
