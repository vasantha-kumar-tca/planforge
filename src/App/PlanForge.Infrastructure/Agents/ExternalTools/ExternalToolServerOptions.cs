namespace PlanForge.Infrastructure.Agents.ExternalTools;

/// <summary>One MCP server reached over Streamable HTTP, and which agents may use which of its tools.</summary>
public sealed class ExternalToolServerOptions
{
    /// <summary>The server address; <c>http</c> or <c>https</c> only, so a stdio server cannot be configured.</summary>
    public string? Url { get; init; }

    /// <summary>The name of the request header that carries <see cref="ApiKey"/>. Optional; not a secret.</summary>
    public string? ApiKeyHeader { get; init; }

    /// <summary>The secret sent in <see cref="ApiKeyHeader"/>. Comes from user secrets or the environment and is never logged.</summary>
    public string? ApiKey { get; init; }

    /// <summary>How long connecting and listing the tools may take before the server counts as unavailable.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>The hosts a URL argument of this server's tools may point to: host names only, no scheme, path or port.</summary>
    public List<string> AllowedUrlHosts { get; init; } = [];

    /// <summary>The tool names each agent may use, keyed by an <c>AgentNames</c> constant.</summary>
    public Dictionary<string, List<string>> Agents { get; init; } = new(StringComparer.Ordinal);
}
