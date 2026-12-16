# 0003. LLM access through Microsoft.Extensions.AI IChatClient

- **Status**: Superseded in part by [0010](0010-openai-compatible-endpoints-with-per-agent-models.md)
  (the single-provider registration is replaced by OpenAI-compatible endpoints with a model per
  agent; "all model access goes through `IChatClient`" still stands)
- **Date**: 2026-11-26

## Context

We start with zero-cost models (GitHub Models or local Ollama) and may move to Azure AI
Foundry. Switching providers must not touch agent code.

## Decision

All model access goes through `Microsoft.Extensions.AI.IChatClient`. The agents library only
resolves `IChatClient` from DI. `PlanForge.Infrastructure` registers the concrete provider from
configuration (provider name, endpoint, model ID in a validated options class).

## Alternatives considered

- **Provider SDKs directly in agents**: ties agent code to one vendor.
- **Our own LLM abstraction**: duplicates what `Microsoft.Extensions.AI` already standardises
  and what Microsoft Agent Framework is built on.

## Consequences

- Positive: switching provider is configuration only; tests use a fake `IChatClient`;
  middleware (logging, OpenTelemetry, caching) plugs into the chat client pipeline.
- Negative: provider-specific features must be reached through `Microsoft.Extensions.AI`
  options or not at all.
- Enforcement: code review; the agents library has no provider package references.
