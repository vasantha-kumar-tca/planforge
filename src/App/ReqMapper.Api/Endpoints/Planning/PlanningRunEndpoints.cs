using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Endpoints.Projects;
using ReqMapper.Api.Http;
using ReqMapper.Application.Planning;
using ReqMapper.Application.Planning.DecideBlueprint;
using ReqMapper.Application.Planning.GetLatestPlanningRun;
using ReqMapper.Application.Planning.GetPlanningRun;
using ReqMapper.Application.Planning.GetPlanningRunBlueprint;
using ReqMapper.Application.Planning.GetPlanningRunEvidence;
using ReqMapper.Application.Planning.RetryPlanningRun;
using ReqMapper.Application.Planning.StartPlanningRun;
using ReqMapper.Application.Planning.WatchPlanningRun;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.Planning;

/// <summary>
/// The planning routes of a project: start a run, read its status (once or as a stream), read the evidence and the
/// blueprint it found, approve the blueprint, retry a failed run. No rules live here.
/// </summary>
internal static class PlanningRunEndpoints
{
    private const string GetRunName = "GetPlanningRun";

    /// <summary>The name of the event on the stream; the frontend listens for it.</summary>
    private const string ProgressEventType = "progress";

    public static IEndpointRouteBuilder MapPlanningRunEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup($"{ProjectEndpoints.ProjectsRoute}/{{projectId:guid}}/planning-runs")
            .WithTags("Planning");

        group.MapPost("/", StartRunAsync).WithName("StartPlanningRun");
        group.MapGet("/latest", GetLatestRunAsync).WithName("GetLatestPlanningRun");
        group.MapGet("/{runId:guid}", GetRunAsync).WithName(GetRunName);
        group.MapGet("/{runId:guid}/events", WatchRunAsync).WithName("WatchPlanningRun");
        group.MapGet("/{runId:guid}/evidence", GetEvidenceAsync).WithName("GetPlanningRunEvidence");
        group.MapGet("/{runId:guid}/blueprint", GetBlueprintAsync).WithName("GetPlanningRunBlueprint");
        group.MapPost("/{runId:guid}/blueprint-decision", DecideBlueprintAsync).WithName("DecidePlanningRunBlueprint");
        group.MapPost("/{runId:guid}/retry", RetryRunAsync).WithName("RetryPlanningRun");

        return app;
    }

    private static async Task<Results<AcceptedAtRoute<StartPlanningRunResponse>, ProblemHttpResult>> StartRunAsync(
        Guid projectId, StartPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        Result<StartPlanningRunResponse> result = await handler.HandleAsync(
            new StartPlanningRunCommand(projectId), cancellationToken);

        return result.IsSuccess
            ? TypedResults.AcceptedAtRoute(result.Value, GetRunName, RunRoute(projectId, result.Value.RunId))
            : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<PlanningRunResponse>, ProblemHttpResult>> GetLatestRunAsync(
        Guid projectId, GetLatestPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        Result<PlanningRunResponse> result = await handler.HandleAsync(
            new GetLatestPlanningRunQuery(projectId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<PlanningRunResponse>, ProblemHttpResult>> GetRunAsync(
        Guid projectId, Guid runId, GetPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        Result<PlanningRunResponse> result = await handler.HandleAsync(
            new GetPlanningRunQuery(projectId, runId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<ServerSentEventsResult<PlanningRunResponse>, ProblemHttpResult>> WatchRunAsync(
        Guid projectId, Guid runId, WatchPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        Result<IAsyncEnumerable<PlanningRunResponse>> result = await handler.HandleAsync(
            new WatchPlanningRunQuery(projectId, runId), cancellationToken);

        return result.IsSuccess
            ? TypedResults.ServerSentEvents(result.Value, ProgressEventType)
            : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<RequirementsDigestResponse>, ProblemHttpResult>> GetEvidenceAsync(
        Guid projectId, Guid runId, GetPlanningRunEvidenceHandler handler, CancellationToken cancellationToken)
    {
        Result<RequirementsDigestResponse> result = await handler.HandleAsync(
            new GetPlanningRunEvidenceQuery(projectId, runId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<BlueprintResponse>, ProblemHttpResult>> GetBlueprintAsync(
        Guid projectId, Guid runId, GetPlanningRunBlueprintHandler handler, CancellationToken cancellationToken)
    {
        Result<BlueprintResponse> result = await handler.HandleAsync(
            new GetPlanningRunBlueprintQuery(projectId, runId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<AcceptedAtRoute<PlanningRunAccepted>, ProblemHttpResult>> DecideBlueprintAsync(
        Guid projectId,
        Guid runId,
        BlueprintDecisionRequest request,
        DecideBlueprintHandler handler,
        CancellationToken cancellationToken)
    {
        BlueprintSwapInput[] swaps =
        [
            .. (request.Swaps ?? []).Select(swap => new BlueprintSwapInput(
                swap.Layer ?? string.Empty, swap.Technology ?? string.Empty, swap.SkillName ?? string.Empty, swap.MandatedSwapConfirmed)),
        ];

        Result<PlanningRunAccepted> result = await handler.HandleAsync(
            new DecideBlueprintCommand(projectId, runId, swaps), cancellationToken);

        return result.IsSuccess
            ? TypedResults.AcceptedAtRoute(result.Value, GetRunName, RunRoute(projectId, result.Value.RunId))
            : result.Errors.ToProblem();
    }

    private static async Task<Results<AcceptedAtRoute<PlanningRunAccepted>, ProblemHttpResult>> RetryRunAsync(
        Guid projectId, Guid runId, RetryPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        Result<PlanningRunAccepted> result = await handler.HandleAsync(
            new RetryPlanningRunCommand(projectId, runId), cancellationToken);

        return result.IsSuccess
            ? TypedResults.AcceptedAtRoute(result.Value, GetRunName, RunRoute(projectId, result.Value.RunId))
            : result.Errors.ToProblem();
    }

    private static RouteValueDictionary RunRoute(Guid projectId, Guid runId) =>
        new() { ["projectId"] = projectId, ["runId"] = runId };
}
