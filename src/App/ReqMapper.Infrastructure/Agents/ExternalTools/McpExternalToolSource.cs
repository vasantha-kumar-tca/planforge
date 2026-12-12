using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions.ExternalTools;

namespace ReqMapper.Infrastructure.Agents.ExternalTools;

/// <summary>
/// Adapter for the library's <see cref="IExternalToolSource"/> port (ADR 0015). For one agent step it opens a session
/// to every server that grants the agent tools, hands over exactly the tools on the agent's allow-list, and closes the
/// sessions when the library disposes the set. A server that is down is reported as unavailable; the step goes on.
/// </summary>
internal sealed class McpExternalToolSource(
    IMcpServerCatalog catalog,
    IOptions<ExternalToolsOptions> options,
    ILogger<McpExternalToolSource> logger) : IExternalToolSource
{
    public async Task<ExternalToolSet> GetToolsAsync(string agentName, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentName);

        List<ExternalTool> tools = [];
        List<string> unavailable = [];
        List<McpServerSession> sessions = [];
        try
        {
            foreach ((string serverName, ExternalToolServerOptions server) in options.Value.Servers)
            {
                if (!server.Agents.TryGetValue(agentName, out List<string>? wanted))
                {
                    continue;
                }

                McpServerSession session = await catalog.ConnectAsync(serverName, cancellationToken);
                sessions.Add(session);
                if (session.IsAvailable)
                {
                    tools.AddRange(Granted(serverName, server, agentName, wanted, session));
                }
                else
                {
                    unavailable.Add(serverName);
                }
            }
        }
        catch
        {
            await CloseAsync(sessions);
            throw;
        }

        return new ExternalToolSet(tools, unavailable, () => CloseAsync(sessions));
    }

    private IEnumerable<ExternalTool> Granted(
        string serverName, ExternalToolServerOptions server, string agentName, List<string> wanted, McpServerSession session)
    {
        foreach (string toolName in wanted)
        {
            AIFunction? function = session.Tools.FirstOrDefault(tool => string.Equals(tool.Name, toolName, StringComparison.Ordinal));
            if (function is null)
            {
                ExternalToolsLog.ToolNotOffered(logger, serverName, toolName, agentName);
                continue;
            }

            yield return new ExternalTool(serverName, function, server.AllowedUrlHosts);
        }
    }

    private async ValueTask CloseAsync(List<McpServerSession> sessions)
    {
        foreach (McpServerSession session in sessions)
        {
            try
            {
                await session.DisposeAsync();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // The boundary to the external server: the step's work is done, so a failed close must not replace its
                // answer or keep the other sessions open.
                ExternalToolsLog.SessionCloseFailed(logger, exception.GetType().Name);
            }
        }
    }
}
