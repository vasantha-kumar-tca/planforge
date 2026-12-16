namespace PlanForge.Infrastructure.Agents.ExternalTools;

/// <summary>Opens sessions to the configured MCP servers. The seam that keeps tests off the network.</summary>
internal interface IMcpServerCatalog
{
    /// <summary>The names of the configured servers.</summary>
    IReadOnlyCollection<string> ServerNames { get; }

    /// <summary>
    /// Connects to a server and lists its tools, within its connect timeout. A server that is down, slow or answers
    /// badly gives <see cref="McpServerSession.Unavailable"/>; only the caller's cancellation throws.
    /// </summary>
    Task<McpServerSession> ConnectAsync(string serverName, CancellationToken cancellationToken);
}
