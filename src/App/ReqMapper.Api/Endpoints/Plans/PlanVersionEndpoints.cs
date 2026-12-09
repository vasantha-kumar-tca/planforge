using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using ReqMapper.Api.Endpoints.Projects;
using ReqMapper.Api.Http;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Services.Plans;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.Plans;

/// <summary>
/// The plan routes of a project: list its versions, compare two, restore an earlier one as a new version, read its newest or a given plan version, change one task's estimate, pin or unpin a task, or
/// apply a matcher suggestion (each makes a new version), ask for the matcher's commentary or the risk reviewer's review of a version, and watch the draft text it writes meanwhile. The two
/// reads and the three edits take the optional filter query values
/// (<c>q</c>, <c>assignee</c>, <c>layer</c>, <c>status</c>) and answer through it; the commentary is never filtered. A version can also be downloaded as a PowerPoint deck. No rules live here.
/// </summary>
internal static class PlanVersionEndpoints
{
    private const string VersionsSegment = "plan-versions";

    /// <summary>The name of the event that carries a line of the matcher's draft text; the frontend listens for it.</summary>
    private const string AgentTextEventType = "agent-text";

    private const string DeckContentType = "application/vnd.openxmlformats-officedocument.presentationml.presentation";

    /// <summary>Tells the client whether an agent or the fixed wording wrote the deck: <c>Agent</c> or <c>Fallback</c>.</summary>
    private const string DeckNarrativeHeader = "ReqMapper-Deck-Narrative";

    public static IEndpointRouteBuilder MapPlanVersionEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup($"{ProjectEndpoints.ProjectsRoute}/{{projectId:guid}}/{VersionsSegment}")
            .WithTags("Plans");

        group.MapGet("/", ListVersionsAsync).WithName("ListPlanVersions");
        group.MapGet("/compare", CompareVersionsAsync).WithName("ComparePlanVersions");
        group.MapGet("/latest", GetLatestVersionAsync).WithName("GetLatestPlanVersion");
        group.MapGet("/{versionId:guid}", GetVersionAsync).WithName("GetPlanVersion");
        group.MapPost("/{versionId:guid}/estimate-changes", ChangeEstimateAsync).WithName("ChangeTaskEstimate");
        group.MapPost("/{versionId:guid}/pin-changes", ChangePinAsync).WithName("ChangeTaskPin");
        group.MapPost("/{versionId:guid}/suggestions/{suggestionId}/apply", ApplySuggestionAsync).WithName("ApplyAllocationSuggestion");
        group.MapPost("/{versionId:guid}/restore", RestoreVersionAsync).WithName("RestorePlanVersion");
        group.MapPost("/{versionId:guid}/commentary", ReviewAsync).WithName("ReviewPlanVersion");
        group.MapPost("/{versionId:guid}/risk-review", ReviewRisksAsync).WithName("ReviewPlanRisks");
        group.MapGet("/{versionId:guid}/deck", ExportDeckAsync).WithName("ExportPlanDeck");
        group.MapGet("/{versionId:guid}/commentary/events", WatchCommentaryTextAsync).WithName("WatchPlanCommentaryText");

        return app;
    }

    private static async Task<Results<Ok<PlanVersionListResponse>, ProblemHttpResult>> ListVersionsAsync(
        Guid projectId, ListPlanVersionsHandler handler, CancellationToken cancellationToken)
    {
        Result<PlanVersionListResponse> result = await handler.HandleAsync(new ListPlanVersionsQuery(projectId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<PlanVersionComparisonResponse>, ProblemHttpResult>> CompareVersionsAsync(
        Guid projectId, Guid? from, Guid? to, ComparePlanVersionsHandler handler, CancellationToken cancellationToken)
    {
        Result<PlanVersionComparisonResponse> result = await handler.HandleAsync(
            new ComparePlanVersionsQuery(projectId, from ?? Guid.Empty, to ?? Guid.Empty), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Created<PlanVersionResponse>, ProblemHttpResult>> RestoreVersionAsync(
        Guid projectId,
        Guid versionId,
        RestorePlanVersionRequest request,
        [AsParameters] PlanFilterRequest filter,
        RestorePlanVersionHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanVersionResponse> result = await handler.HandleAsync(
            new RestorePlanVersionCommand(projectId, versionId, request.CurrentVersionId ?? Guid.Empty, filter), cancellationToken);

        return ToCreated(projectId, result);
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

        return ToCreated(projectId, result);
    }

    private static Results<Created<PlanVersionResponse>, ProblemHttpResult> ToCreated(Guid projectId, Result<PlanVersionResponse> result) =>
        result.IsSuccess
            ? TypedResults.Created($"{ProjectEndpoints.ProjectsRoute}/{projectId}/{VersionsSegment}/{result.Value.VersionId}", result.Value)
            : result.Errors.ToProblem();

    private static async Task<Results<Created<PlanVersionResponse>, ProblemHttpResult>> ChangePinAsync(
        Guid projectId,
        Guid versionId,
        PinChangeRequest request,
        [AsParameters] PlanFilterRequest filter,
        ChangeTaskPinHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanVersionResponse> result = await handler.HandleAsync(
            new ChangeTaskPinCommand(projectId, versionId, request.TaskId, request.MemberId, filter), cancellationToken);

        return ToCreated(projectId, result);
    }

    private static async Task<Results<Created<PlanVersionResponse>, ProblemHttpResult>> ApplySuggestionAsync(
        Guid projectId,
        Guid versionId,
        string suggestionId,
        [AsParameters] PlanFilterRequest filter,
        ApplyAllocationSuggestionHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanVersionResponse> result = await handler.HandleAsync(
            new ApplyAllocationSuggestionCommand(projectId, versionId, suggestionId, filter), cancellationToken);

        return ToCreated(projectId, result);
    }

    private static async Task<Results<Ok<PlanCommentaryResponse>, ProblemHttpResult>> ReviewAsync(
        Guid projectId,
        Guid versionId,
        ReviewPlanVersionHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanCommentaryResponse> result = await handler.HandleAsync(new ReviewPlanVersionCommand(projectId, versionId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<PlanRisksResponse>, ProblemHttpResult>> ReviewRisksAsync(
        Guid projectId,
        Guid versionId,
        ReviewPlanRisksHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanRisksResponse> result = await handler.HandleAsync(new ReviewPlanRisksCommand(projectId, versionId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<FileContentHttpResult, ProblemHttpResult>> ExportDeckAsync(
        Guid projectId,
        Guid versionId,
        string? tone,
        HttpContext context,
        ExportPlanDeckHandler handler,
        CancellationToken cancellationToken)
    {
        Result<PlanDeckFile> result = await handler.HandleAsync(new ExportPlanDeckRequest(projectId, versionId, tone), cancellationToken);
        if (result.IsFailure)
        {
            return result.Errors.ToProblem();
        }

        PlanDeckFile deck = result.Value;
        IHeaderDictionary headers = context.Response.Headers;
        headers[HeaderNames.ContentDisposition] = DeckContentDisposition(deck.FileName);
        headers[DeckNarrativeHeader] = deck.NarrativeSource;
        headers.AccessControlExposeHeaders = $"{HeaderNames.ContentDisposition}, {DeckNarrativeHeader}";

        return TypedResults.File(deck.Content, DeckContentType);
    }

    // Both forms, so every client finds the name: the plain one and the RFC 5987 one.
    private static string DeckContentDisposition(string fileName)
    {
        var disposition = new ContentDispositionHeaderValue("attachment") { FileName = fileName, FileNameStar = fileName };

        return disposition.ToString();
    }

    private static async Task<Results<ServerSentEventsResult<AgentTextResponse>, ProblemHttpResult>> WatchCommentaryTextAsync(
        Guid projectId, Guid versionId, WatchPlanCommentaryTextHandler handler, CancellationToken cancellationToken)
    {
        Result<IAsyncEnumerable<AgentTextResponse>> result = await handler.HandleAsync(
            new WatchPlanCommentaryTextQuery(projectId, versionId), cancellationToken);

        return result.IsSuccess
            ? TypedResults.ServerSentEvents(result.Value, AgentTextEventType)
            : result.Errors.ToProblem();
    }
}
