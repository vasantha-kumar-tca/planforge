using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using ReqMapper.Application.Integrations;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// Reports the LLM endpoints from the probe cache (ADR 0010). It never calls a model, so polling it costs nothing.
/// Healthy when not configured or every endpoint is reachable; Degraded while the probe runs or when some endpoint
/// fails but the default chain still has a reachable entry; Unhealthy when no entry of the default chain is reachable.
/// </summary>
internal sealed class LlmEndpointHealthCheck(ILlmEndpointStatusReader reader, IOptions<LlmOptions> options) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(Check());

    private HealthCheckResult Check()
    {
        LlmProbeSnapshot snapshot = reader.Read();

        return snapshot.State switch
        {
            LlmProbeState.NotConfigured => HealthCheckResult.Healthy("The LLM is not configured."),
            LlmProbeState.Running => HealthCheckResult.Degraded("The startup probe has not finished.", data: EndpointData(snapshot)),
            _ => CheckProbedEndpoints(snapshot),
        };
    }

    private HealthCheckResult CheckProbedEndpoints(LlmProbeSnapshot snapshot)
    {
        Dictionary<string, object> data = EndpointData(snapshot);

        if (snapshot.Endpoints.All(endpoint => endpoint.Reachability == LlmEndpointReachability.Reachable))
        {
            return HealthCheckResult.Healthy("Every LLM endpoint is reachable.", data);
        }

        return DefaultChainHasReachableEntry(snapshot)
            ? HealthCheckResult.Degraded("Some LLM endpoints are not reachable; the default chain still has one that is.", data: data)
            : HealthCheckResult.Unhealthy("No endpoint of the default LLM chain is reachable.", data: data);
    }

    private bool DefaultChainHasReachableEntry(LlmProbeSnapshot snapshot)
    {
        LlmRouteOptions? route = options.Value.Default;
        if (route is null)
        {
            return false;
        }

        IEnumerable<string?> chain = [route.Endpoint, .. route.Fallbacks.Select(fallback => fallback.Endpoint)];

        return chain.Any(name => snapshot.Endpoints.Any(endpoint =>
            string.Equals(endpoint.EndpointName, name, StringComparison.OrdinalIgnoreCase)
            && endpoint.Reachability == LlmEndpointReachability.Reachable));
    }

    private static Dictionary<string, object> EndpointData(LlmProbeSnapshot snapshot) =>
        snapshot.Endpoints.ToDictionary(
            endpoint => endpoint.EndpointName,
            endpoint => (object)(endpoint.FailureKind is { } kind ? $"{endpoint.Reachability} ({kind})" : endpoint.Reachability.ToString()));
}
