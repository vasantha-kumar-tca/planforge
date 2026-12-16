# Endpoint registry, middleware, fallback client, keyed clients (sections 2-5)

## 2. Endpoint registry (`Ai/LlmEndpointRegistry.cs`)

One `internal sealed` class that turns a model profile (its endpoint's `BaseUrl`/`ApiKey` plus
the profile's `ModelId` and capabilities) into an `IChatClient`. Every
profile is built the same way, with retries and the attempt timeout from `Llm:Resilience`:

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

Per endpoint the pipeline is **SDK client → `StructuredOutputChatClient`** (section 3); the
registry wraps every endpoint client that way.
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

Built (Day 2, with the first structured caller). An `internal sealed` `DelegatingChatClient`
constructed with the profile's `StructuredOutputSupport`, applied by `LlmEndpointRegistry` to
every endpoint client:

- `JsonSchema`: pass the request through unchanged.
- `JsonObject`: replace a schema `ResponseFormat` with `ChatResponseFormat.Json` and put the
  schema in the system message (appended to the existing one, or a new first system message).
- `None`: remove `ResponseFormat` and put the schema in the system message.

It only adapts the request. It does **not** retry, does not judge blank content, and never parses
or repairs JSON; blank content is handled by `FallbackChatClient` and the library validates every
response against its output record. Clone `ChatOptions` and the message list instead of mutating
the caller's objects.

## 4. Fallback client (`Ai/Middleware/FallbackChatClient.cs`)

A generic `IChatClient` (not a `DelegatingChatClient`: it has no single inner client) holding the
agent's ordered chain (primary, then `Fallbacks`) of per-profile clients from the registry, each
with its profile and endpoint name, model id and `ToolCalling` capability.

**Transient failures**, exactly: connection errors, attempt timeouts (the SDK's
`NetworkTimeout` expired while the caller's token is not cancelled), HTTP 408, 429, 500, 502,
503 and 504, and blank content. **Not transient**: 401, 403 and every other 4xx (400, 404,
422 ...), and caller cancellation. Not-transient failures propagate at once: no retry, no
fallback, so a wrong key or a bad request is fixed, not hidden. After the SDK's retries are
exhausted, transport failures arrive as an `AggregateException`; `LlmFailureClassifier` checks
caller cancellation first, then classifies the aggregate by its last attempt.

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

`AddPlanForgeLlm(this IServiceCollection services, IConfiguration configuration)` (called from the Api
composition root; it reads `Llm:Agents` at registration time because keyed clients need their keys then):

- registers the options, validator and registry, plus the startup probe, its result cache and
  the health check (section 7);
- builds, per chain, a `FallbackChatClient` over the registry's endpoint clients and wraps it
  with `ChatClientBuilder` adding `UseOpenTelemetry()` and `UseLogging()` (once per agent, never
  per endpoint);
- registers the unkeyed default `IChatClient` from the `Llm:Default` chain;
- for each entry in `Llm:Agents`, registers that pipeline as a keyed `IChatClient` under the agent
  name (`services.AddKeyedChatClient(AgentNames.X, ...)` or `AddKeyedSingleton<IChatClient>`).

When the LLM is not configured (section 1), it still registers the options, registry, named
"Llm" `HttpClient`, probe service (it only logs the warning), result cache (`NotConfigured`) and
health check, but no `IChatClient`.

The library's `AgentChatClientResolver` resolves the keyed client by agent name, then the unkeyed
one, otherwise `null`; it never asks for `AnyKey`. A missing client is the outcome
`LlmNotConfigured`, not an exception (ADR 0023). Infrastructure never tells the library which model it got. Check whether the pinned MAF
`ChatClientAgent` already adds function invocation before calling `UseFunctionInvocation()`;
never add it twice.
