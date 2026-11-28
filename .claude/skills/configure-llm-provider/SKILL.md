---
name: configure-llm-provider
description: Host LLM setup in ReqMapper.Infrastructure - validated generic OpenAI-compatible endpoints, per-agent fallback client as keyed IChatClient, user-secrets config, startup probe. No provider-named code.
context: fork
agent: ai-agent-engineer
---

# Configure LLM endpoints and per-agent clients

## Task

$ARGUMENTS

Location: `src/App/ReqMapper.Infrastructure/Ai/`. ADRs: 0003 (`IChatClient` is the only way to a
model), 0010 (OpenAI-compatible endpoints, model per agent), 0015 (external-tool checks), 0017
(LLM config is opt-in, lives in user secrets). Read 0010 and 0017 first; this recipe is how, not why.

**One concept: an OpenAI-compatible endpoint.** DeepSeek, Gemini, LiteLLM or Ollama are
configuration entries, never classes, enums, `switch` cases or `if` branches. A quirk is a
capability flag. Never write a provider name in C#; add a capability instead.

Check docs for the versions pinned in `Directory.Packages.props` (`OpenAI`,
`Microsoft.Extensions.AI.OpenAI`, `Microsoft.Extensions.AI`) before coding. A new package goes
through `evaluate-dependency` first; pin versions centrally.

## Reference (read the part you need before editing; they hold the full rules)

- [reference/options-validation.md](reference/options-validation.md): option classes, all-or-nothing
  rule (ADR 0017), every startup validation rule, external-tools startup failures, worst-case
  latency, `AgentDescriptor`.
- [reference/client-pipeline.md](reference/client-pipeline.md): endpoint registry and retries,
  `StructuredOutputChatClient`, `FallbackChatClient` (transient vs not), keyed per-agent
  registration.
- [reference/config-probe-tests.md](reference/config-probe-tests.md): user secrets, startup probe
  and health check, the test list, verify step.

## Non-negotiables

- Options bound with `ValidateOnStart()`; LLM sections all empty = not configured (valid), any
  content = every rule applies. Property is `Fallbacks`; a test binds the ADR JSON.
- SDK `ClientRetryPolicy` retries HTTP failures; `FallbackChatClient` alone moves to the next
  endpoint and retries blank content. No Polly, no hand-written HTTP retry loop.
- OpenTelemetry and logging wrap the per-agent fallback client once, never each endpoint client.
- Never write keys to a file; checked-in settings hold only `Resilience` and `StartupProbe`.
- Only the startup probe calls a model; health reads a cache. Never block startup on reachability.
- Tests use fakes, no network. Verify: `dotnet build ReqMapper.slnx`, `dotnet test --solution
  ReqMapper.slnx`, and `DependencyRuleTests` show no provider package in `src/Agents/**`.
