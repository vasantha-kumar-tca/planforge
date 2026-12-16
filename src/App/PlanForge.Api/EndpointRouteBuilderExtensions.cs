using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using PlanForge.Api.Endpoints.Documents;
using PlanForge.Api.Endpoints.Integrations;
using PlanForge.Api.Endpoints.Planning;
using PlanForge.Api.Endpoints.Plans;
using PlanForge.Api.Endpoints.Projects;
using PlanForge.Api.Endpoints.ResourcePool;
using PlanForge.Api.Endpoints.SkillAliases;

namespace PlanForge.Api;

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
