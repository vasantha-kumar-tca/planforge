using Microsoft.Extensions.Logging;

namespace PlanForge.Infrastructure.Agents.ExternalTools;

/// <summary>Every log line of the external tool adapters. Never a key, an argument or a result.</summary>
internal static partial class ExternalToolsLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "External tool server {Server} is unavailable: {Reason}")]
    public static partial void ServerUnavailable(ILogger logger, string server, string reason);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning,
        Message = "External tool server {Server} does not offer the tool {Tool} that {Agent} is configured to use.")]
    public static partial void ToolNotOffered(ILogger logger, string server, string tool, string agent);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information,
        Message = "External tool server {Server} is reachable and offers {ToolCount} tools.")]
    public static partial void ServerReachable(ILogger logger, string server, int toolCount);

    [LoggerMessage(EventId = 4, Level = LogLevel.Warning,
        Message = "A session with an external tool server could not be closed cleanly: {Reason}")]
    public static partial void SessionCloseFailed(ILogger logger, string reason);
}
