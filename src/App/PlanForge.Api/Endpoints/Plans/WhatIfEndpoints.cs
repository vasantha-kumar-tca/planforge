using Microsoft.AspNetCore.Http.HttpResults;
using PlanForge.Api.Endpoints.Projects;
using PlanForge.Api.Http;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Application.Services.WhatIf;
using PlanForge.Domain.Results;

namespace PlanForge.Api.Endpoints.Plans;

/// <summary>
/// The What-If routes of a plan version: parse a sentence into a preview, check changes the client holds (after the user
/// chose between two people), and apply checked changes as the next version. Parse and check save nothing; apply answers 201 with the
/// new version, or 400 with the changes that failed. No rules live here.
/// </summary>
internal static class WhatIfEndpoints
{
    private const string VersionsSegment = "plan-versions";

    public static IEndpointRouteBuilder MapWhatIfEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup($"{ProjectEndpoints.ProjectsRoute}/{{projectId:guid}}/{VersionsSegment}/{{versionId:guid}}/what-if")
            .WithTags("What-If");

        group.MapPost("/parse", ParseAsync).WithName("ParseWhatIf");
        group.MapPost("/check", CheckAsync).WithName("CheckWhatIf");
        group.MapPost("/apply", ApplyAsync).WithName("ApplyWhatIf");

        return app;
    }

    private static async Task<Results<Ok<WhatIfPreviewResponse>, ProblemHttpResult>> ParseAsync(
        Guid projectId, Guid versionId, WhatIfMessageRequest request, ParseWhatIfHandler handler, CancellationToken cancellationToken)
    {
        Result<WhatIfPreviewResponse> result = await handler.HandleAsync(
            new ParseWhatIfCommand(projectId, versionId, request.Message ?? string.Empty), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<WhatIfPreviewResponse>, ProblemHttpResult>> CheckAsync(
        Guid projectId, Guid versionId, WhatIfChangesRequest request, CheckWhatIfHandler handler, CancellationToken cancellationToken)
    {
        Result<WhatIfPreviewResponse> result = await handler.HandleAsync(
            new CheckWhatIfCommand(projectId, versionId, request.Changes), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Created<PlanVersionResponse>, ProblemHttpResult>> ApplyAsync(
        Guid projectId,
        Guid versionId,
        WhatIfChangesRequest request,
        [AsParameters] PlanFilterRequest filter,
        ApplyWhatIfHandler handler,
        CancellationToken cancellationToken)
    {
        Result<WhatIfApplyResponse> result = await handler.HandleAsync(
            new ApplyWhatIfCommand(projectId, versionId, request.Changes, filter), cancellationToken);

        if (result.IsFailure)
        {
            return result.Errors.ToProblem();
        }

        return result.Value.Version is { } version
            ? TypedResults.Created($"{ProjectEndpoints.ProjectsRoute}/{projectId}/{VersionsSegment}/{version.VersionId}", version)
            : WhatIfErrors.ChangesRejected.ToProblem(result.Value.Rejected ?? []);
    }
}
