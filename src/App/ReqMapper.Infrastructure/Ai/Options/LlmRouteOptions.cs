namespace ReqMapper.Infrastructure.Ai.Options;

/// <summary>A model chain: the primary endpoint and model, then the fallbacks in order.</summary>
public sealed class LlmRouteOptions
{
    /// <summary>The name of the primary endpoint, a key of <c>Llm:Endpoints</c>.</summary>
    public string? Endpoint { get; init; }

    /// <summary>The model on the primary endpoint; <see langword="null"/> uses the endpoint's <c>Model</c>.</summary>
    public string? Model { get; init; }

    /// <summary>
    /// The endpoints tried, in order, after the primary fails transiently. The property name matches the
    /// configuration key <c>Fallbacks</c>; a different name would bind silently to an empty list.
    /// </summary>
    public List<LlmFallbackOptions> Fallbacks { get; init; } = [];
}
