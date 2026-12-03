using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Endpoints.Projects;
using ReqMapper.Api.Http;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Services.Plans;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.Plans;

/// <summary>
/// The plan routes of a project: read its newest or a given plan version, and change one task's estimate, which
/// makes a new version. The two reads and the edit take the optional filter query values
/// (<c>q</c>, <c>assignee</c>, <c>layer</c>, <c>status</c>) and answer through it. No rules live here.
/// </summary>
internal static class PlanVersionEndpoints
{
    private const string VersionsSegment = "plan-versions";

    public static IEndpointRouteBuilder MapPlanVersionEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup($"{ProjectEndpoints.ProjectsRoute}/{{projectId:guid}}/{VersionsSegment}")
            .WithTags("Plans");

        group.MapGet("/latest", GetLatestVersionAsync).WithName("GetLatestPlanVersion");
        group.MapGet("/{versionId:guid}", GetVersionAsync).WithName("GetPlanVersion");
        group.MapPost("/{versionId:guid}/estimate-changes", ChangeEstimateAsync).WithName("ChangeTaskEstimate");

        return app;
    }

    private static async Task<Results<Ok<PlanVersionResponse>, ProblemHttpResult>> GetLatestVersionAsync(
        Guid projectId,
        [AsParameters] PlanFilterRequest filter,
        GetLatestPlanVersionHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanVersionResponse> result = await handler.HandleAsync(new GetLatestPlanVersionQuery(projectId, filter), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<PlanVersionResponse>, ProblemHttpResult>> GetVersionAsync(
        Guid projectId,
        Guid versionId,
        [AsParameters] PlanFilterRequest filter,
        GetPlanVersionHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanVersionResponse> result = await handler.HandleAsync(new GetPlanVersionQuery(projectId, versionId, filter), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Created<PlanVersionResponse>, ProblemHttpResult>> ChangeEstimateAsync(
        Guid projectId,
        Guid versionId,
        EstimateChangeRequest request,
        [AsParameters] PlanFilterRequest filter,
        ChangeTaskEstimateHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanVersionResponse> result = await handler.HandleAsync(
            new ChangeTaskEstimateCommand(projectId, versionId, request.TaskId, request.EstimatedHours ?? 0m, filter),
            cancellationToken);

        return result.IsSuccess
            ? TypedResults.Created($"{ProjectEndpoints.ProjectsRoute}/{projectId}/{VersionsSegment}/{result.Value.VersionId}", result.Value)
            : result.Errors.ToProblem();
    }
}
