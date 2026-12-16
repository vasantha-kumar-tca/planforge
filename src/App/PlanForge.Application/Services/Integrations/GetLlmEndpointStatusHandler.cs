using System.Globalization;
using PlanForge.Application.Contracts.Models.Integrations;
using PlanForge.Application.Contracts.Services.Integrations;
using PlanForge.Application.Models.Integrations;

namespace PlanForge.Application.Services.Integrations;

/// <summary>Maps the cached probe results to the response, with a human reason for each failure kind.</summary>
public sealed class GetLlmEndpointStatusHandler(ILlmEndpointStatusReader reader)
{
    /// <summary>Synchronous: the reader serves a cache and does no I/O.</summary>
    public LlmEndpointStatusResponse Handle()
    {
        LlmProbeSnapshot snapshot = reader.Read();

        return new LlmEndpointStatusResponse(
            snapshot.State,
            [
                .. snapshot.Endpoints
                    .OrderBy(result => result.ProfileName, StringComparer.OrdinalIgnoreCase)
                    .Select(ToItem),
            ]);
    }

    private static LlmEndpointStatusItem ToItem(LlmEndpointProbeResult result) => new(
        result.ProfileName,
        result.EndpointName,
        result.Model,
        result.Reachability,
        result.FailureKind,
        result.HttpStatusCode,
        ReasonFor(result),
        result.CheckedAt,
        result.Duration is { } duration ? (int)duration.TotalMilliseconds : null);

    private static string? ReasonFor(LlmEndpointProbeResult result) => result.Reachability switch
    {
        LlmEndpointReachability.Pending => null,
        LlmEndpointReachability.Reachable => "Reachable.",
        _ => UnreachableReason(result),
    };

    private static string UnreachableReason(LlmEndpointProbeResult result) => result.FailureKind switch
    {
        LlmProbeFailureKind.Timeout => TimeoutReason(result.Duration),
        LlmProbeFailureKind.ConnectionFailed => "Could not connect (DNS or network).",
        LlmProbeFailureKind.Unauthorized =>
            $"The endpoint rejected the API key (HTTP {StatusText(result.HttpStatusCode)}). Check Llm:Endpoints:{result.EndpointName}:ApiKey.",
        LlmProbeFailureKind.HttpError =>
            $"The endpoint answered HTTP {StatusText(result.HttpStatusCode)}; check Llm:Endpoints:{result.EndpointName}:BaseUrl and Llm:Models:{result.ProfileName}:ModelId.",
        _ => "Unexpected error; see the log.",
    };

    // The probe stops at the configured timeout, so the measured duration is that timeout.
    private static string TimeoutReason(TimeSpan? duration) => duration is { } elapsed
        ? $"Timed out after {Math.Round(elapsed.TotalSeconds).ToString(CultureInfo.InvariantCulture)} s."
        : "Timed out.";

    private static string StatusText(int? httpStatusCode) =>
        httpStatusCode?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
}
