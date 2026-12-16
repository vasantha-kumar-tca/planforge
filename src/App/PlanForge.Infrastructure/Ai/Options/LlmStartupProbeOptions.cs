namespace PlanForge.Infrastructure.Ai.Options;

/// <summary>The one-time endpoint check at startup (plan D7).</summary>
public sealed class LlmStartupProbeOptions
{
    /// <summary>The longest probe timeout the validator accepts.</summary>
    public static readonly TimeSpan MaximumTimeout = TimeSpan.FromMinutes(2);

    /// <summary>The time the whole probe may take, for all endpoints together.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(15);
}
