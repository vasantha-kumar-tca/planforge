# 0023. Application calls on-demand library facades inside the request

- **Status:** Accepted
- **Date:** 2026-11-28
- **Extends:** [0002](0002-reusable-agents-library.md), [0013](0013-confirmed-skill-aliases-for-matching.md), [0014](0014-deterministic-planning-workflow-with-csharp-allocation.md), [0017](0017-opt-in-llm-configuration-outside-checked-in-settings.md)

## Context

Day 2 (skill alias groups, [plan](../plans/skill-aliases.md)) is the first feature that uses
the agents library from the app. It needs two things from it.

1. **Pool skill holder counts.** ADR 0013 and the architecture rules put pool counts in the
   library's `SkillMatcher`, so that the planning workflow and the Resource Pool screen count the
   same way. Application may reference only `Agents.Abstractions`, not `ReqMapper.Agents`.
2. **Skill alias suggestions.** The Skill Alias Suggester is an on-demand agent outside the
   planning workflow ([agentic plan, line 429](../plans/agentic-architecture.md)). The rules say
   "the Api never calls agents: it queues a job". That sentence was written for the long
   planning workflow. A suggestion takes one LLM call of a few seconds.

ADR 0017 says that when the LLM is not configured, no `IChatClient` is registered, and that the
exact port for this case "is designed with the first such feature". This is that feature.

The library has no `Result` type and must not reference the app's Domain. Today `ErrorType` has
no case for "a dependency is not available", so `ResultHttpMapping` would turn it into a 500.

## Decision

1. **On-demand facades are called synchronously from an Application use case, inside the HTTP
   request.** The chain is `Api endpoint → Application handler → Abstractions facade →
   library`. The Api still never touches the library. Only the planning workflow, which is long
   and has checkpoints, goes through a job queue. The rules sentence becomes: "The Api never
   calls agents. Endpoints call use cases; use cases call on-demand facades
   (`ISkillAliasSuggester`, `IWhatIfParser`, `ISkillHolderCounter`) directly and queue planning
   jobs for `PlanningJobWorker`."
2. **Deterministic library logic is also a facade.** `ISkillHolderCounter` (Abstractions) is a
   pure, synchronous facade over the internal `SkillMatcher`. Application maps Domain entities to
   Abstractions records and calls it. The library type stays internal; only the facade class is
   public.
3. **Facades report expected failures as an outcome enum, not exceptions.** For example
   `AliasSuggestionOutcome { Completed, LlmNotConfigured, LlmUnavailable, InvalidModelResponse }`.
   The Application handler translates the outcome into a `Result` error. Cancellation still
   propagates as `OperationCanceledException`.
4. **"Not configured" is detected by the library, from DI.** An internal
   `AgentChatClientResolver` asks for the keyed `IChatClient` under the agent's name, then the
   unkeyed one, and returns `null` when neither exists. It uses `IKeyedServiceProvider`,
   because the key is data (the agent name) and an unregistered client is an expected state.
   This is the one place outside composition code that resolves services, and it is the
   departure from the "no service locator" rule that this ADR records. It never resolves anything
   other than `IChatClient`.
5. **A new `ErrorType.Unavailable` maps to HTTP 503.** `ResultHttpMapping` also adds the error
   code as a `code` extension on every non-validation ProblemDetails, so the UI can tell
   "not configured" from "endpoint down" without parsing text.

## Alternatives considered

- **Queue a job for suggestions, like planning.** Rejected: it adds a job table, polling and a
  worker for a call of a few seconds, and the user waits on the same screen anyway.
- **Compute counts in the Domain.** Rejected: it duplicates `SkillMatcher`. Two counting
  implementations would drift, and the plan and the pool screen would disagree, which is the
  false-gap problem this feature fixes.
- **Let Application reference `ReqMapper.Agents`.** Rejected: it changes the dependency table
  for a convenience and exposes library internals to the app.
- **Throw `LlmNotConfiguredException` from the facade.** Rejected: an unconfigured LLM is a
  supported state (ADR 0017), and the coding rules forbid exceptions for expected flow.
- **A host port `ILlmAvailability` that the library asks.** Rejected for now: the host would
  have to repeat what DI already knows, and the two could disagree.
- **Map "not configured" to 409 or 400.** Rejected: the request is valid; a server-side
  dependency is missing. 503 says that.

## Consequences

- Easier: on-demand agents (`IWhatIfParser` on Day 6) follow the same path with no new
  infrastructure. The pool screen and the planning workflow count holders with the same code.
- Harder: a slow LLM holds one request open. The host's resilience timeout (ADR 0010) bounds it,
  and the request's cancellation token is forwarded.
- `ErrorType` gains a case. Every `switch` on it must handle `Unavailable`.
- **Enforcement:** `DependencyRuleTests` already stops Application from referencing
  `ReqMapper.Agents` and stops the Api from using library types. Unit tests cover the resolver's
  three cases (keyed, unkeyed, none). A `ResultHttpMapping` test covers 503 and the `code`
  extension. The rules text in `.claude/rules/architecture.md` and `agent-framework.md` is
  updated by the `devex-engineer` when this ADR is accepted.
