using Microsoft.AspNetCore.Http.HttpResults;
using PlanForge.Application.Models.Integrations;
using PlanForge.Application.Services.Integrations;

namespace PlanForge.Api.Endpoints.Integrations;

/// <summary>Routes that report on external integrations.</summary>
internal static class IntegrationsEndpoints
{
    public static IEndpointRouteBuilder MapIntegrationsEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/integrations").WithTags("Integrations");

        group.MapGet("/llm-endpoints", GetLlmEndpointStatus).WithName("GetLlmEndpointStatus");
        group.MapGet("/external-tools", GetExternalToolsStatus).WithName("GetExternalToolsStatus");

        return app;
    }

    private static Ok<LlmEndpointStatusResponse> GetLlmEndpointStatus(GetLlmEndpointStatusHandler handler) =>
        TypedResults.Ok(handler.Handle());

    private static Ok<ExternalToolsStatusResponse> GetExternalToolsStatus(GetExternalToolsStatusHandler handler) =>
        TypedResults.Ok(handler.Handle());
}
