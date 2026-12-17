# 0068. Scaled external call budget and configured citation limits

- **Status**: Proposed
- **Date**: 2026-12-16
- **Extends** (optional): [ADR 0015](0015-external-mcp-tools-through-a-host-port.md),
  [ADR 0047](0047-external-tool-calls-stream-live-and-usage-is-stored-with-results.md)

## Context

The Blueprint tab shows "Pages cited: N" under External sources. Users see about 2, while a
blueprint has up to 12 layers and each non-trivial technology deserves a documentation page.
Three things keep the number low:

- `PlanForgeAgents:ExternalTools:MaxCallsPerStep` is 5 for the whole Solution Architect step,
  whatever the number of layers.
- The prompt says to use the tools "at most a few calls".
- `ExternalReferenceVerifier.MaxPerChoice` (3) and `MaxPerNarrative` (2) are constants, so an
  operator cannot tune them.

The count shown is the distinct union of per-choice references (`BlueprintMappings`), so shared
pages count once. The Plan tab's Risks region has its own "Pages cited" from the Gap and Risk
Reviewer; it is not the one discussed here.

Forces: cost and latency grow with each call (a result may be up to 8,000 characters, about
2,000 tokens, re-sent on every later turn); the agents library must stay host-independent;
citations must stay verified (only URLs a tool returned in the same step, golden rule 3).

## Decision

We scale the Solution Architect's call budget with the size of the blueprint, within a ceiling,
and move the citation limits into configuration. All of it lives in the library's
`ExternalToolLimitsOptions` (section `PlanForgeAgents:ExternalTools`); the host only binds it.

- New keys, validated at startup:
  - `CallsPerExpectedChoice` (extra calls per expected choice; default 1, 0-3).
  - `MaxCallsPerStepCeiling` (default 15, at least `MaxCallsPerStep`, at most 30).
  - `MaxReferencesPerChoice` (default 3, 1-5), replacing the constant.
  - `MaxReferencesPerNarrative` (default 2, 1-5), replacing the constant.
- `MaxCallsPerStep` (default 5) stays and becomes the base budget for every step.
- A pure `ExternalCallBudget.For(limits, expectedChoices, maxChoices)` returns
  `min(Ceiling, MaxCallsPerStep + CallsPerExpectedChoice x clamp(expectedChoices, 0, maxChoices))`,
  so with defaults `min(15, 5 + 1 x count)`. Every step other than the Solution Architect uses
  the base.
- **Basis of the count.** No fixed list of layers exists: the Solution Architect chooses them.
  So the expected number of choices is `RequirementsDigest.Capabilities.Count`, the
  capabilities the documents state, which is known before the run and is what the blueprint
  must cover. It is clamped by `BlueprintVerifier.MaxChoices` (12), the most choices a
  blueprint may hold, so more capabilities cannot raise the budget past what can be cited.
- **Why not the technologies named in the documents**: a plain functional requirements
  document, the product's main input, names none, so that basis would never raise the budget
  where it matters. The model still picks technologies, so the capability count is the
  honest measure of how many look-ups the step may need. `AgentStep` carries the
  budget, `AgentStepRunner` gives it to the ledger, and the guard's refusal message reads the
  ledger's budget.
- The prompt asks for one documentation search per non-trivial technology, made together in one
  turn, and 1 to `max_references_per_choice` pages per choice from the results. The budget is a
  prompt placeholder, so the model knows its limit.
- Verification does not change: `ExternalReferenceVerifier` still keeps only https URLs a
  succeeded call returned in the same step.

## Alternatives considered

- **Raise `MaxCallsPerStep` to 15 for every step**: one number, but the Gap and Risk Reviewer
  would get the same budget for 2-3 narratives, and small blueprints would pay for calls they do
  not need.
- **One look-up per choice made by C# before the model runs**: guaranteed citations, but C#
  would have to pick search terms and the library would call tools outside the agent, which
  ADR 0015 keeps inside the guarded agent step.
- **Keep the constants and only change the prompt**: cheapest, but 5 calls cannot cover 8-12
  layers, so the number would stay low on exactly the blueprints that need it.

## Consequences

- Positive: a typical 6-layer blueprint can cite a page per choice; operators tune cost per
  environment without a build. Per-choice counts show on the table row and the diagram.
- Negative: up to 10 more calls per run with the defaults: roughly 20-60 s more and tens of
  thousands of input tokens, bounded by the ceiling. Repair rounds get their own budget, as today.
- The budget depends on the capability count, not on which technologies the text names, so it is
  the same for any input with as many capabilities and easy to test; a small blueprint still gets
  a small budget.
- Enforcement: unit tests for `ExternalCallBudget` (base, scaling, ceiling) and the options
  validator; a fake-LLM test that the Solution Architect's ledger gets the budget scaled from the
  digest's capability count and the
  verifier uses the configured per-choice limit.
