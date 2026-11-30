using ReqMapper.Api.Endpoints.Documents;
using ReqMapper.Api.Endpoints.Integrations;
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
        app.MapResourcePoolEndpoints();
        app.MapProjectEndpoints();
        app.MapDocumentEndpoints();
        app.MapSkillAliasEndpoints();
        app.MapIntegrationsEndpoints();

        return app;
    }
}
