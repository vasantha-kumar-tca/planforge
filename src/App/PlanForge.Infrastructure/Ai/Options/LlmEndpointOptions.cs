namespace PlanForge.Infrastructure.Ai.Options;

/// <summary>
/// One OpenAI-compatible endpoint: a connection only (ADR 0030). Models and their capabilities live in
/// <see cref="LlmModelProfileOptions"/>. Every endpoint is built the same way; a quirk is a capability, never a provider name.
/// </summary>
public sealed class LlmEndpointOptions
{
    /// <summary>The absolute http or https base URL of the Chat Completions API.</summary>
    public Uri? BaseUrl { get; init; }

    /// <summary>The API key. The only secret: from user secrets or environment variables, never checked in and never logged.</summary>
    public string? ApiKey { get; init; }
}
