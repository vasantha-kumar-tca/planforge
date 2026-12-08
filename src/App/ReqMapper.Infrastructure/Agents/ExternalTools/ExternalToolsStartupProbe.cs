using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Application.Contracts.Models.Integrations;

namespace ReqMapper.Infrastructure.Agents.ExternalTools;

/// <summary>
/// Connects to each configured server once after startup, logs whether it is reachable and which tools it offers, and
/// writes the outcome to the status cache (ADR 0015). The app never waits for it and never fails because of it.
/// </summary>
internal sealed class ExternalToolsStartupProbe(
    IMcpServerCatalog catalog,
    ExternalToolsProbeResults results,
    IOptions<ExternalToolsOptions> options,
    TimeProvider timeProvider,
    ILogger<ExternalToolsStartupProbe> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let startup finish first: a slow server must never hold the host up.
        await Task.Yield();

        results.Start();
        foreach (string serverName in catalog.ServerNames)
        {
            await ProbeAsync(serverName, stoppingToken);
        }

        results.Complete();
    }

    private async Task ProbeAsync(string serverName, CancellationToken stoppingToken)
    {
        try
        {
            await using McpServerSession session = await catalog.ConnectAsync(serverName, stoppingToken);
            if (session.IsAvailable)
            {
                ExternalToolsLog.ServerReachable(logger, serverName, session.Tools.Count);
                results.Record(serverName, ExternalToolServerStatus.Reachable, null, timeProvider.GetUtcNow(), MissingTools(serverName, session));
            }
            else
            {
                results.Record(serverName, ExternalToolServerStatus.Unreachable, session.FailureKind, timeProvider.GetUtcNow(), []);
            }
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // A probe that throws would stop the host (BackgroundService default); this one only reports.
            ExternalToolsLog.ServerUnavailable(logger, serverName, exception.GetType().Name);
            results.Record(serverName, ExternalToolServerStatus.Unreachable, ExternalToolFailureKind.Other, timeProvider.GetUtcNow(), []);
        }
    }

    // Tools an agent is allowed to use that the server does not offer, each named once.
    private List<string> MissingTools(string serverName, McpServerSession session) =>
        [
            .. options.Value.Servers[serverName].Agents.Values
                .SelectMany(tools => tools)
                .Distinct(StringComparer.Ordinal)
                .Where(tool => !session.Tools.Any(offered => string.Equals(offered.Name, tool, StringComparison.Ordinal))),
        ];
}
