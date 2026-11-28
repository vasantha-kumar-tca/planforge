namespace ReqMapper.Infrastructure.Ai.Options;

/// <summary>One fallback entry of a model chain.</summary>
public sealed class LlmFallbackOptions
{
    /// <summary>The name of the endpoint, a key of <c>Llm:Endpoints</c>.</summary>
    public string? Endpoint { get; init; }

    /// <summary>The model on that endpoint; <see langword="null"/> uses the endpoint's <c>Model</c>.</summary>
    public string? Model { get; init; }
}
