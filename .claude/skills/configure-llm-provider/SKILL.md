---
name: configure-llm-provider
description: AI-agent-engineer recipe for the host-side LLM setup in ReqMapper.Infrastructure - generic OpenAI-compatible endpoints from validated options (ValidateOnStart), opt-in LLM configuration kept in user secrets, SDK retries (plus a StructuredOutputChatClient per endpoint once its first caller exists), a FallbackChatClient per agent registered as a keyed IChatClient, logging/OpenTelemetry, and a background startup endpoint check. No provider-named code; endpoint and model choice never leak into the agents library.
context: fork
agent: ai-agent-engineer
---

# Configure LLM endpoints and per-agent clients

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `src/App/ReqMapper.Infrastructure/Ai/`. Decision records: ADR 0003 (`IChatClient` is
the only way to a model), ADR 0010 (OpenAI-compatible endpoints, model per agent) and, for the
checks that involve external tools, ADR 0015, and ADR 0017 (LLM configuration is opt-in and
lives in user secrets). Read ADR 0010 and ADR 0017 before you start; this recipe is how to build
them, not why.

**One concept: an OpenAI-compatible endpoint.** DeepSeek, Gemini, a LiteLLM proxy or Ollama are
configuration entries, never classes, enums, `switch` cases or `if` branches. A quirk is a
capability flag. If you feel the need to write a provider name in C#, add a capability instead.

Check the current docs for the pinned versions in `Directory.Packages.props` before writing
code (`OpenAI` SDK, `Microsoft.Extensions.AI.OpenAI`, `Microsoft.Extensions.AI`). A new package
goes through `evaluate-dependency` (architect) first; pin versions centrally.

## 1. Options (`Ai/Options/`)

```csharp
public sealed class LlmOptions
{
    public const string SectionName = "Llm";
    public Dictionary<string, LlmEndpointOptions> Endpoints { get; init; } = [];
    public LlmRouteOptions? Default { get; init; }    // null only when not configured (ADR 0017)
    public Dictionary<string, LlmRouteOptions> Agents { get; init; } = [];   // key: AgentNames.*
    public LlmResilienceOptions Resilience { get; init; } = new();
    public LlmStartupProbeOptions StartupProbe { get; init; } = new();
}

public sealed class LlmEndpointOptions
{
    public required Uri BaseUrl { get; init; }
    public required string ApiKey { get; init; }        // user secrets / env vars only, always required
    public required string Model { get; init; }         // endpoint default model
    public StructuredOutputSupport StructuredOutput { get; init; } = StructuredOutputSupport.JsonSchema;
    public bool ToolCalling { get; init; }
}

public enum StructuredOutputSupport { JsonSchema, JsonObject, None }

public sealed class LlmRouteOptions
{
    public required string Endpoint { get; init; }
    public string? Model { get; init; }                  // null: the endpoint's Model
    public List<LlmFallbackOptions> Fallbacks { get; init; } = [];   // ordered; name matches ADR 0010 JSON
}

public sealed class LlmFallbackOptions
{
    public required string Endpoint { get; init; }
    public string? Model { get; init; }
}

public sealed class LlmResilienceOptions
{
    public int MaxRetriesPerEndpoint { get; init; } = 2;                       // per endpoint, not per chain
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(120); // one attempt, not the whole call
}

public sealed class LlmStartupProbeOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(15);         // the whole probe, all endpoints
}
```

**All or nothing (ADR 0017).** When `Llm:Endpoints`, `Llm:Default` and `Llm:Agents` are all
empty, the LLM is *not configured*. That is valid: the app starts, logs one warning naming the
settings to set, registers no `IChatClient`, and the endpoint status reports `NotConfigured`.
As soon as any of the three has content, every rule below applies in full, with no exceptions.
So `Default` is optional only in the not-configured case; otherwise it is required.

The property is `Fallbacks` (plural) because the configuration key is `Fallbacks`. A name that
does not match binds silently to an empty list, so a test binds the ADR's JSON and asserts the
chain (section 8).

Bind with `AddOptions<LlmOptions>().BindConfiguration(LlmOptions.SectionName)`, an
`IValidateOptions<LlmOptions>` validator, and `.ValidateOnStart()`. The validator rejects, with a
message naming the offending config path:

- a partial configuration: `Llm:Default` missing while `Llm:Endpoints` or `Llm:Agents` has
  content, or `Llm:Default` / `Llm:Agents` present while `Llm:Endpoints` is empty (their routes
  name unknown endpoints);
- a route (default, agent or fallback entry) that references an unknown endpoint;
- a missing model after falling back to the endpoint's `Model`;
- a `BaseUrl` that is not an absolute `http`/`https` URI;
- a missing or blank `ApiKey` on any endpoint (local servers that ignore keys get any
  placeholder value from user secrets, so the rule has no exceptions);
- an `Agents` key that is not a known agent name (`AgentNames` from Abstractions);
- an agent whose `AgentDescriptor` has `RequiresToolCalling: true` but whose chain (primary +
  `Fallbacks`, or `Default` if it has no entry) contains no endpoint with `ToolCalling: true`;
- `Resilience:MaxRetriesPerEndpoint` outside 0 to 5 (inclusive), or `Resilience:AttemptTimeout`
  that is zero, negative or longer than 10 minutes;
- `StartupProbe:Timeout` that is zero, negative or longer than 2 minutes.

The `Resilience` and `StartupProbe` rules apply even when the LLM is not configured, because
those sections are checked in.

The external-tools validator (`ExternalToolsOptions`, in `Infrastructure/Agents/ExternalTools/`,
ADR 0015) adds the startup failures that cross both sections. Startup fails when:

- `ExternalTools` grants tools to an agent with no `ToolCalling: true` endpoint in its `Llm`
  chain, even if the agent does not require tool calling (GapRiskReviewer);
- `ExternalTools` names an unknown agent, or an agent whose `AgentDescriptor` has
  `AcceptsExternalTools: false`;
- a server `Url` is missing or not `http`/`https` (stdio fails), or an `AllowedUrlHosts` entry
  contains a scheme or path.

Only logged, not fatal: a listed tool the server does not offer, and an endpoint that fails the
startup probe (reported unhealthy, section 7).

**Worst-case latency** of one agent call is bounded by this configuration, not by code
(ADR 0010): (blank-content retries + 1) × (HTTP retries + 1) × `AttemptTimeout` × chain length,
plus backoff. Both retry counts are `MaxRetriesPerEndpoint`, and they multiply because each
blank-content retry (section 4) is a new call with its own HTTP retries. Defaults, two
endpoints: 3 × 3 × 120 s × 2 ≈ 36 minutes plus backoff. The caller's cancellation token ends a
call earlier. The validation ranges above are what keep this bound finite; do not widen them
without a new decision.

**Which agents need tools** is declared by the library, not by configuration:
`ReqMapper.Agents.Abstractions` publishes
`AgentDescriptor(Name, RequiresToolCalling, AcceptsExternalTools)` for each agent through
`AgentCatalog.All`, next to `AgentNames`. The validators read those descriptors for the rules
above; at runtime the fallback client (section 4) skips non-`ToolCalling` endpoints whenever
`ChatOptions.Tools` is set. Never add a `RequiresTools` setting to `Llm:Agents`.

## 2. Endpoint registry (`Ai/LlmEndpointRegistry.cs`)

One `internal sealed` class that turns an endpoint name + model into an `IChatClient`. Every
endpoint is built the same way, with retries and the attempt timeout from `Llm:Resilience`:

```csharp
var client = new OpenAIClient(
    new ApiKeyCredential(endpoint.ApiKey),
    new OpenAIClientOptions
    {
        Endpoint = endpoint.BaseUrl,
        RetryPolicy = new ClientRetryPolicy(resilience.MaxRetriesPerEndpoint),
        NetworkTimeout = resilience.AttemptTimeout,
    });
IChatClient endpointClient = client.GetChatClient(model).AsIChatClient();
```

Per endpoint the pipeline is exactly the **SDK client**. From Day 2, when the first structured
agent call exists, it becomes **SDK client → `StructuredOutputChatClient`** (section 3).
OpenTelemetry and logging are **not** added here; they wrap the per-agent fallback client once
(section 5), so one agent call is one logical span with its attempts tagged inside it.

**Retries are decided (ADR 0010), not a choice:**

- HTTP-level transient failures (section 4) are retried by the SDK's `ClientRetryPolicy` on the
  same endpoint, up to `MaxRetriesPerEndpoint`, with backoff and `Retry-After`. No Polly, no
  `Microsoft.Extensions.Http.Resilience`, no hand-written HTTP retry loop.
- Blank content in a successful response is invisible to the SDK, so `FallbackChatClient`
  retries it on the same endpoint up to `MaxRetriesPerEndpoint` with its own counter, then moves
  on (section 4).
- Moving to the next endpoint is only ever done by `FallbackChatClient`.

Confirm the `ClientRetryPolicy` constructor and `NetworkTimeout` against the pinned `OpenAI` /
`System.ClientModel` versions before writing code, and confirm which status codes the policy
retries by default; if they differ from the list in section 4, subclass `ClientRetryPolicy`
(override its retry decision) rather than adding another retry layer.

## 3. Structured output middleware (`Ai/Middleware/StructuredOutputChatClient.cs`)

Build this with its first caller (Day 2), not before: no middleware without a caller. Until
then `StructuredOutput` is still bound and validated (section 1), because it is part of the
endpoint shape.

A generic `DelegatingChatClient` constructed with the endpoint's `StructuredOutputSupport`:

- `JsonSchema`: pass the request through unchanged.
- `JsonObject`: replace a schema `ResponseFormat` with `ChatResponseFormat.Json` and add the
  schema to the system message.
- `None`: remove `ResponseFormat` and add the schema to the system message.

It only adapts the request. It does **not** retry, does not judge blank content, and never parses
or repairs JSON; blank content is handled by `FallbackChatClient` and the library validates every
response against its output record. Clone `ChatOptions` and the message list instead of mutating
the caller's objects.

## 4. Fallback client (`Ai/Middleware/FallbackChatClient.cs`)

A generic `IChatClient` (not a `DelegatingChatClient`: it has no single inner client) holding the
agent's ordered chain (primary, then `Fallbacks`) of per-endpoint clients from the registry, each
with its endpoint name, model and `ToolCalling` capability.

**Transient failures**, exactly: connection errors, attempt timeouts (the SDK's
`NetworkTimeout` expired while the caller's token is not cancelled), HTTP 408, 429, 500, 502,
503 and 504, and blank content. **Not transient**: 401, 403 and every other 4xx (400, 404,
422 ...), and caller cancellation. Not-transient failures propagate at once: no retry, no
fallback, so a wrong key or a bad request is fixed, not hidden.

For each entry in order:

1. **Capability skip**: if `ChatOptions.Tools` is non-empty and the entry has
   `ToolCalling: false`, skip it. If no entry qualifies, throw a clear exception naming the agent.
2. **Call** the entry. HTTP-level transient failures have already been retried by the SDK
   (section 2); when one still surfaces, move to the next entry.
3. **Blank content**: a successful response with no text to a structured request is retried on
   the same entry up to `MaxRetriesPerEndpoint` (a counter separate from the SDK's), then the
   next entry is tried.
4. When the whole chain fails, throw the last error.

- Streaming: fall back only before the first update has been yielded; after that, propagate.
- Log every attempt, retry, skip and fallback with endpoint name, model, attempt number and
  reason (never the key or prompt content) and tag the current activity, so a trace shows which
  endpoint answered.

## 5. Keyed per-agent clients (`Ai/ServiceCollectionExtensions.cs`)

`AddReqMapperLlm(this IServiceCollection services)` (called from the Api composition root):

- registers the options, validator and registry, plus the startup probe, its result cache and
  the health check (section 7);
- builds, per chain, a `FallbackChatClient` over the registry's endpoint clients and wraps it
  with `ChatClientBuilder` adding `UseOpenTelemetry()` and `UseLogging()` (once per agent, never
  per endpoint);
- registers the unkeyed default `IChatClient` from the `Llm:Default` chain;
- for each entry in `Llm:Agents`, registers that pipeline as a keyed `IChatClient` under the agent
  name (`services.AddKeyedChatClient(AgentNames.X, ...)` or `AddKeyedSingleton<IChatClient>`).

When the LLM is not configured (section 1), it registers only the options, the probe result
cache (state `NotConfigured`) and the health check: no registry, no probe run, no `IChatClient`.

The agents library resolves the keyed client by agent name and falls back to the unkeyed one;
Infrastructure never tells the library which model it got. Check whether the pinned MAF
`ChatClientAgent` already adds function invocation before calling `UseFunctionInvocation()`;
never add it twice.

## 6. Configuration and secrets

Checked-in `appsettings*.json` contain no LLM endpoints and no routes (ADR 0017). They hold
only `Llm:Resilience` and `Llm:StartupProbe`, whose defaults are safe for everyone.

`Llm:Endpoints`, `Llm:Default` and `Llm:Agents` all live in user secrets (or environment
variables), not only the keys. The template is `docs/setup/llm-user-secrets.example.json`:
base URLs, models, capabilities and routes, never keys. It is applied with one command; then
the user sets each key. You never write a key to a file:

```
dotnet user-secrets init --project src/App/ReqMapper.Api
Get-Content docs/setup/llm-user-secrets.example.json -Raw | dotnet user-secrets set --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Endpoints:Gemini:ApiKey" "<key>" --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Endpoints:DeepSeek:ApiKey" "<key>" --project src/App/ReqMapper.Api
```

A new endpoint (for example a LiteLLM proxy) is added to the example file first, then its key
is set the same way. Environment variable form: `Llm__Endpoints__Gemini__ApiKey`. Document the setup in the root
README "Run it" section (the docs owner edits the README if you are told not to touch docs).

## 7. Startup endpoint check (`Ai/LlmEndpointProbe.cs`, `Ai/LlmEndpointHealthCheck.cs`)

Model calls cost money and quota, so only the startup probe calls a model, once per start;
health polling never does. The check is split in two:

- **Probe, once at startup, in the background**: a `BackgroundService` sends one tiny chat
  completion (one short user message, `MaxOutputTokens` set to a small named constant) to each
  configured endpoint, through the registry's endpoint client. Endpoints are probed in parallel,
  all under `Llm:StartupProbe:Timeout`, and once each, however many routes use them. Any HTTP
  success counts as reachable; the content is not judged. The outcome per endpoint name
  (reachable or not, the failure category such as timeout or HTTP status, the probe time from
  `TimeProvider` and the duration) goes into a singleton result cache. A failing endpoint is
  logged (endpoint name and failure category). The probe never blocks startup and never throws
  out of `ExecuteAsync`. When the LLM is not configured, there is nothing to probe: the cache
  reports `NotConfigured`.
- **Health check, from the cache**: an `IHealthCheck` registered with `AddHealthChecks()` only
  reads the cache and never calls a model, so health polling costs nothing. Each endpoint is
  reported by name, an unreachable one as unhealthy (ADR 0010). The overall status is
  `Healthy` if the LLM is not configured or every endpoint is reachable, `Degraded` if the default chain has a reachable
  entry but some endpoint does not, `Unhealthy` if no entry of the default chain is reachable,
  and `Degraded` with "probe not finished" while the startup probe is still running.

Never block or fail startup on a network error, because a failing endpoint's fallbacks may still serve:
options validation fails startup, reachability is reported. Never include keys, prompts or
response bodies in the cache or the result. A fresh reachability check means restarting the
app; do not add a re-probe timer without a decision.

## 8. Tests (`tests/ReqMapper.Infrastructure.Tests/Ai/`)

No network calls. Use a fake `IChatClient` for middleware and a fake `HttpMessageHandler`
(through `OpenAIClientOptions.Transport = new HttpClientPipelineTransport(new HttpClient(handler))`)
where the real SDK client is exercised.

- **Options validation**: each rejection rule in section 1 has its own test (including the
  `AgentDescriptor` tool-calling rule), plus a valid multi-endpoint config with per-agent
  routes and fallbacks. All three sections empty is valid (not configured); each partial
  configuration is rejected. The `ExternalToolsOptions` rules in section 1 each have their own test
  too. `Resilience` ranges are tested at their boundaries:
  `MaxRetriesPerEndpoint` -1 and 6 rejected, 0 and 5 accepted; `AttemptTimeout` zero, negative
  and 10 minutes plus one second rejected, exactly 10 minutes accepted; `StartupProbe:Timeout`
  zero and 2 minutes plus one second rejected, exactly 2 minutes accepted.
- **Options binding**: binding the ADR 0010 JSON example yields the `Fallbacks` lists in order
  (guards against a property name that silently binds to an empty list) and the `Resilience`
  values; an absent `Resilience` section gives the defaults (2 retries, 120 s).
- **Registry**: base URL, model and `Authorization` header reach the fake handler; the same code
  path serves every endpoint; a 503 then 200 from the fake handler succeeds on the same endpoint
  within `MaxRetriesPerEndpoint`.
- **Structured output middleware** (with the middleware, Day 2): `JsonSchema` passes through; `JsonObject` sends JSON mode
  with the schema in the system message; `None` drops the format; a blank response is passed
  through unchanged (no retry here); the caller's `ChatOptions` are not mutated.
- **Fallback client**:
  - 408, 429, 500, 502, 503, 504, a connection error and an attempt timeout each move to the
    next entry, in chain order (one `[Theory]` row per status code);
  - 401, 403 and another 4xx (400, 404, 422) propagate at once and the next entry is never
    called; caller cancellation propagates without fallback;
  - blank content is retried on the same entry exactly `MaxRetriesPerEndpoint` times, then the
    next entry answers; a non-blank answer during the retries stops them;
  - a request with tools skips non-`ToolCalling` entries; no qualifying entry gives a clear error
    naming the agent; the whole chain failing throws the last error;
  - streaming does not fall back after the first update.
- **Keyed registration**: an agent with a route gets its own client; an agent without one gets
  the default; OpenTelemetry and logging wrap the fallback client, not each endpoint client;
  not configured registers no `IChatClient`.
- **Startup probe**: each configured endpoint receives exactly one minimal request, even when
  several routes share it; a reachable endpoint, a timeout and a failing status are each stored
  in the cache by endpoint name; host start completes while a probe is still blocked; no key or
  response body is stored.
- **Health check**: reports healthy, degraded and unhealthy from a pre-filled cache, by endpoint
  name; reports "probe not finished" before the probe completes; running the health check
  several times sends no request to the fake handler or fake `IChatClient`.

## Verify

`dotnet build ReqMapper.slnx` and `dotnet test --solution ReqMapper.slnx` green;
`DependencyRuleTests` still show no OpenAI, provider or `ModelContextProtocol*` package
referenced from `src/Agents/**`.
