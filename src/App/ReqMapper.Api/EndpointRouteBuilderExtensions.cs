using ReqMapper.Api.Endpoints.Integrations;
using ReqMapper.Api.Endpoints.ResourcePool;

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
        app.MapIntegrationsEndpoints();

        return app;
    }
}
