# 0010. OpenAI-compatible endpoints, with a model chosen per agent

- **Status**: Accepted; superseded in part by
  [ADR 0030](0030-named-model-profiles-and-checked-in-llm-settings.md) (the configuration shape
  of endpoints, routes and fallbacks, and the probe per endpoint; the rest stands)
- **Date**: 2026-11-27
- **Supersedes in part**: [ADR 0003](0003-llm-access-through-ichatclient.md). Its
  single-provider registration (provider name, endpoint, model) is replaced by the endpoints and
  per-agent chains below; its rule that all model access goes through `IChatClient` stands.

## Context

[ADR 0003](0003-llm-access-through-ichatclient.md) puts all model access behind
`Microsoft.Extensions.AI.IChatClient` and registers one provider from configuration. It names
GitHub Models and Ollama as the starting providers. The user has DeepSeek and Google Gemini API
keys, wants to try both before choosing defaults, and may later route everything through a
[LiteLLM proxy](https://docs.litellm.ai/docs/simple_proxy). Agents have different needs: the
Requirements Analyst runs once per document chunk (hundreds of calls, so cheap and fast
matters), while the Solution Architect runs once and needs the strongest reasoning. Remote
endpoints also fail: rate limits, timeouts and outages must not end a long planning run.

All three speak the OpenAI Chat Completions protocol:

- DeepSeek: `https://api.deepseek.com` ([quick start](https://api-docs.deepseek.com/)). JSON
  output is documented only as `response_format: json_object`, not `json_schema`, and may return
  blank content ([JSON output](https://api-docs.deepseek.com/guides/json_mode)).
- Gemini: `https://generativelanguage.googleapis.com/v1beta/openai/`, with function calling and
  structured output; the layer is labelled beta ([OpenAI compatibility](https://aistudio.google.com/docs/openai)).
- LiteLLM proxy: port 4000 by default; OpenAI clients use its `/v1` base URL with the proxy's
  master key or a virtual key created from it ([client usage](https://docs.litellm.ai/docs/proxy/user_keys)).
  Model names are the aliases in the proxy's `config.yaml`. LiteLLM does not add `json_schema`
  to models that lack it ([JSON mode](https://docs.litellm.ai/docs/completion/json_mode)).

So the differences that matter are capabilities of an endpoint and model, not provider names.

## Decision

`IChatClient` stays the only way to a model. The agents library never chooses an endpoint,
model or fallback; it only says which of its agents need tool calling.

- **One concept: an OpenAI-compatible endpoint.** No provider classes, enums or branches named
  after DeepSeek, Gemini or LiteLLM. `ReqMapper.Infrastructure` builds every client the same way:
  the OpenAI .NET SDK with `OpenAIClientOptions.Endpoint` = base URL, then
  `GetChatClient(model).AsIChatClient()` from `Microsoft.Extensions.AI.OpenAI` (both MIT,
  Infrastructure only; [dependency evaluation](../dependencies/openai-compatible-client.md)).
- **Configuration** (validated options, `ValidateOnStart`):
  - `Llm:Endpoints:<Name>`: `BaseUrl`, `ApiKey` (required), default `Model`,
    `StructuredOutput` (`JsonSchema` default, `JsonObject`, `None`), `ToolCalling` (`true|false`,
    default `false`, so support is a deliberate claim).
  - `Llm:Default` and `Llm:Agents:<AgentName>`: `Endpoint`, optional `Model`, optional ordered
    `Fallbacks` (each `Endpoint` + optional `Model`). Agents without an entry use `Llm:Default`.
  - `Llm:Resilience`: `MaxRetriesPerEndpoint` (default 2), `AttemptTimeout` (default 120 s).
    Both are validated at startup like the rest (`MaxRetriesPerEndpoint` from 0 to 5,
    `AttemptTimeout` greater than zero and at most 10 minutes).
  - Worst-case latency of one call is bounded by configuration: (blank-content retries + 1) ×
    (HTTP retries + 1) × `AttemptTimeout` × chain length, plus backoff. Each blank-content
    retry is a new call with its own HTTP retries, so the two retry counts multiply. With the
    defaults (2 and 2, 120 s, two endpoints) that is 3 × 3 × 120 s × 2 ≈ 36 minutes (plus
    backoff). The caller's cancellation token still ends a call earlier.
- **Keys**: every configured endpoint must have a non-empty `ApiKey`; there is no keyless mode,
  also not for local servers. Keys come only from user secrets or environment variables
  (`Llm__Endpoints__Gemini__ApiKey`), never from `appsettings*.json`, and are never logged.
- **Structured output is a capability.** A generic `StructuredOutputChatClient`
  (`DelegatingChatClient`) reads the endpoint's mode: `JsonSchema` passes through; `JsonObject`
  sends JSON mode with the schema in the system message; `None` drops the response format and
  puts the schema in the system message. The library always asks the same way and validates
  every response against its output record.
- **Retry, then fall back (Chain of Responsibility).** Each agent gets one
  `FallbackChatClient`: an `IChatClient` holding its ordered chain (primary, then `Fallbacks`).
  - *HTTP-level transient failures* (connection errors, attempt timeouts, HTTP 408, 429, 500,
    502, 503, 504) are retried by the SDK's own `ClientRetryPolicy` up to
    `MaxRetriesPerEndpoint`, with backoff and `Retry-After`; no extra retry package.
  - *Blank content* in a successful response is invisible at HTTP level, so `FallbackChatClient`
    retries it on the same endpoint up to the same `MaxRetriesPerEndpoint`, with its own counter
    that counts blank content only.
  - When either budget is used up, the next endpoint in the chain is tried.
  - `StructuredOutputChatClient` never retries; it only adapts the request and response.
  - *No retry and no fallback* for 401, 403, every other 4xx (400, 404, 422 ...) and caller
    cancellation. They fail at once, so a bad request or wrong key is fixed, not hidden.
  - *Capability skip*: a request with `ChatOptions.Tools` skips endpoints with
    `ToolCalling: false`.
  - *Streaming*: fallback happens only before the first update; a stream that fails midway
    surfaces the error.
  - When the whole chain fails, the last error is thrown.
- **Which agents need tools.** `ReqMapper.Agents.Abstractions` publishes agent names and
  `AgentDescriptor(Name, RequiresToolCalling)` for each agent
  ([ADR 0015](0015-external-mcp-tools-through-a-host-port.md) adds `AcceptsExternalTools`). At
  startup, validation fails if an agent that requires tools has no endpoint with
  `ToolCalling: true` in its chain, or if `Llm:Agents` names an unknown agent.
- **Wiring**: per endpoint, SDK client → `StructuredOutputChatClient`; per agent, the
  `FallbackChatClient` wrapped by `ChatClientBuilder` with OpenTelemetry and logging. It is
  registered as a keyed `IChatClient` under the agent's name; the default chain is the unkeyed
  client. The library resolves the keyed client and falls back to the unkeyed one.
- **Observability**: every attempt logs and tags its activity with endpoint name, model, attempt
  number, and the reason for any retry, skip or fallback, so a trace shows which endpoint
  answered.
- **Startup check**: once at startup, a hosted service sends one minimal request to each
  configured endpoint and caches the result per endpoint. The health check endpoint reports the
  cached results and never calls a model per probe, so health polling costs nothing. A failing
  endpoint is logged and reported unhealthy; it does not stop the app, because its fallbacks
  may still serve.
- **Versions** (clarifies [ADR 0006](0006-strict-build-and-sdk.md) without editing it): its
  "`Microsoft.*` runtime packages stay on 10.0.x" covers runtime, ASP.NET Core and EF Core
  packages. `Microsoft.Extensions.AI*` has its own 11.x line; we pin the version the Microsoft
  Agent Framework release needs.

Example (`appsettings.Development.json`). Model names are examples only; defaults are chosen
after the provider spike. Keys come from user secrets; the LiteLLM key is the proxy's master
key (the proxy is started with `LITELLM_MASTER_KEY`) or a virtual key created with it.

```json
"Llm": {
  "Endpoints": {
    "DeepSeek": { "BaseUrl": "https://api.deepseek.com", "Model": "deepseek-chat", "StructuredOutput": "JsonObject", "ToolCalling": true },
    "Gemini":   { "BaseUrl": "https://generativelanguage.googleapis.com/v1beta/openai/", "Model": "gemini-flash-latest", "StructuredOutput": "JsonSchema", "ToolCalling": true },
    "LiteLlm":  { "BaseUrl": "http://localhost:4000/v1", "Model": "analyst-fast", "StructuredOutput": "JsonObject", "ToolCalling": false }
  },
  "Default": { "Endpoint": "Gemini", "Fallbacks": [ { "Endpoint": "DeepSeek" } ] },
  "Agents": {
    "RequirementsAnalyst": { "Endpoint": "DeepSeek", "Fallbacks": [ { "Endpoint": "Gemini" } ] },
    "SolutionArchitect":   { "Endpoint": "Gemini", "Model": "gemini-pro-latest", "Fallbacks": [ { "Endpoint": "DeepSeek" } ] }
  },
  "Resilience": { "MaxRetriesPerEndpoint": 2, "AttemptTimeout": "00:02:00" }
}
```

Ollama or any other OpenAI-compatible server is one more `Endpoints` entry.

## Alternatives considered

- **Provider-specific adapters** (a `DeepSeekChatClient`, a `Provider` enum): every new provider
  or a move to LiteLLM means new code. Capabilities cover the same quirks with configuration.
- **Native SDKs per provider** (`Google.GenAI`,
  [API](https://googleapis.github.io/dotnet-genai/api/Microsoft.Extensions.AI.GoogleGenAIExtensions.html)):
  provider code and a second SDK for little v1 gain.
- **LiteLLM as the only route, using its own fallbacks**: supported as an endpoint, but not
  required; a newcomer runs the app with one key and no extra service.
- **Polly / `Microsoft.Extensions.Http.Resilience` for retries**: a new package for what the
  SDK's retry policy already does; it would also retry twice if not carefully switched off.
- **Capability declared by the host per agent** (`RequiresTools` in configuration): it drifts
  from the code. The library knows which of its agents call tools.
- **One global model, as in ADR 0003**: the strongest model's cost on hundreds of map calls.
- **`ChatOptions.ModelId` on one shared client**: cannot cross endpoints (URL and key differ).

## Consequences

- Positive: endpoint, model, capabilities and fallback per agent are configuration; switching to
  LiteLLM is a config change; tests use fake `IChatClient`s for each chain member.
- Negative: beta layers and schema-in-prompt are less reliable than native `json_schema`; a
  wrong `StructuredOutput` value fails at runtime. A fallback may answer with a weaker model,
  visible only in traces and logs.
- Follow-ups: provider spike (structured output and MAF tool calling per endpoint, the
  exception types `AsIChatClient()` surfaces, default models) before Day 4; check LiteLLM's
  `/v1` base path.
- Enforcement: `DependencyRuleTests` (no provider package in `src/Agents/**`); startup options
  validation; unit tests for error classification, skip and chain order; review that no key is in
  `appsettings*.json` and no type or branch is named after a provider.
