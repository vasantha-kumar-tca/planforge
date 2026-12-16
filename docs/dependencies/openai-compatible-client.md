# Dependency evaluation: OpenAI-compatible chat client

Supports [ADR 0010](../adr/0010-openai-compatible-endpoints-with-per-agent-models.md). Evaluated
2026-11-27 with the `evaluate-dependency` checklist. **Nothing has been added to any project
yet.**

Both packages are allowed only in `PlanForge.Infrastructure`. The agents library sees nothing
but `IChatClient` from `Microsoft.Extensions.AI.Abstractions`.

## Recommendation

| Package | Version | Verdict |
|---|---|---|
| OpenAI (official .NET SDK) | 2.15.0 | **ADOPT WITH CONDITIONS** |
| Microsoft.Extensions.AI.OpenAI | 11.0.1 | **ADOPT WITH CONDITIONS** |

**Version note (2026-11-27, Day 1 plan)**: `Microsoft.Extensions.AI.OpenAI` is pinned at
**10.11.1**, not 11.0.1, so that the whole `Microsoft.Extensions.AI*` family stays on one version
that fits the 10.0.x runtime packages (`Microsoft.Extensions.AI` 11.x needs the 11.x runtime
abstractions). Reasons and sources: [day1-foundation-packages.md](day1-foundation-packages.md).
10.11.1 needs `OpenAI` >= 2.14.0, so `OpenAI` stays at 2.15.0.

## OpenAI .NET SDK

```
Package: OpenAI 2.15.0   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: one client for every OpenAI-compatible endpoint (DeepSeek, Gemini's
  OpenAI layer, a LiteLLM proxy, Ollama). A hand-written HttpClient would re-implement the
  Chat Completions wire format, streaming, tool calls and retries.
Licence: MIT (https://github.com/openai/openai-dotnet).
Maintenance: owned by OpenAI; 2.15.0 on 2026-11-05, 2.14.0 in September, 2.13.0 in August,
  roughly monthly; ~102 M downloads; 48 open issues
  (https://www.nuget.org/packages/OpenAI/).
Compatibility: targets net8.0 and netstandard2.0; net10.0 is computed compatible.
Footprint: System.ClientModel (>= 1.16.0) on net10.0; on net8.0 also
  System.Diagnostics.DiagnosticSource and System.Net.ServerSentEvents.
Allowed in: PlanForge.Infrastructure.
Conditions: base URL through OpenAIClientOptions.Endpoint, key through ApiKeyCredential,
  never logged. The SDK retries 408, 429, 500, 502, 503 and 504 with exponential backoff
  (three extra attempts by default); set the retry policy from
  Llm:Resilience:MaxRetriesPerEndpoint and the network timeout from AttemptTimeout so the
  bounds in ADR 0010 hold. Pin the version that Microsoft.Extensions.AI.OpenAI requires.
```

## Microsoft.Extensions.AI.OpenAI

```
Package: Microsoft.Extensions.AI.OpenAI 11.0.1   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: the AsIChatClient() adapter from the OpenAI SDK's ChatClient to
  IChatClient. Writing our own adapter means mapping messages, tool calls, streaming updates
  and usage by hand, and keeping it current.
Licence: MIT (Microsoft, https://www.nuget.org/packages/Microsoft.Extensions.AI.OpenAI/).
Maintenance: owned by Microsoft; 11.0.1 on 2026-11-21, 11.0.0 on 2026-11-10, 10.11.x and
  10.10.x in the previous three months; ~35 M downloads.
Compatibility: net10.0 build. Its own 11.x line, separate from the 10.0.x runtime packages
  (ADR 0010 clarifies ADR 0006 on this).
Footprint: Microsoft.Extensions.AI.Abstractions (>= 11.0.1) and OpenAI (>= 2.15.0).
Allowed in: PlanForge.Infrastructure.
Conditions: pin the Microsoft.Extensions.AI* version that the chosen Microsoft Agent
  Framework release needs, so Abstractions is one version across the solution (central
  transitive pinning is on in Directory.Packages.props). Confirm in the provider spike which
  exception types reach FallbackChatClient through AsIChatClient().
```

## Rejected

- **Native provider SDKs** (for example `Google.GenAI`): provider-specific code and one SDK per
  provider; ADR 0010 explains why one OpenAI-compatible client is enough.
- **Azure.AI.OpenAI**: adds Azure authentication and deployment concepts on top of the same
  SDK; not needed for plain OpenAI-compatible endpoints.
- **Polly / Microsoft.Extensions.Http.Resilience**: the SDK's retry policy already covers the
  transient HTTP cases; a second layer would retry twice.
