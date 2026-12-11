using System.Net.ServerSentEvents;
using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Endpoints.Projects;
using ReqMapper.Api.Http;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Models.BlueprintDiscussion;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Models.SwapSuggestions;
using ReqMapper.Application.Services.BlueprintDiscussion;
using ReqMapper.Application.Services.Planning;
using ReqMapper.Application.Services.SwapSuggestions;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.Planning;

/// <summary>
/// The planning routes of a project: start a run, read its status (once or as a stream), read the evidence and the
/// blueprint it found, suggest swaps for a layer, discuss the blueprint, approve the blueprint, retry a failed run. No rules live here.
/// </summary>
internal static class PlanningRunEndpoints
{
    private const string GetRunName = "GetPlanningRun";

    /// <summary>The name of the event on the stream; the frontend listens for it.</summary>
    private const string ProgressEventType = "progress";

    /// <summary>The name of the event that carries a line of an agent's draft text; the frontend listens for it.</summary>
    private const string AgentTextEventType = "agent-text";

    /// <summary>The name of the event that carries a live line about an external tool call; the frontend listens for it.</summary>
    private const string ExternalCallEventType = "external-call";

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
        group.MapPost("/{runId:guid}/blueprint/swap-suggestions", SuggestSwapsAsync).WithName("SuggestBlueprintSwaps");
        group.MapPost("/{runId:guid}/blueprint/discussion", DiscussBlueprintAsync).WithName("DiscussBlueprint");
        group.MapPost("/{runId:guid}/blueprint-decision", DecideBlueprintAsync).WithName("DecidePlanningRunBlueprint");
        group.MapPost("/{runId:guid}/retry", RetryRunAsync).WithName("RetryPlanningRun");

        return app;
    }

    private static async Task<Results<AcceptedAtRoute<StartPlanningRunResponse>, ProblemHttpResult>> StartRunAsync(
        Guid projectId, StartPlanningRunRequest? request, StartPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        // The body is optional: a start without one plans for the entire pool.
        Result<StartPlanningRunResponse> result = await handler.HandleAsync(
            new StartPlanningRunCommand(projectId, request), cancellationToken);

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

    private static async Task<Results<ServerSentEventsResult<object>, ProblemHttpResult>> WatchRunAsync(
        Guid projectId, Guid runId, WatchPlanningRunHandler handler, CancellationToken cancellationToken)
    {
        Result<IAsyncEnumerable<PlanningRunEvent>> result = await handler.HandleAsync(
            new WatchPlanningRunQuery(projectId, runId), cancellationToken);

        return result.IsSuccess
            ? TypedResults.ServerSentEvents(result.Value.Select(ToSseItem))
            : result.Errors.ToProblem();
    }

    private static SseItem<object> ToSseItem(PlanningRunEvent item) => item switch
    {
        PlanningRunSnapshot snapshot => new SseItem<object>(snapshot.Run, ProgressEventType),
        PlanningAgentText text => new SseItem<object>(text.Text, AgentTextEventType),
        PlanningExternalCall call => new SseItem<object>(call.Call, ExternalCallEventType),
        _ => throw new InvalidOperationException($"Unknown planning event {item.GetType().Name}."),
    };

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

    private static async Task<Results<Ok<SwapSuggestionsResponse>, ProblemHttpResult>> SuggestSwapsAsync(
        Guid projectId,
        Guid runId,
        SwapSuggestionsRequest request,
        SuggestSwapsHandler handler,
        CancellationToken cancellationToken)
    {
        Result<SwapSuggestionsResponse> result = await handler.HandleAsync(ToCommand(projectId, runId, request), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    // A missing field becomes empty, so the use case answers with its own validation code instead of a binding error.
    private static SuggestSwapsCommand ToCommand(Guid projectId, Guid runId, SwapSuggestionsRequest request) =>
        new(
            projectId,
            runId,
            request.Layer ?? string.Empty,
            request.Message ?? string.Empty,
            [.. (request.EarlierTurns ?? []).Select(turn => new SwapChatTurnInput(
                turn?.Message ?? string.Empty,
                [.. (turn?.Suggestions ?? []).Select(alternative => new SwapAlternativeInput(
                    alternative?.Technology ?? string.Empty, alternative?.SkillName ?? string.Empty, alternative?.Reason ?? string.Empty))]))]);

    private static async Task<Results<Ok<BlueprintDiscussionResponse>, ProblemHttpResult>> DiscussBlueprintAsync(
        Guid projectId,
        Guid runId,
        BlueprintDiscussionRequest request,
        DiscussBlueprintHandler handler,
        CancellationToken cancellationToken)
    {
        Result<BlueprintDiscussionResponse> result = await handler.HandleAsync(ToCommand(projectId, runId, request), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    // A missing field becomes empty, so the use case answers with its own validation code instead of a binding error.
    private static DiscussBlueprintCommand ToCommand(Guid projectId, Guid runId, BlueprintDiscussionRequest request) =>
        new(
            projectId,
            runId,
            request.Message ?? string.Empty,
            [.. (request.PendingSwaps ?? []).Select(swap => new PendingSwapInput(
                swap?.Layer ?? string.Empty, swap?.Technology ?? string.Empty, swap?.SkillName ?? string.Empty))],
            [.. (request.EarlierTurns ?? []).Select(turn => new BlueprintTurnInput(
                turn?.Message ?? string.Empty,
                turn?.Answer ?? string.Empty,
                [.. (turn?.ProposedChanges ?? []).Select(change => new BlueprintChangeInput(
                    change?.Layer ?? string.Empty,
                    change?.Technology ?? string.Empty,
                    change?.SkillName ?? string.Empty,
                    change?.Reason ?? string.Empty))]))]);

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
