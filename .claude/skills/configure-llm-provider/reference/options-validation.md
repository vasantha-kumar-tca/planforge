# Options and startup validation (sections 1)

## 1. Options (`Ai/Options/`)

```csharp
public sealed class LlmOptions
{
    public const string SectionName = "Llm";
    public Dictionary<string, LlmEndpointOptions> Endpoints { get; init; } = [];
    public Dictionary<string, LlmModelProfileOptions> Models { get; init; } = [];
    public LlmRouteOptions? Default { get; init; }
    public Dictionary<string, LlmRouteOptions> Agents { get; init; } = [];   // key: AgentNames.*
    public LlmResilienceOptions Resilience { get; init; } = new();
    public LlmStartupProbeOptions StartupProbe { get; init; } = new();
    // IsConfigured: any endpoint has a non-blank ApiKey. HasShape: any endpoint, model or route is set.
}

public sealed class LlmEndpointOptions        // a connection only
{
    public required Uri BaseUrl { get; init; }          // checked in
    public string? ApiKey { get; init; }                // the only secret: user secrets / .env.llm
}

public sealed class LlmModelProfileOptions    // role name (Fast, Reasoning), never a provider
{
    public required string Endpoint { get; init; }      // endpoint name
    public required string ModelId { get; init; }       // name the endpoint knows (e.g. a LiteLLM alias)
    public StructuredOutputSupport StructuredOutput { get; init; } = StructuredOutputSupport.JsonSchema;
    public bool ToolCalling { get; init; }
}

public enum StructuredOutputSupport { JsonSchema, JsonObject, None }

public sealed class LlmRouteOptions
{
    public required string Model { get; init; }                      // a profile name
    public List<string> Fallbacks { get; init; } = [];               // ordered profile names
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

**Not configured = no key (ADR 0030).** When no endpoint has a non-blank `ApiKey`, the LLM is
*not configured*. That is valid: the app starts, logs one warning naming each key to set and the
command, registers no `IChatClient`, and the status route reports `NotConfigured`. A missing key
on an endpoint used by a chain, once configured, is the same warning, not a failure. Shape rules
below apply whenever the shape is present (`HasShape`).

The property is `Fallbacks` (plural) because the configuration key is `Fallbacks`. A name that
does not match binds silently to an empty list, so a test binds the checked-in `appsettings.json`
and asserts the chain (section 8).

Bind with `AddOptions<LlmOptions>().BindConfiguration(LlmOptions.SectionName)`, an
`IValidateOptions<LlmOptions>` validator, and `.ValidateOnStart()`. The validator rejects, with a
message naming the offending config path:

- `Llm:Default` missing while the shape is present;
- a profile that names an unknown endpoint;
- a default, agent or fallback entry that names an unknown profile;
- a blank `ModelId`;
- a `BaseUrl` that is not an absolute `http`/`https` URI;
- an `Agents` key that is not a known agent name (`AgentNames` from Abstractions);
- an agent whose `AgentDescriptor` has `RequiresToolCalling: true` but whose chain (primary +
  `Fallbacks`, or `Default` if it has no entry) contains no profile with `ToolCalling: true`;
- `Resilience:MaxRetriesPerEndpoint` outside 0 to 5 (inclusive), or `Resilience:AttemptTimeout`
  that is zero, negative or longer than 10 minutes;
- `StartupProbe:Timeout` that is zero, negative or longer than 2 minutes.

The `Resilience` and `StartupProbe` rules apply even when the LLM is not configured, because
those sections are checked in.

The external-tools validator (`ExternalToolsOptions`, in `Infrastructure/Agents/ExternalTools/`,
ADR 0015) adds the startup failures that cross both sections. Startup fails when:

- `ExternalTools` grants tools to an agent with no `ToolCalling: true` profile in its `Llm`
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
profiles: 3 × 3 × 120 s × 2 ≈ 36 minutes plus backoff. The caller's cancellation token ends a
call earlier. The validation ranges above are what keep this bound finite; do not widen them
without a new decision.

**Which agents need tools** is declared by the library, not by configuration:
`ReqMapper.Agents.Abstractions` publishes
`AgentDescriptor(Name, RequiresToolCalling, AcceptsExternalTools)` for each agent through
`AgentCatalog.All`, next to `AgentNames`. The validators read those descriptors for the rules
above; at runtime the fallback client (section 4) skips non-`ToolCalling` profiles whenever
`ChatOptions.Tools` is set. Never add a `RequiresTools` setting to `Llm:Agents`.
