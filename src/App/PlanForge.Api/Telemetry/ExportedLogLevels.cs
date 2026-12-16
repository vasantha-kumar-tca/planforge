using OpenTelemetry.Logs;

namespace PlanForge.Api.Telemetry;

/// <summary>
/// The levels that are exported as logs (ADR 0052). They live in code, not in <c>appsettings</c>, so editing
/// configuration cannot start exporting Debug statements, which hold prompts, answers and tool arguments.
/// </summary>
internal static class ExportedLogLevels
{
    /// <summary>Framework categories export from this level up.</summary>
    public const LogLevel FrameworkFloor = LogLevel.Warning;

    /// <summary>Our own categories export from this level up.</summary>
    public const LogLevel ProductFloor = LogLevel.Information;

    private const string ProductCategory = "PlanForge";
    private const string HostLifetimeCategory = "Microsoft.Hosting.Lifetime";
    private const string ProviderAlias = "OpenTelemetry";

    /// <summary>
    /// Applies the export floors to the OpenTelemetry logger provider only; the console keeps <c>appsettings</c>.
    /// The rules are set in a post-configure step, which runs again whenever the logging configuration reloads, so a
    /// <c>Logging:OpenTelemetry:LogLevel</c> key, present at startup or added later, is dropped and never wins.
    /// </summary>
    public static ILoggingBuilder AddExportedLogLevels(this ILoggingBuilder logging)
    {
        logging.Services.PostConfigure<LoggerFilterOptions>(options =>
        {
            string providerName = typeof(OpenTelemetryLoggerProvider).FullName ?? ProviderAlias;
            foreach (LoggerFilterRule rule in options.Rules.Where(rule => rule.ProviderName == providerName || rule.ProviderName == ProviderAlias).ToList())
            {
                options.Rules.Remove(rule);
            }

            options.Rules.Add(new LoggerFilterRule(providerName, null, null, (_, _, level) => level >= FrameworkFloor));
            options.Rules.Add(new LoggerFilterRule(providerName, ProductCategory, ProductFloor, null));
            options.Rules.Add(new LoggerFilterRule(providerName, HostLifetimeCategory, ProductFloor, null));
        });

        return logging;
    }
}
