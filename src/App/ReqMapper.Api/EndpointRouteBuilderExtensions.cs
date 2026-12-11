using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using ReqMapper.Api.Endpoints.Documents;
using ReqMapper.Api.Endpoints.Integrations;
using ReqMapper.Api.Endpoints.Planning;
using ReqMapper.Api.Endpoints.Plans;
using ReqMapper.Api.Endpoints.Projects;
using ReqMapper.Api.Endpoints.ResourcePool;
using ReqMapper.Api.Endpoints.SkillAliases;

namespace ReqMapper.Api;

/// <summary>
/// The single place where every HTTP endpoint is mapped.
/// Each feature adds one explicit Map&lt;Feature&gt;Endpoints call here.
/// </summary>
internal static class EndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapHealthChecks("/health");
        // Liveness runs no checks, so an unreachable language model never marks the process unhealthy.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapResourcePoolEndpoints();
        app.MapTeamEndpoints();
        app.MapProjectEndpoints();
        app.MapDocumentEndpoints();
        app.MapPlanningRunEndpoints();
        app.MapPlanVersionEndpoints();
        app.MapWhatIfEndpoints();
        app.MapSkillAliasEndpoints();
        app.MapIntegrationsEndpoints();

        return app;
    }
}
