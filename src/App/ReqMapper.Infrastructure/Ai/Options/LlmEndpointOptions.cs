namespace ReqMapper.Infrastructure.Ai.Options;

/// <summary>One OpenAI-compatible endpoint. Every endpoint is built the same way; a quirk is a capability, never a provider name.</summary>
public sealed class LlmEndpointOptions
{
    /// <summary>The absolute http or https base URL of the Chat Completions API.</summary>
    public Uri? BaseUrl { get; init; }

    /// <summary>The API key. Always required (no keyless mode, ADR 0010); from user secrets or environment variables only, never logged.</summary>
    public string? ApiKey { get; init; }

    /// <summary>The model a route uses when it names none.</summary>
    public string? Model { get; init; }

    /// <summary>How this endpoint and model support structured output.</summary>
    public StructuredOutputSupport StructuredOutput { get; init; } = StructuredOutputSupport.JsonSchema;

    /// <summary>Whether the model supports tool calling. Off by default, so support is a deliberate claim.</summary>
    public bool ToolCalling { get; init; }
}
