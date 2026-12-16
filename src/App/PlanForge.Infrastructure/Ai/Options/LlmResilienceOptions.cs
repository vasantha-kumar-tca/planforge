namespace PlanForge.Infrastructure.Ai.Options;

/// <summary>
/// Retry budget and attempt timeout for every endpoint (ADR 0010). Together with the chain length they
/// bound the worst-case latency of one call, which is why the validator limits both.
/// </summary>
public sealed class LlmResilienceOptions
{
    /// <summary>The fewest retries per endpoint the validator accepts.</summary>
    public const int MinimumRetriesPerEndpoint = 0;

    /// <summary>The most retries per endpoint the validator accepts.</summary>
    public const int MaximumRetriesPerEndpoint = 5;

    /// <summary>The longest attempt timeout the validator accepts.</summary>
    public static readonly TimeSpan MaximumAttemptTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Retries on the same endpoint, used twice with separate counters: by the SDK for transient HTTP
    /// failures, and by the fallback client for blank content. Not per chain.
    /// </summary>
    public int MaxRetriesPerEndpoint { get; init; } = 2;

    /// <summary>The timeout of one HTTP attempt, not of the whole call.</summary>
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(120);
}
