using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using ReqMapper.Application.Contracts.Models.Integrations;
using ReqMapper.Application.Contracts.Services.Integrations;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// Reports the LLM endpoints from the probe cache (ADR 0010). It never calls a model, so polling it costs nothing.
/// Healthy when not configured or every probed profile is reachable; Degraded while the probe runs or when some profile
/// fails but the default chain still has a reachable one; Unhealthy when no profile of the default chain is reachable.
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
            return HealthCheckResult.Healthy("Every LLM profile is reachable.", data);
        }

        return DefaultChainHasReachableEntry(snapshot)
            ? HealthCheckResult.Degraded("Some LLM profiles are not reachable; the default chain still has one that is.", data: data)
            : HealthCheckResult.Unhealthy("No profile of the default LLM chain is reachable.", data: data);
    }

    private bool DefaultChainHasReachableEntry(LlmProbeSnapshot snapshot)
    {
        LlmRouteOptions? route = options.Value.Default;
        if (route is null)
        {
            return false;
        }

        return LlmUsage.ProfilesOf(route).Any(name => snapshot.Endpoints.Any(endpoint =>
            string.Equals(endpoint.ProfileName, name, StringComparison.OrdinalIgnoreCase)
            && endpoint.Reachability == LlmEndpointReachability.Reachable));
    }

    private static Dictionary<string, object> EndpointData(LlmProbeSnapshot snapshot) =>
        snapshot.Endpoints.ToDictionary(
            endpoint => endpoint.ProfileName,
            endpoint => (object)(endpoint.FailureKind is { } kind ? $"{endpoint.Reachability} ({kind})" : endpoint.Reachability.ToString()));
}
