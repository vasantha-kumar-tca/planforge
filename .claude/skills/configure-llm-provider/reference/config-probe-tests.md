# Configuration, startup probe, tests, verify (sections 6-8)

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
  out of `ExecuteAsync`. When the LLM is not configured, there is nothing to probe: the service
  only logs the one warning and the cache reports `NotConfigured`. Options, registry, "Llm"
  `HttpClient`, probe, cache and health check stay registered; no `IChatClient`.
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
