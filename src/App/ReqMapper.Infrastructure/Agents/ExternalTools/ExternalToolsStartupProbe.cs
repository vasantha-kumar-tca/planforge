using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReqMapper.Infrastructure.Agents.ExternalTools;

/// <summary>
/// Connects to each configured server once after startup and logs whether it is reachable and which tools it offers
/// (ADR 0015). It only logs: the app never waits for it and never fails because of it.
/// </summary>
internal sealed class ExternalToolsStartupProbe(IMcpServerCatalog catalog, ILogger<ExternalToolsStartupProbe> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let startup finish first: a slow server must never hold the host up.
        await Task.Yield();

        foreach (string serverName in catalog.ServerNames)
        {
            await ProbeAsync(serverName, stoppingToken);
        }
    }

    private async Task ProbeAsync(string serverName, CancellationToken stoppingToken)
    {
        try
        {
            await using McpServerSession session = await catalog.ConnectAsync(serverName, stoppingToken);
            if (session.IsAvailable)
            {
                ExternalToolsLog.ServerReachable(logger, serverName, session.Tools.Count);
            }
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // A probe that throws would stop the host (BackgroundService default); this one only reports.
            ExternalToolsLog.ServerUnavailable(logger, serverName, exception.GetType().Name);
        }
    }
}
