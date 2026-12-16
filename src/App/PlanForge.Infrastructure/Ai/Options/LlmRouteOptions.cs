namespace PlanForge.Infrastructure.Ai.Options;

/// <summary>A model chain: the primary profile, then the fallback profiles in order.</summary>
public sealed class LlmRouteOptions
{
    /// <summary>The name of the primary profile, a key of <c>Llm:Models</c>.</summary>
    public string? Model { get; init; }

    /// <summary>
    /// The profile names tried, in order, after the primary fails transiently. The property name matches the
    /// configuration key <c>Fallbacks</c>; a different name would bind silently to an empty list.
    /// </summary>
    public List<string> Fallbacks { get; init; } = [];
}
