namespace ReqMapper.Infrastructure.Ai.Options;

/// <summary>
/// The OpenAI-compatible endpoints and the model chain per agent (ADR 0010). Bound from <c>Llm</c>.
/// <see cref="Endpoints"/>, <see cref="Default"/> and <see cref="Agents"/> live in user secrets or
/// environment variables, never in checked-in settings (ADR 0017).
/// </summary>
public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    /// <summary>
    /// The endpoints by name. Names are compared case-insensitively, like configuration keys.
    /// </summary>
    public Dictionary<string, LlmEndpointOptions> Endpoints { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The chain for every agent without its own entry. <see langword="null"/> only when the LLM is not configured.</summary>
    public LlmRouteOptions? Default { get; init; }

    /// <summary>
    /// The chain per agent, keyed by an <c>AgentNames</c> constant. Keys are compared exactly, because they
    /// are also the keys of the per-agent <c>IChatClient</c> registrations.
    /// </summary>
    public Dictionary<string, LlmRouteOptions> Agents { get; init; } = new(StringComparer.Ordinal);

    /// <summary>Retries and the timeout of one attempt, for every endpoint.</summary>
    public LlmResilienceOptions Resilience { get; init; } = new();

    /// <summary>The one-time endpoint check at startup.</summary>
    public LlmStartupProbeOptions StartupProbe { get; init; } = new();

    /// <summary>
    /// All or nothing (ADR 0017): the LLM is configured as soon as any of <see cref="Endpoints"/>,
    /// <see cref="Default"/> or <see cref="Agents"/> has content.
    /// </summary>
    public bool IsConfigured => Endpoints.Count > 0 || Default is not null || Agents.Count > 0;
}
