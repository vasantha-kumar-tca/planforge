using Microsoft.Extensions.Logging;

namespace PlanForge.Api.IntegrationTests.Telemetry;

/// <summary>The log statements <see cref="ExportedLogTests"/> writes, one per level it checks.</summary>
internal static partial class ExportedLogStatements
{
    public const string InformationText = "A planning run started.";
    public const string WarningText = "Framework warning.";

    [LoggerMessage(Level = LogLevel.Information, Message = InformationText)]
    public static partial void Information(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Detail: {Detail}")]
    public static partial void Debug(ILogger logger, string detail);

    [LoggerMessage(Level = LogLevel.Information, Message = "Framework information.")]
    public static partial void FrameworkInformation(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = WarningText)]
    public static partial void FrameworkWarning(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A model call failed.")]
    public static partial void Failed(ILogger logger, Exception exception);
}
