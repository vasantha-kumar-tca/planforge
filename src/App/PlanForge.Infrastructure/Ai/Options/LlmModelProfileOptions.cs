namespace PlanForge.Infrastructure.Ai.Options;

/// <summary>
/// A named model profile (ADR 0030): which endpoint serves it, the model name that endpoint knows, and what the
/// model supports. Profile names describe a role (<c>Fast</c>, <c>Reasoning</c>), never a provider.
/// </summary>
public sealed class LlmModelProfileOptions
{
    /// <summary>The name of the endpoint that serves this model, a key of <c>Llm:Endpoints</c>.</summary>
    public string? Endpoint { get; init; }

    /// <summary>The model name the endpoint knows (for a proxy, its alias). Matches <c>ChatOptions.ModelId</c>.</summary>
    public string? ModelId { get; init; }

    /// <summary>How this model supports structured output.</summary>
    public StructuredOutputSupport StructuredOutput { get; init; } = StructuredOutputSupport.JsonSchema;

    /// <summary>Whether the model supports tool calling. Off by default, so support is a deliberate claim.</summary>
    public bool ToolCalling { get; init; }
}
