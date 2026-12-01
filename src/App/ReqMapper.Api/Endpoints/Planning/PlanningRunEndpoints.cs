using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Endpoints.Projects;
using ReqMapper.Api.Http;
using ReqMapper.Application.Planning;
using ReqMapper.Application.Planning.GetPlanningRun;
using ReqMapper.Application.Planning.GetPlanningRunEvidence;
using ReqMapper.Application.Planning.StartPlanningRun;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.Planning;

/// <summary>The planning routes of a project: start a run, read its status, read the evidence it found. No rules live here.</summary>
internal static class PlanningRunEndpoints
{
    private const string GetRunName = "GetPlanningRun";

    public static IEndpointRouteBuilder MapPlanningRunEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup($"{ProjectEndpoints.ProjectsRoute}/{{projectId:guid}}/planning-runs")
            .WithTags("Planning");

        group.MapPost("/", StartRunAsync).WithName("StartPlanningRun");
        group.MapGet("/{runId:guid}", GetRunAsync).WithName(GetRunName);
        group.MapGet("/{runId:guid}/evidence", GetEvidenceAsync).WithName("GetPlanningRunEvidence");

        return app;
    }

    private static async Task<Results<AcceptedAtRoute<StartPlanningRunResponse>, ProblemHttpResult>> StartRunAsync(
        Guid projectId, StartPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        Result<StartPlanningRunResponse> result = await handler.HandleAsync(
            new StartPlanningRunCommand(projectId), cancellationToken);

        return result.IsSuccess
            ? TypedResults.AcceptedAtRoute(
                result.Value,
                GetRunName,
                new RouteValueDictionary { ["projectId"] = projectId, ["runId"] = result.Value.RunId })
            : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<PlanningRunResponse>, ProblemHttpResult>> GetRunAsync(
        Guid projectId, Guid runId, GetPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        Result<PlanningRunResponse> result = await handler.HandleAsync(
            new GetPlanningRunQuery(projectId, runId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<RequirementsDigestResponse>, ProblemHttpResult>> GetEvidenceAsync(
        Guid projectId, Guid runId, GetPlanningRunEvidenceHandler handler, CancellationToken cancellationToken)
    {
        Result<RequirementsDigestResponse> result = await handler.HandleAsync(
            new GetPlanningRunEvidenceQuery(projectId, runId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }
}
