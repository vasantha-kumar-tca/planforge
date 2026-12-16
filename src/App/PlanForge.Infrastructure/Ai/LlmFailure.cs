using PlanForge.Application.Contracts.Models.Integrations;

namespace PlanForge.Infrastructure.Ai;

/// <summary>What went wrong with one call to an endpoint, without any response body or key.</summary>
internal sealed record LlmFailure(LlmProbeFailureKind Kind, int? HttpStatusCode)
{
    // FR-16: connection errors, attempt timeouts and these statuses are transient. Everything else
    // (401, 403, any other 4xx, unexpected errors) is a mistake to fix, so it must not be hidden by a retry.
    private static readonly HashSet<int> _transientStatusCodes = [408, 429, 500, 502, 503, 504];

    public bool IsTransient => Kind switch
    {
        LlmProbeFailureKind.Timeout or LlmProbeFailureKind.ConnectionFailed => true,
        LlmProbeFailureKind.HttpError => HttpStatusCode is { } status && _transientStatusCodes.Contains(status),
        _ => false,
    };
}
