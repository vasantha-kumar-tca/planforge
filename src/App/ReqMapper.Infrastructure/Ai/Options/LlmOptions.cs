namespace ReqMapper.Infrastructure.Ai.Options;

/// <summary>
/// The OpenAI-compatible endpoints, the named model profiles on them and the profile chain per agent
/// (ADR 0030). Bound from <c>Llm</c>. Everything except <c>ApiKey</c> is checked in.
/// </summary>
public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    /// <summary>The endpoints by name. Names are compared case-insensitively, like configuration keys.</summary>
    public Dictionary<string, LlmEndpointOptions> Endpoints { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The model profiles by name, compared case-insensitively.</summary>
    public Dictionary<string, LlmModelProfileOptions> Models { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The chain for every agent without its own entry. <see langword="null"/> only when no shape is present.</summary>
    public LlmRouteOptions? Default { get; init; }

    /// <summary>
    /// The chain per agent, keyed by an <c>AgentNames</c> constant. Keys are compared exactly, because they
    /// are also the keys of the per-agent <c>IChatClient</c> registrations.
    /// </summary>
    public Dictionary<string, LlmRouteOptions> Agents { get; init; } = new(StringComparer.Ordinal);

    /// <summary>Retries and the timeout of one attempt, for every profile.</summary>
    public LlmResilienceOptions Resilience { get; init; } = new();

    /// <summary>The one-time check at startup.</summary>
    public LlmStartupProbeOptions StartupProbe { get; init; } = new();

    /// <summary>The LLM is configured as soon as any endpoint has a non-blank <c>ApiKey</c> (ADR 0030).</summary>
    public bool IsConfigured => Endpoints.Values.Any(endpoint => !string.IsNullOrWhiteSpace(endpoint.ApiKey));

    /// <summary>Whether any of endpoints, models, default or agents has content; then every shape rule applies.</summary>
    public bool HasShape => Endpoints.Count > 0 || Models.Count > 0 || Default is not null || Agents.Count > 0;
}
